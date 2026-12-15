using UnityEngine;

namespace Studio.Platform
{
    public enum HapticKind { Selection, Light, Medium, Heavy, Success, Failure }

    /// <summary>
    /// Haptic feedback. Haptics must never be the only signal for anything (see accessibility strategy).
    /// Players can turn it off; <see cref="Enabled"/> is wired to accessibility settings in Phase 3.
    /// </summary>
    public interface IHaptics
    {
        bool Enabled { get; set; }
        void Play(HapticKind kind);
    }

    /// <summary>
    /// Minimal implementation on Unity's Handheld.Vibrate (one fixed buzz), used only for the strong kinds.
    /// Fine-grained patterns (UIImpactFeedbackGenerator, VibrationEffect) need a native provider package.
    /// </summary>
    public sealed class BasicHaptics : IHaptics
    {
        public bool Enabled { get; set; } = true;

        public void Play(HapticKind kind)
        {
            if (!Enabled) return;
            if (kind != HapticKind.Heavy && kind != HapticKind.Failure) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
