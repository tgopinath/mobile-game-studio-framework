using System;
using UnityEngine.Accessibility;

namespace Studio.Accessibility
{
    /// <summary>What the operating system reports. Abstracted so the service is testable without a device.</summary>
    public interface ISystemAccessibility
    {
        float FontScale { get; }
        bool BoldText { get; }
        bool ClosedCaptions { get; }
        bool ScreenReaderOn { get; }
        event Action Changed;
        /// <summary>Sends text to TalkBack/VoiceOver. No-op when no screen reader is running.</summary>
        void Announce(string text);
    }

    /// <summary>Unity 6 accessibility module (Android, iOS; partial on desktop).</summary>
    public sealed class UnitySystemAccessibility : ISystemAccessibility, IDisposable
    {
        public event Action Changed;

        public UnitySystemAccessibility()
        {
            AccessibilitySettings.fontScaleChanged += OnFontScale;
            AccessibilitySettings.boldTextStatusChanged += OnBool;
            AccessibilitySettings.closedCaptioningStatusChanged += OnBool;
            AssistiveSupport.screenReaderStatusChanged += OnBool;
        }

        public float FontScale => AccessibilitySettings.fontScale > 0f ? AccessibilitySettings.fontScale : 1f;
        public bool BoldText => AccessibilitySettings.isBoldTextEnabled;
        public bool ClosedCaptions => AccessibilitySettings.isClosedCaptioningEnabled;
        public bool ScreenReaderOn => AssistiveSupport.isScreenReaderEnabled;

        public void Announce(string text)
        {
            if (!string.IsNullOrWhiteSpace(text) && AssistiveSupport.isScreenReaderEnabled)
                AssistiveSupport.notificationDispatcher.SendAnnouncement(text);
        }

        public void Dispose()
        {
            AccessibilitySettings.fontScaleChanged -= OnFontScale;
            AccessibilitySettings.boldTextStatusChanged -= OnBool;
            AccessibilitySettings.closedCaptioningStatusChanged -= OnBool;
            AssistiveSupport.screenReaderStatusChanged -= OnBool;
        }

        private void OnFontScale(float _) => Changed?.Invoke();
        private void OnBool(bool _) => Changed?.Invoke();
    }

    /// <summary>Settable stand-in for tests and the Editor.</summary>
    public sealed class FakeSystemAccessibility : ISystemAccessibility
    {
        public float FontScale { get; set; } = 1f;
        public bool BoldText { get; set; }
        public bool ClosedCaptions { get; set; }
        public bool ScreenReaderOn { get; set; }
        public event Action Changed;
        public readonly System.Collections.Generic.List<string> Announcements = new System.Collections.Generic.List<string>();
        public void Announce(string text) { if (ScreenReaderOn) Announcements.Add(text); }
        public void RaiseChanged() => Changed?.Invoke();
    }
}
