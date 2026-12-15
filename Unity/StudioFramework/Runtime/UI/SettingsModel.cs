using System;
using System.Collections.Generic;
using System.Globalization;
using Studio.Accessibility;
using Studio.Handedness;
using Studio.VoiceControl;
using UnityEngine;

namespace Studio.UI
{
    public enum SettingKind { Header, Toggle, Slider, Choice, Action, Info }

    /// <summary>One row of a settings screen. Getters/setters keep the model independent of where values live.</summary>
    public sealed class SettingItem
    {
        public string Id = "";
        public string Label = "";
        public string Hint = "";
        public SettingKind Kind;
        public Func<bool> GetBool; public Action<bool> SetBool;
        public Func<float> GetFloat; public Action<float> SetFloat;
        public float Min, Max = 1f, Step = 0.1f;
        public Func<float, string> FormatFloat;
        public string[] Choices = Array.Empty<string>();
        public Func<int> GetChoice; public Action<int> SetChoice;
        public Action Invoke;
        public Func<string> InfoText;
        public Func<bool> IsAvailable = () => true;

        public string ValueText()
        {
            switch (Kind)
            {
                case SettingKind.Toggle: return GetBool != null && GetBool() ? "On" : "Off";
                case SettingKind.Slider:
                    var v = GetFloat?.Invoke() ?? 0f;
                    return FormatFloat != null ? FormatFloat(v) : v.ToString("0.##", CultureInfo.InvariantCulture);
                case SettingKind.Choice:
                    int i = GetChoice?.Invoke() ?? 0;
                    return i >= 0 && i < Choices.Length ? Choices[i] : "";
                case SettingKind.Info: return InfoText?.Invoke() ?? "";
                default: return "";
            }
        }

        public void Nudge(int direction)
        {
            if (Kind == SettingKind.Slider && GetFloat != null && SetFloat != null)
                SetFloat(Mathf.Clamp(GetFloat() + direction * Step, Min, Max));
            else if (Kind == SettingKind.Choice && GetChoice != null && SetChoice != null && Choices.Length > 0)
                SetChoice(((GetChoice() + direction) % Choices.Length + Choices.Length) % Choices.Length);
            else if (Kind == SettingKind.Toggle && SetBool != null) SetBool(direction > 0);
        }
    }

    public sealed class SettingsPage
    {
        public string Title = "Settings";
        public readonly List<SettingItem> Items = new List<SettingItem>();
        public event Action Changed;

        public SettingItem Find(string id) => Items.Find(i => i.Id == id);
        public void NotifyChanged() => Changed?.Invoke();
    }

    /// <summary>What the standard settings page reads and writes. Null services simply omit their section.</summary>
    public sealed class StandardSettingsSources
    {
        public IAccessibilityService Accessibility;
        public IVoiceService Voice;
        public IHandednessService Handedness;
        public Func<float> GetMusicVolume; public Action<float> SetMusicVolume;
        public Func<float> GetEffectsVolume; public Action<float> SetEffectsVolume;
        /// <summary>Languages the voice provider supports, e.g. ("en", "English"), ("hi", "Hindi").</summary>
        public List<(string code, string name)> VoiceLanguages = new List<(string, string)> { ("en", "English") };
        public Action OpenCustomControls;
        public Action OpenVoiceHelp;
        /// <summary>Show the microphone explanation, then call IVoiceService.RequestPermissionAsync.</summary>
        public Action ExplainMicrophonePermission;
        /// <summary>Ask the player to consent to continuous listening; call back with their answer.</summary>
        public Action<Action<bool>> AskContinuousConsent;
        /// <summary>Confirm a destructive action (reset); call back if confirmed.</summary>
        public Action<string, Action> Confirm;
    }

