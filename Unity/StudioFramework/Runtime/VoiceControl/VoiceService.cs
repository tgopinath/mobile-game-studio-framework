using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Studio.Accessibility;
using Studio.Core;

namespace Studio.VoiceControl
{
    public enum VoiceState
    {
        /// <summary>Player has voice control off. Touch works as always.</summary>
        Off,
        /// <summary>No usable recogniser on this device/language. Touch works as always.</summary>
        Unavailable,
        /// <summary>Microphone/speech permission not granted yet (or refused). Show the explanation screen.</summary>
        NeedsPermission,
        Idle,
        Listening,
        /// <summary>Continuous listening temporarily stopped (app in background).</summary>
        Paused,
    }

    public readonly struct VoiceFeedback
    {
        public readonly string Heard;
        public readonly VoiceOutcome Outcome;
        public readonly string CommandId;
        public readonly string Message;
        public readonly float Confidence;
        public readonly double LatencyMs;

        public VoiceFeedback(string heard, VoiceOutcome outcome, string commandId, string message, float confidence, double latencyMs)
        {
            Heard = heard; Outcome = outcome; CommandId = commandId; Message = message; Confidence = confidence; LatencyMs = latencyMs;
        }
    }

    /// <summary>Recent voice results, text only and in memory only. Never audio; cleared on demand.</summary>
    public sealed class VoiceCommandHistory
    {
        public const int Capacity = 20;
        private readonly LinkedList<VoiceFeedback> _items = new LinkedList<VoiceFeedback>();
        public IEnumerable<VoiceFeedback> Items => _items;
        public int Count => _items.Count;
        public void Add(VoiceFeedback f) { _items.AddFirst(f); while (_items.Count > Capacity) _items.RemoveLast(); }
        public void Clear() => _items.Clear();
    }

    public interface IVoiceService
    {
        VoiceState State { get; }
        VoiceSettings Settings { get; }
        VoiceCommandRegistry Registry { get; }
        VoiceCommandHistory History { get; }
        ISpeechRecognitionProvider Provider { get; }
        VoiceDecision PendingConfirmation { get; }

        event Action<VoiceState> StateChanged;
        event Action<VoiceFeedback> Feedback;
        event Action<VoiceDecision> ConfirmationRequested;
        /// <summary>A never-by-voice command (purchase, deletion): open its confirmation screen for touch.</summary>
        event Action<VoiceCommandDefinition> SensitiveActionRequested;
        event Action<string> UiCommandRequested;
        event Action<IReadOnlyList<VoiceCommandDefinition>> HelpRequested;

        void SetEnabled(bool enabled);
        Task<VoicePermission> RequestPermissionAsync();
        Result BeginPushToTalk();
        void EndPushToTalk();
        /// <summary>Continuous listening requires <paramref name="consentGiven"/>; it is recorded with a timestamp.</summary>
        Result SetContinuous(bool continuous, bool consentGiven);
        void SetLanguage(string language, LanguagePack pack);
        void SetMinConfidence(float value);
        void SetSpokenConfirmation(bool on);
        List<VoiceCommandDefinition> AvailableCommands();
        void Pause();
        void Resume();
        void Tick(double now);
        void SaveSettings();
    }

    /// <summary>
    /// Voice control orchestrator: settings, permission, listening state, recognition → engine → dispatcher,
    /// feedback and history. Voice is never required: every state other than Listening leaves touch fully working.
    /// </summary>
    public sealed class VoiceService : IVoiceService, IStudioService
    {
        public const string SettingsKey = "voice.settings";
        private readonly ISettingsStore _store;
        private readonly VoiceActionDispatcher _dispatcher;
        private readonly VoiceCommandEngine _engine;
        private readonly IAccessibilityService _accessibility;
        private readonly Dictionary<string, LanguagePack> _packs = new Dictionary<string, LanguagePack>(StringComparer.OrdinalIgnoreCase);
        private VoiceCommandParser _parser;
        private double _now;
        private double _lastActivity;

        public VoiceState State { get; private set; } = VoiceState.Off;
        public VoiceSettings Settings { get; private set; }
        public VoiceCommandRegistry Registry { get; }
        public VoiceCommandHistory History { get; } = new VoiceCommandHistory();
        public ISpeechRecognitionProvider Provider { get; }
        public VoiceDecision PendingConfirmation => _engine.Pending;

        public event Action<VoiceState> StateChanged;
        public event Action<VoiceFeedback> Feedback;
        public event Action<VoiceDecision> ConfirmationRequested;
        public event Action<VoiceCommandDefinition> SensitiveActionRequested;
        public event Action<string> UiCommandRequested;
        public event Action<IReadOnlyList<VoiceCommandDefinition>> HelpRequested;

