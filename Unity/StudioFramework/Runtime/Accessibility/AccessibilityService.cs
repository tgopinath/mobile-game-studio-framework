using System;
using System.Threading;
using System.Threading.Tasks;
using Studio.Core;
using UnityEngine;

namespace Studio.Accessibility
{
    public enum AnnouncementPriority { Polite, Important }

    public readonly struct Announcement
    {
        public readonly string Text;
        public readonly AnnouncementPriority Priority;
        public Announcement(string text, AnnouncementPriority priority) { Text = text; Priority = priority; }
    }

    public interface IAccessibilityService
    {
        /// <summary>Read-only view; change through <see cref="Update"/>.</summary>
        AccessibilityPreferences Preferences { get; }
        ICaptionBus Captions { get; }
        ISystemAccessibility System { get; }

        float EffectiveTextScale { get; }
        bool CaptionsOn { get; }
        bool ScreenReaderOn { get; }
        bool ReducedMotion { get; }
        FlashGuard Flash { get; }

        /// <summary>Raised after any preference or relevant OS setting changes.</summary>
        event Action Changed;
        /// <summary>Raised for every announcement, so a visual toast can mirror what the screen reader says.</summary>
        event Action<Announcement> Announced;

        void Update(Action<AccessibilityPreferences> change);
        void ResetToDefaults();
        void Announce(string text, AnnouncementPriority priority = AnnouncementPriority.Polite);
    }

    /// <summary>
    /// Owns accessibility preferences, merges them with OS settings (font scale, bold text, closed captions,
    /// screen reader) and persists them. Every other module reads accessibility state from here.
    /// </summary>
    public sealed class AccessibilityService : IAccessibilityService, IStudioService
    {
        public const string SettingsKey = "accessibility.settings";
        private readonly ISettingsStore _store;
        private readonly AccessibilityPreferences _defaults;

        public AccessibilityPreferences Preferences { get; private set; }
        public ICaptionBus Captions { get; }
        public ISystemAccessibility System { get; }
        public FlashGuard Flash { get; }

        public event Action Changed;
        public event Action<Announcement> Announced;

        /// <param name="gameDefaults">A game's defaults (e.g. captions on for a dialogue-heavy game). Null = framework defaults.</param>
        public AccessibilityService(ISystemAccessibility system, ISettingsStore store = null, AccessibilityPreferences gameDefaults = null, ICaptionBus captions = null)
        {
            System = system ?? throw new ArgumentNullException(nameof(system));
            _store = store;
            _defaults = gameDefaults?.Clone() ?? new AccessibilityPreferences();
            Captions = captions ?? new CaptionBus();
            Preferences = Load();
            Flash = new FlashGuard(() => Preferences.reduceFlashing);
            System.Changed += OnSystemChanged;
        }

        public float EffectiveTextScale => Mathf.Clamp(
            Preferences.followSystemTextSize ? System.FontScale : Preferences.textScale,
            AccessibilityPreferences.MinTextScale, AccessibilityPreferences.MaxTextScale);

        public bool CaptionsOn => Preferences.captions == FollowSystem.On ||
                                  (Preferences.captions == FollowSystem.FollowSystem && System.ClosedCaptions);

        public bool ScreenReaderOn => System.ScreenReaderOn;
        public bool ReducedMotion => Preferences.reducedMotion;

        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ShutdownAsync()
        {
            System.Changed -= OnSystemChanged;
            Save();
            return Task.CompletedTask;
        }

        public void Update(Action<AccessibilityPreferences> change)
        {
            if (change == null) return;
            var copy = Preferences.Clone();
            change(copy);
            copy.Clamp();
            Preferences = copy;
            Save();
            Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            Preferences = _defaults.Clone();
            Save();
            Changed?.Invoke();
        }

        public void Announce(string text, AnnouncementPriority priority = AnnouncementPriority.Polite)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            System.Announce(text);
            Announced?.Invoke(new Announcement(text, priority));
        }

        private void OnSystemChanged() => Changed?.Invoke();

        private AccessibilityPreferences Load()
        {
            if (_store != null && _store.TryRead(SettingsKey, out var json))
            {
                var p = AccessibilityPreferences.FromJson(json);
                if (p != null) return p;
                StudioLog.Warning("Accessibility", "Saved accessibility settings were unreadable; using defaults.");
            }
            return _defaults.Clone();
        }

        private void Save() => _store?.Write(SettingsKey, Preferences.ToJson());
    }

    /// <summary>
    /// Where MonoBehaviours (text scalers, theme switchers, caption presenters) find the service.
    /// Set once by the game's bootstrap.
    /// </summary>
    public static class AccessibilityContext
    {
        private static IAccessibilityService _service;
        public static event Action<IAccessibilityService> ServiceChanged;

        public static IAccessibilityService Service
        {
            get => _service;
            set { if (_service == value) return; _service = value; ServiceChanged?.Invoke(value); }
        }
    }
}