    /// <summary>Builds the shared accessibility and voice settings page from the brief (§8).</summary>
    public static class StandardSettings
    {
        private static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        public static SettingsPage Build(StandardSettingsSources src)
        {
            var page = new SettingsPage { Title = "Accessibility and controls" };
            var a = src.Accessibility;
            var v = src.Voice;
            var h = src.Handedness;
            void Change(Action<AccessibilityPreferences> c) { a.Update(c); page.NotifyChanged(); }

            if (v != null)
            {
                page.Items.Add(Header("voice", "Voice control"));
                page.Items.Add(new SettingItem { Id = "voice.enabled", Label = "Voice control", Kind = SettingKind.Toggle,
                    Hint = "Control menus and gameplay by speaking. Touch controls always keep working.",
                    GetBool = () => v.Settings.enabled, SetBool = on => { v.SetEnabled(on); page.NotifyChanged(); } });
                page.Items.Add(new SettingItem { Id = "voice.mode", Label = "Listening", Kind = SettingKind.Choice,
                    Choices = new[] { "Push to talk", "Always listening" },
                    Hint = "Always listening keeps the microphone on while you play and uses more battery.",
                    GetChoice = () => v.Settings.mode == ListeningMode.Continuous ? 1 : 0,
                    SetChoice = i =>
                    {
                        if (i == 0) { v.SetContinuous(false, false); page.NotifyChanged(); return; }
                        if (v.Settings.continuousConsent) { v.SetContinuous(true, true); page.NotifyChanged(); return; }
                        if (src.AskContinuousConsent != null)
                            src.AskContinuousConsent(ok => { if (ok) v.SetContinuous(true, true); page.NotifyChanged(); });
                    },
                    IsAvailable = () => v.Settings.enabled });
                page.Items.Add(new SettingItem { Id = "voice.permission", Label = "Microphone permission", Kind = SettingKind.Action,
                    InfoText = () => PermissionText(v.Provider.Permission),
                    Invoke = () => src.ExplainMicrophonePermission?.Invoke(),
                    IsAvailable = () => v.Settings.enabled && v.Provider.Permission != VoicePermission.Granted });
                page.Items.Add(new SettingItem { Id = "voice.permission.status", Label = "Microphone", Kind = SettingKind.Info,
                    InfoText = () => PermissionText(v.Provider.Permission) + (v.Provider.SendsAudioOffDevice ? ". Audio is sent to the speech service." : ". Speech is processed on this device.") });
                var langs = src.VoiceLanguages;
                page.Items.Add(new SettingItem { Id = "voice.language", Label = "Voice language", Kind = SettingKind.Choice,
                    Choices = langs.ConvertAll(l => l.name).ToArray(),
                    GetChoice = () => Math.Max(0, langs.FindIndex(l => l.code == v.Settings.language)),
                    SetChoice = i => { v.SetLanguage(langs[i].code, null); page.NotifyChanged(); } });
                page.Items.Add(new SettingItem { Id = "voice.sensitivity", Label = "Voice accuracy", Kind = SettingKind.Slider,
                    Hint = "Higher means fewer mistakes but you may need to repeat yourself.",
                    Min = 0.3f, Max = 0.95f, Step = 0.05f, FormatFloat = Percent,
                    GetFloat = () => v.Settings.minConfidence, SetFloat = x => { v.SetMinConfidence(x); page.NotifyChanged(); } });
                page.Items.Add(new SettingItem { Id = "voice.feedback", Label = "Show what was heard", Kind = SettingKind.Toggle,
                    GetBool = () => v.Settings.showRecognizedText, SetBool = on => { v.Settings.showRecognizedText = on; v.SaveSettings(); page.NotifyChanged(); } });
                page.Items.Add(new SettingItem { Id = "voice.spoken", Label = "Spoken confirmation", Kind = SettingKind.Toggle,
                    GetBool = () => v.Settings.spokenConfirmation, SetBool = on => { v.SetSpokenConfirmation(on); page.NotifyChanged(); } });
                page.Items.Add(new SettingItem { Id = "voice.help", Label = "Voice commands", Kind = SettingKind.Action, Invoke = () => src.OpenVoiceHelp?.Invoke() });
            }

            if (h != null)
            {
                page.Items.Add(Header("hands", "Controls"));
                page.Items.Add(new SettingItem { Id = "hands.mode", Label = "Hand preference", Kind = SettingKind.Choice,
                    Choices = new[] { "Right hand", "Left hand", "Two hands", "Custom" },
                    GetChoice = () => (int)h.Mode,
                    SetChoice = i =>
                    {
                        var mode = (HandednessMode)i;
                        if (mode == HandednessMode.Custom && !h.HasCustomLayout) { src.OpenCustomControls?.Invoke(); return; }
                        h.SetMode(mode);
                        page.NotifyChanged();
                    } });
                page.Items.Add(new SettingItem { Id = "hands.custom", Label = "Customise controls", Kind = SettingKind.Action, Invoke = () => src.OpenCustomControls?.Invoke() });
            }

            if (a != null)
            {
                page.Items.Add(Header("visual", "Display"));
                page.Items.Add(new SettingItem { Id = "text.system", Label = "Use device text size", Kind = SettingKind.Toggle,
                    GetBool = () => a.Preferences.followSystemTextSize, SetBool = on => Change(p => p.followSystemTextSize = on) });
                page.Items.Add(new SettingItem { Id = "text.size", Label = "Text size", Kind = SettingKind.Slider,
                    Min = AccessibilityPreferences.MinTextScale, Max = AccessibilityPreferences.MaxTextScale, Step = 0.15f, FormatFloat = Percent,
                    GetFloat = () => a.EffectiveTextScale, SetFloat = x => Change(p => { p.followSystemTextSize = false; p.textScale = x; }) });
                page.Items.Add(Toggle("contrast", "High contrast", () => a.Preferences.highContrast, on => Change(p => p.highContrast = on)));
                page.Items.Add(new SettingItem { Id = "colorvision", Label = "Colour assistance", Kind = SettingKind.Choice,
                    Choices = new[] { "Off", "Protanopia", "Deuteranopia", "Tritanopia", "Monochrome" },
                    GetChoice = () => (int)a.Preferences.colorVision, SetChoice = i => Change(p => p.colorVision = (ColorVisionMode)i) });
                page.Items.Add(Toggle("motion", "Reduce motion", () => a.Preferences.reducedMotion, on => Change(p => p.reducedMotion = on)));
                page.Items.Add(Toggle("flashing", "Remove flashing", () => a.Preferences.reduceFlashing, on => Change(p => p.reduceFlashing = on)));

                page.Items.Add(Header("hearing", "Sound and captions"));
                page.Items.Add(new SettingItem { Id = "captions", Label = "Captions", Kind = SettingKind.Choice,
                    Choices = new[] { "Use device setting", "On", "Off" },
                    GetChoice = () => (int)a.Preferences.captions, SetChoice = i => Change(p => p.captions = (FollowSystem)i) });
                page.Items.Add(Toggle("subtitles", "Subtitles", () => a.Preferences.subtitles, on => Change(p => p.subtitles = on)));
            }
            if (src.GetMusicVolume != null)
                page.Items.Add(new SettingItem { Id = "volume.music", Label = "Music volume", Kind = SettingKind.Slider, Min = 0, Max = 1, Step = 0.1f, FormatFloat = Percent,
                    GetFloat = src.GetMusicVolume, SetFloat = x => { src.SetMusicVolume(x); page.NotifyChanged(); } });
            if (src.GetEffectsVolume != null)
                page.Items.Add(new SettingItem { Id = "volume.effects", Label = "Effects volume", Kind = SettingKind.Slider, Min = 0, Max = 1, Step = 0.1f, FormatFloat = Percent,
                    GetFloat = src.GetEffectsVolume, SetFloat = x => { src.SetEffectsVolume(x); page.NotifyChanged(); } });

            if (a != null)
            {
                page.Items.Add(Header("motor", "Touch and timing"));
                page.Items.Add(Toggle("haptics", "Vibration", () => a.Preferences.haptics, on => Change(p => p.haptics = on)));
                page.Items.Add(Toggle("toggle", "Tap instead of hold", () => a.Preferences.preferToggle, on => Change(p => p.preferToggle = on)));
                page.Items.Add(new SettingItem { Id = "hold", Label = "Hold time", Kind = SettingKind.Slider, Min = 0.25f, Max = 3f, Step = 0.25f,
                    FormatFloat = x => x.ToString("0.##", CultureInfo.InvariantCulture) + "×",
                    GetFloat = () => a.Preferences.holdDurationScale, SetFloat = x => Change(p => p.holdDurationScale = x) });
                page.Items.Add(new SettingItem { Id = "speed", Label = "Game speed", Kind = SettingKind.Slider, Min = 0.5f, Max = 1f, Step = 0.1f, FormatFloat = Percent,
                    GetFloat = () => a.Preferences.gameSpeed, SetFloat = x => Change(p => p.gameSpeed = x) });

                page.Items.Add(Header("reader", "Screen reader"));
                page.Items.Add(new SettingItem { Id = "screenreader", Label = "Screen reader", Kind = SettingKind.Info,
                    InfoText = () => a.ScreenReaderOn ? "On (TalkBack / VoiceOver detected)" : "Off. Turn on TalkBack or VoiceOver in device settings." });

                page.Items.Add(new SettingItem { Id = "reset", Label = "Reset accessibility settings", Kind = SettingKind.Action,
                    Invoke = () =>
                    {
                        void DoReset() { a.ResetToDefaults(); h?.ResetToDefaults(); page.NotifyChanged(); }
                        if (src.Confirm != null && a.Preferences.confirmDestructiveActions) src.Confirm("Reset all accessibility and control settings?", DoReset);
                        else DoReset();
                    } });
            }
            return page;
        }

