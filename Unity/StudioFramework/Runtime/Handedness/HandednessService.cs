using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Studio.Core;
using Studio.Input;
using UnityEngine;

namespace Studio.Handedness
{
    [Serializable]
    internal sealed class HandednessModeSetting { public int version = 1; public HandednessMode mode; public bool set; }

    [Serializable]
    internal sealed class CustomLayoutSetting { public int version = 1; public ControlLayout layout = new ControlLayout(); }

    public interface IHandednessService
    {
        HandednessProfile Profile { get; }
        HandednessMode Mode { get; }
        /// <summary>The layout for the current mode (custom layout when <see cref="HandednessMode.Custom"/>).</summary>
        ControlLayout CurrentLayout { get; }
        bool HasCustomLayout { get; }
        event Action Changed;

        void SetMode(HandednessMode mode);
        /// <summary>Validates and saves a custom layout, then switches to Custom mode. Fails with the issues found.</summary>
        Result SaveCustomLayout(ControlLayout layout, Vector2 safeAreaPx, float dpi);
        /// <summary>Restores defaults: forgets the custom layout and returns to the game's default mode.</summary>
        void ResetToDefaults();
        List<LayoutIssue> Validate(ControlLayout layout, Vector2 safeAreaPx, float dpi);
    }

    /// <summary>
    /// Tracks the player's hand preference and layouts. The <b>mode</b> is stored under a studio-wide key
    /// ("handedness.mode") so it can follow the player to every game once accounts sync settings (Phase 5);
    /// custom layouts are per game ("handedness.layout.&lt;profileId&gt;"). Voice control never depends on this.
    /// </summary>
    public sealed class HandednessService : IHandednessService, IStudioService
    {
        public const string ModeKey = "handedness.mode";
        private readonly ISettingsStore _store;
        private readonly string _layoutKey;
        private readonly HashSet<string> _required = new HashSet<string>();
        private ControlLayout _custom;

        public HandednessProfile Profile { get; }
        public HandednessMode Mode { get; private set; }
        public bool HasCustomLayout => _custom != null && _custom.controls.Count > 0;
        public event Action Changed;

        /// <param name="inputProfile">When given, every on-screen control it binds is required in every layout.</param>
        public HandednessService(HandednessProfile profile, ISettingsStore store = null, InputProfile inputProfile = null)
        {
            Profile = profile ? profile : throw new ArgumentNullException(nameof(profile));
            _store = store;
            _layoutKey = "handedness.layout." + profile.profileId;
            if (inputProfile != null) foreach (var n in RequiredControls(inputProfile)) _required.Add(n);
            Load();
        }

        /// <summary>On-screen control names an input profile binds (from "&lt;OnScreen&gt;/name" bindings).</summary>
        public static List<string> RequiredControls(InputProfile input)
        {
            var names = new List<string>();
            foreach (var a in input.actions)
                foreach (var b in a.defaultBindings)
                    if (b.StartsWith(BindingPath.OnScreenPrefix, StringComparison.Ordinal))
                    {
                        var n = b.Substring(BindingPath.OnScreenPrefix.Length);
                        if (!names.Contains(n)) names.Add(n);
                    }
            return names;
        }

        public ControlLayout CurrentLayout =>
            Mode == HandednessMode.Custom && HasCustomLayout ? _custom.Clone() : Profile.LayoutFor(Mode == HandednessMode.Custom ? Profile.defaultMode : Mode);

        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ShutdownAsync() => Task.CompletedTask;

        public void SetMode(HandednessMode mode)
        {
            if (mode == HandednessMode.Custom && !HasCustomLayout) mode = Profile.defaultMode;
            if (Mode == mode) return;
            Mode = mode;
            _store?.Write(ModeKey, JsonUtility.ToJson(new HandednessModeSetting { mode = mode, set = true }));
            Changed?.Invoke();
        }

        public List<LayoutIssue> Validate(ControlLayout layout, Vector2 safeAreaPx, float dpi) =>
            LayoutValidator.Validate(layout, safeAreaPx, dpi, Profile.minSizeDp, Profile.minSpacingDp, _required);

        public Result SaveCustomLayout(ControlLayout layout, Vector2 safeAreaPx, float dpi)
        {
            if (layout == null) return Result.Fail("layout.null", "No layout.");
            var issues = Validate(layout, safeAreaPx, dpi);
            if (issues.Count > 0) return Result.Fail("layout.invalid", string.Join("; ", issues));
            _custom = layout.Clone();
            _store?.Write(_layoutKey, JsonUtility.ToJson(new CustomLayoutSetting { layout = _custom }));
            Mode = HandednessMode.Custom;
            _store?.Write(ModeKey, JsonUtility.ToJson(new HandednessModeSetting { mode = Mode, set = true }));
            Changed?.Invoke();
            return Result.Ok();
        }

        public void ResetToDefaults()
        {
            _custom = null;
            _store?.Delete(_layoutKey);
            _store?.Delete(ModeKey);
            Mode = Profile.defaultMode;
            Changed?.Invoke();
        }

        private void Load()
        {
            Mode = Profile.defaultMode;
            if (_store == null) return;
            if (_store.TryRead(_layoutKey, out var lj))
            {
                try { _custom = JsonUtility.FromJson<CustomLayoutSetting>(lj)?.layout; }
                catch (ArgumentException) { StudioLog.Warning("Handedness", "Custom layout unreadable; ignored."); }
            }
            if (_store.TryRead(ModeKey, out var mj))
            {
                try
                {
                    var s = JsonUtility.FromJson<HandednessModeSetting>(mj);
                    if (s != null && s.set) Mode = s.mode == HandednessMode.Custom && !HasCustomLayout ? Profile.defaultMode : s.mode;
                }
                catch (ArgumentException) { StudioLog.Warning("Handedness", "Hand preference unreadable; using the game default."); }
            }
        }
    }
}
