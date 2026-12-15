using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Studio.VoiceControl
{
    public enum VoicePermission { NotDetermined, Granted, Denied, Blocked, Unsupported }

    public enum SpeechErrorKind { None, NoMatch, Timeout, Network, Busy, PermissionDenied, Unavailable, LanguageUnsupported, Other }

    public sealed class SpeechRequest
    {
        public string Language = "en";
        /// <summary>Phrases the game expects right now; providers that support biasing use them.</summary>
        public IReadOnlyList<string> PhraseHints = Array.Empty<string>();
        public bool PreferOnDevice = true;
        public bool Continuous;
    }

    /// <summary>
    /// A speech recogniser. Implementations: <see cref="TextSpeechProvider"/> (editor, tests, typed commands),
    /// Android on-device recognition, and later iOS. Providers own their permissions because speech on iOS
    /// needs two (microphone and speech recognition).
    /// </summary>
    public interface ISpeechRecognitionProvider
    {
        string Id { get; }
        bool IsAvailable { get; }
        bool SupportsOnDevice { get; }
        /// <summary>True if audio may leave the device; the settings screen must tell the player.</summary>
        bool SendsAudioOffDevice { get; }
        bool IsListening { get; }
        VoicePermission Permission { get; }
        Task<VoicePermission> RequestPermissionAsync();
        void StartListening(SpeechRequest request);
        void StopListening();
        /// <summary>n-best hypotheses, best first. <c>isFinal</c> false for partial results.</summary>
        event Action<IReadOnlyList<SpeechHypothesis>, bool> Hypotheses;
        event Action<SpeechErrorKind, string> Error;
        event Action<bool> ListeningChanged;
    }

    /// <summary>
    /// Text in place of audio. Used in the Editor, in tests, and as an accessible typed-command fallback.
    /// </summary>
    public sealed class TextSpeechProvider : ISpeechRecognitionProvider
    {
        public string Id => "text";
        public bool IsAvailable { get; set; } = true;
        public bool SupportsOnDevice => true;
        public bool SendsAudioOffDevice => false;
        public bool IsListening { get; private set; }
        public VoicePermission Permission { get; set; } = VoicePermission.Granted;
        /// <summary>What <see cref="RequestPermissionAsync"/> resolves to (simulates the player's answer).</summary>
        public VoicePermission AnswerToRequest { get; set; } = VoicePermission.Granted;
        public SpeechRequest LastRequest { get; private set; }

        public event Action<IReadOnlyList<SpeechHypothesis>, bool> Hypotheses;
        public event Action<SpeechErrorKind, string> Error;
        public event Action<bool> ListeningChanged;

        public Task<VoicePermission> RequestPermissionAsync()
        {
            if (Permission == VoicePermission.NotDetermined || Permission == VoicePermission.Denied) Permission = AnswerToRequest;
            return Task.FromResult(Permission);
        }

        public void StartListening(SpeechRequest request)
        {
            LastRequest = request;
            if (IsListening) return;
            IsListening = true;
            ListeningChanged?.Invoke(true);
        }

        public void StopListening()
        {
            if (!IsListening) return;
            IsListening = false;
            ListeningChanged?.Invoke(false);
        }

        /// <summary>Delivers a final result. Ignored unless listening, like a real microphone.</summary>
        public void Say(string text, float confidence = 0.9f) => SayNBest(new[] { new SpeechHypothesis(text, confidence) });

        public void SayNBest(IReadOnlyList<SpeechHypothesis> hypotheses)
        {
            if (!IsListening) return;
            Hypotheses?.Invoke(hypotheses, true);
        }

        public void Fail(SpeechErrorKind kind, string message = "") => Error?.Invoke(kind, message);
    }
}