        private static SettingItem Header(string id, string label) => new SettingItem { Id = "header." + id, Label = label, Kind = SettingKind.Header };

        private static SettingItem Toggle(string id, string label, Func<bool> get, Action<bool> set) =>
            new SettingItem { Id = id, Label = label, Kind = SettingKind.Toggle, GetBool = get, SetBool = set };

        private static string PermissionText(VoicePermission p)
        {
            switch (p)
            {
                case VoicePermission.Granted: return "Allowed";
                case VoicePermission.Denied: return "Not allowed";
                case VoicePermission.Blocked: return "Blocked. Allow it in device settings";
                case VoicePermission.Unsupported: return "Not supported on this device";
                default: return "Not asked yet";
            }
        }
    }

    /// <summary>
    /// Voice commands generated from a settings page ("turn on high contrast", "increase text size",
    /// "set captions to on"), so the settings screen is fully operable by voice. Register them under the
    /// "settings" context while the settings screen is open.
    /// </summary>
    public static class SettingsVoiceCommands
    {
        public const string Prefix = "settings.";

        public static List<VoiceCommandDefinition> Build(SettingsPage page, string context = "settings")
        {
            var list = new List<VoiceCommandDefinition>();
            foreach (var item in page.Items)
            {
                var l = item.Label.ToLowerInvariant();
                switch (item.Kind)
                {
                    case SettingKind.Toggle:
                        list.Add(Cmd(item.Id + ".on", context, "turn on " + l, l + " on", "enable " + l));
                        list.Add(Cmd(item.Id + ".off", context, "turn off " + l, l + " off", "disable " + l));
                        break;
                    case SettingKind.Slider:
                        list.Add(Cmd(item.Id + ".up", context, "increase " + l, l + " up", "more " + l));
                        list.Add(Cmd(item.Id + ".down", context, "decrease " + l, l + " down", "less " + l));
                        break;
                    case SettingKind.Choice:
                        for (int i = 0; i < item.Choices.Length; i++)
                        {
                            var c = item.Choices[i].ToLowerInvariant();
                            list.Add(Cmd(item.Id + ".choice." + i, context, "set " + l + " to " + c, l + " " + c));
                        }
                        break;
                    case SettingKind.Action:
                        list.Add(Cmd(item.Id + ".invoke", context, l, "open " + l));
                        break;
                }
            }
            return list;
        }