        /// <param name="activeContexts">Current input contexts and screen id, used to filter commands.</param>
        public VoiceService(ISpeechRecognitionProvider provider, Input.IInputService input, VoiceCommandRegistry registry,
            Func<ICollection<string>> activeContexts, ISettingsStore store = null, IAccessibilityService accessibility = null, LanguagePack english = null)
        {
            Provider = provider ?? throw new ArgumentNullException(nameof(provider));
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _store = store;
            _accessibility = accessibility;
            _dispatcher = new VoiceActionDispatcher(input);
            _dispatcher.UiCommandRequested += id => UiCommandRequested?.Invoke(id);
            _dispatcher.SystemCommandRequested += OnSystemCommand;
            _packs["en"] = english ? english : LanguagePack.English();
            Settings = Load();
            _parser = new VoiceCommandParser(PackFor(Settings.language));
            _engine = new VoiceCommandEngine(Registry, () => _parser, () => Settings.minConfidence, activeContexts);

            Provider.Hypotheses += OnHypotheses;
            Provider.Error += OnError;
            Provider.ListeningChanged += OnListeningChanged;
            RefreshState();
        }

        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ShutdownAsync()
        {
            StopListeningInternal();
            Provider.Hypotheses -= OnHypotheses;
            Provider.Error -= OnError;
            Provider.ListeningChanged -= OnListeningChanged;
            SaveSettings();
            return Task.CompletedTask;
        }

        public void SetEnabled(bool enabled)
        {
            Settings.enabled = enabled;
            if (!enabled) StopListeningInternal();
            SaveSettings();
            RefreshState();
            if (enabled && Settings.mode == ListeningMode.Continuous && State == VoiceState.Idle) StartListeningInternal(continuous: true);
        }

        public async Task<VoicePermission> RequestPermissionAsync()
        {
            var result = await Provider.RequestPermissionAsync();
            RefreshState();
            return result;
        }

        public Result BeginPushToTalk()
        {
            RefreshState();
            switch (State)
            {
                case VoiceState.Off: return Result.Fail("voice.off", "Voice control is off.");
                case VoiceState.Unavailable: return Result.Fail("voice.unavailable", "Speech recognition isn't available on this device.");
                case VoiceState.NeedsPermission: return Result.Fail("voice.permission_needed", "Microphone permission is needed for voice control.");
                case VoiceState.Listening: return Result.Ok();
            }
            StartListeningInternal(continuous: false);
            return Result.Ok();
        }

        public void EndPushToTalk()
        {
            if (Settings.mode == ListeningMode.PushToTalk) StopListeningInternal();
        }

        public Result SetContinuous(bool continuous, bool consentGiven)
        {
            if (!continuous)
            {
                Settings.mode = ListeningMode.PushToTalk;
                StopListeningInternal();
                SaveSettings();
                RefreshState();
                return Result.Ok();
            }
            if (!consentGiven && !Settings.continuousConsent)
                return Result.Fail("voice.consent_required", "Continuous listening needs the player's explicit consent.");
            Settings.continuousConsent = true;
            if (string.IsNullOrEmpty(Settings.continuousConsentUtc)) Settings.continuousConsentUtc = DateTime.UtcNow.ToString("o");
            Settings.mode = ListeningMode.Continuous;
            SaveSettings();
            RefreshState();
            if (State == VoiceState.Idle) StartListeningInternal(continuous: true);
            return Result.Ok();
        }

        public void SetLanguage(string language, LanguagePack pack)
        {
            if (pack != null) _packs[language] = pack;
            Settings.language = language;
            _parser = new VoiceCommandParser(PackFor(language));
            SaveSettings();
        }

        public void SetMinConfidence(float value) { Settings.minConfidence = UnityEngine.Mathf.Clamp(value, 0.3f, 0.95f); SaveSettings(); }
        public void SetSpokenConfirmation(bool on) { Settings.spokenConfirmation = on; SaveSettings(); }

        public List<VoiceCommandDefinition> AvailableCommands() => _engine.AvailableCommands();

        public void Pause()
        {
            _dispatcher.ReleaseAll();
            if (State != VoiceState.Listening) return;
            Provider.StopListening();
            SetState(VoiceState.Paused);
        }

        public void Resume()
        {
            if (State != VoiceState.Paused) return;
            SetState(VoiceState.Idle);
            RefreshState();
            if (State == VoiceState.Idle && Settings.mode == ListeningMode.Continuous) StartListeningInternal(continuous: true);
        }

        public void Tick(double now)
        {
            _now = now;
            _dispatcher.Tick(now);
            if (State == VoiceState.Listening && Settings.mode == ListeningMode.Continuous && now - _lastActivity > Settings.continuousTimeoutSeconds)
            {
                StopListeningInternal();
                Emit(new VoiceFeedback("", VoiceOutcome.NoMatch, null, "Voice listening paused to save battery. Press the microphone to resume.", 0, 0));
            }
        }

        public void SaveSettings() => _store?.Write(SettingsKey, Settings.ToJson());

        // ---- internals ----------------------------------------------------------------------------

        private LanguagePack PackFor(string language)
        {
            if (_packs.TryGetValue(language, out var p)) return p;
            var dash = language.IndexOf('-');
            if (dash > 0 && _packs.TryGetValue(language.Substring(0, dash), out p)) return p;
            StudioLog.Warning("Voice", $"No language pack for '{language}'; using English rules.");
            return _packs["en"];
        }

