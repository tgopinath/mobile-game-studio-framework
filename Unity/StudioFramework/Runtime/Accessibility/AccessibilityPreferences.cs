using System;
using UnityEngine;

namespace Studio.Accessibility
{
    public enum FollowSystem { FollowSystem, On, Off }

    public enum ColorVisionMode { None, Protanopia, Deuteranopia, Tritanopia, Monochrome }

    /// <summary>
    /// A player's accessibility preferences. Persisted under "accessibility.settings" and meant to follow the
    /// player across games once accounts exist (Phase 5); games may set different defaults.
    /// </summary>
    [Serializable]
    public sealed class AccessibilityPreferences
    {
        public const int CurrentVersion = 1;
        public const float MinTextScale = 0.85f;
        public const float MaxTextScale = 2f;

        public int version = CurrentVersion;

        [Header("Visual")]
        [Tooltip("Use the device's font size setting.")]
        public bool followSystemTextSize = true;
        [Range(MinTextScale, MaxTextScale)] public float textScale = 1f;
        [Range(0.8f, 1.5f)] public float uiScale = 1f;
        public bool highContrast;
        public ColorVisionMode colorVision = ColorVisionMode.None;
        [Tooltip("Remove camera shake, parallax, large movement and non-essential animation.")]
        public bool reducedMotion;
        [Tooltip("Remove flashing entirely. Flashing is always limited to 3 per second regardless.")]
        public bool reduceFlashing;
        public bool reducedClutter;

        [Header("Hearing")]
        public FollowSystem captions = FollowSystem.FollowSystem;
        public bool subtitles = true;
        [Range(0.75f, 2f)] public float captionScale = 1f;

        [Header("Motor")]
        public bool haptics = true;
        [Tooltip("Hold actions that support it become tap-to-toggle.")]
        public bool preferToggle;
        [Range(0.25f, 3f)] public float holdDurationScale = 1f;
        [Range(0.5f, 1f)] public float gameSpeed = 1f;
        public bool simplifiedControls;

        [Header("Cognitive")]
        public bool confirmDestructiveActions = true;
        public bool showHints = true;

        public string ToJson() => JsonUtility.ToJson(this);

        public static AccessibilityPreferences FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var p = JsonUtility.FromJson<AccessibilityPreferences>(json);
                if (p == null || p.version > CurrentVersion) return null;
                p.Clamp();
                return p;
            }
            catch (ArgumentException) { return null; }
        }

        public AccessibilityPreferences Clone() => FromJson(ToJson());

        public void Clamp()
        {
            textScale = Mathf.Clamp(textScale, MinTextScale, MaxTextScale);
            uiScale = Mathf.Clamp(uiScale, 0.8f, 1.5f);
            captionScale = Mathf.Clamp(captionScale, 0.75f, 2f);
            holdDurationScale = Mathf.Clamp(holdDurationScale, 0.25f, 3f);
            gameSpeed = Mathf.Clamp(gameSpeed, 0.5f, 1f);
        }
    }
}