        /// <summary>Applies a generated command's ui id ("settings.contrast.on"). Returns false if it isn't one.</summary>
        public static bool Apply(string uiCommand, SettingsPage page)
        {
            if (uiCommand == null || !uiCommand.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            var rest = uiCommand.Substring(Prefix.Length);
            foreach (var item in page.Items)
            {
                if (!rest.StartsWith(item.Id + ".", StringComparison.Ordinal)) continue;
                if (!item.IsAvailable()) return true;
                var verb = rest.Substring(item.Id.Length + 1);
                if (verb == "on") item.SetBool?.Invoke(true);
                else if (verb == "off") item.SetBool?.Invoke(false);
                else if (verb == "up") item.Nudge(+1);
                else if (verb == "down") item.Nudge(-1);
                else if (verb == "invoke") item.Invoke?.Invoke();
                else if (verb.StartsWith("choice.", StringComparison.Ordinal) && int.TryParse(verb.Substring(7), out var i)) item.SetChoice?.Invoke(i);
                else continue;
                return true;
            }
            return false;
        }

        private static VoiceCommandDefinition Cmd(string id, string context, params string[] phrases)
        {
            var c = VoiceCommandDefinition.Create("voice." + Prefix + id, VoiceCommandKind.Ui, phrases);
            c.uiCommand = Prefix + id;
            c.contexts.Add(context);
            return c;
        }
    }
}