        private VoiceSettings Load()
        {
            if (_store != null && _store.TryRead(SettingsKey, out var json))
            {
                var s = VoiceSettings.FromJson(json);
                if (s != null) return s;
                StudioLog.Warning("Voice", "Saved voice settings were unreadable; voice stays off.");
            }
            return new VoiceSettings();
        }

        private void RefreshState()
        {
            VoiceState next;
            if (!Settings.enabled) next = VoiceState.Off;
            else if (!Provider.IsAvailable || Provider.Permission == VoicePermission.Unsupported) next = VoiceState.Unavailable;
            else if (Provider.Permission != VoicePermission.Granted) next = VoiceState.NeedsPermission;
            else next = Provider.IsListening ? VoiceState.Listening : (State == VoiceState.Paused ? VoiceState.Paused : VoiceState.Idle);
            SetState(next);
        }

        private void SetState(VoiceState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(s);
        }

        private void StartListeningInternal(bool continuous)
        {
            var hints = new List<string>();
            foreach (var c in _engine.AvailableCommands()) hints.AddRange(c.PhrasesFor(Settings.language));
            _lastActivity = _now;
            Provider.StartListening(new SpeechRequest { Language = Settings.language, PhraseHints = hints, PreferOnDevice = true, Continuous = continuous });
            RefreshState();
        }

        private void StopListeningInternal()
        {
            if (Provider.IsListening) Provider.StopListening();
            _dispatcher.ReleaseAll();
            RefreshState();
        }

        private void OnListeningChanged(bool listening) => RefreshState();

        private void OnError(SpeechErrorKind kind, string message)
        {
            if (kind == SpeechErrorKind.PermissionDenied || kind == SpeechErrorKind.Unavailable) RefreshState();
            var text = kind == SpeechErrorKind.NoMatch || kind == SpeechErrorKind.Timeout ? "Didn't catch that." :
                kind == SpeechErrorKind.Network ? "Speech recognition needs a connection right now. Touch controls still work." :
                kind == SpeechErrorKind.LanguageUnsupported ? "This language isn't available for voice on this device." :
                "Voice isn't working right now. Touch controls still work.";
            Emit(new VoiceFeedback("", VoiceOutcome.NoMatch, null, text, 0, 0));
        }

        private void OnHypotheses(IReadOnlyList<SpeechHypothesis> hypotheses, bool isFinal)
        {
            if (!isFinal || hypotheses == null || hypotheses.Count == 0) return;
            _lastActivity = _now;
            var sw = Stopwatch.StartNew();
            var decisions = _engine.Process(hypotheses, _now);
            foreach (var d in decisions)
            {
                if (d.Executes) _dispatcher.Execute(d, _now);
                else if (d.Outcome == VoiceOutcome.NeedsConfirmation) ConfirmationRequested?.Invoke(d);
                else if (d.Outcome == VoiceOutcome.SensitiveBlocked) SensitiveActionRequested?.Invoke(d.Command);
                Emit(new VoiceFeedback(d.Heard, d.Outcome, d.Command?.id, MessageFor(d), d.Confidence, sw.Elapsed.TotalMilliseconds));
            }
        }

        private void OnSystemCommand(SystemCommand cmd)
        {
            if (cmd == SystemCommand.VoiceOff) SetEnabled(false);
            else if (cmd == SystemCommand.Help) HelpRequested?.Invoke(AvailableCommands());
        }

        private void Emit(VoiceFeedback f)
        {
            History.Add(f);
            Feedback?.Invoke(f);
            bool speak = Settings.spokenConfirmation || f.Outcome == VoiceOutcome.NeedsConfirmation || f.Outcome == VoiceOutcome.Ambiguous;
            if (speak && !string.IsNullOrEmpty(f.Message)) _accessibility?.Announce(f.Message);
        }

        private static string MessageFor(VoiceDecision d)
        {
            string name = d.Command != null && !string.IsNullOrEmpty(d.Command.description) ? d.Command.description : d.Command?.id;
            switch (d.Outcome)
            {
                case VoiceOutcome.Execute:
                case VoiceOutcome.Confirmed: return name;
                case VoiceOutcome.NeedsConfirmation: return $"{name}? Say \"confirm\" or \"cancel\".";
                case VoiceOutcome.Cancelled: return $"Cancelled {name}.";
                case VoiceOutcome.Ambiguous:
                    var a = d.Alternatives;
                    return $"Did you mean \"{Label(a[0])}\" or \"{Label(a[1])}\"?";
                case VoiceOutcome.LowConfidence: return "Didn't catch that. Please try again.";
                case VoiceOutcome.NotAvailableHere: return $"\"{name}\" isn't available here.";
                case VoiceOutcome.SensitiveBlocked: return $"Please confirm {name} on screen.";
                case VoiceOutcome.Duplicate:
                case VoiceOutcome.CoolingDown: return "";
                default: return "Didn't recognise that command. Say \"help\" for options.";
            }
        }

        private static string Label(VoiceCommandDefinition c) => !string.IsNullOrEmpty(c.description) ? c.description : c.id;
    }
}
