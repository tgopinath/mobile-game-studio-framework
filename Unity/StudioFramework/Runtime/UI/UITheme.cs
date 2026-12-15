using System;
using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    public enum ColorRole { Background, Surface, Primary, OnPrimary, Text, TextMuted, Focus, Danger, Success }

    /// <summary>
    /// A game's UI palette and sizing. Each game ships its own theme (and a high-contrast variant in Phase 3);
    /// components reference roles, never raw colours, so a theme swap restyles everything.
    /// </summary>
    [CreateAssetMenu(menuName = "Studio/UI Theme", fileName = "UITheme")]
    public sealed class UITheme : ScriptableObject
    {
        public Color background = new Color32(0x12, 0x14, 0x1A, 0xFF);
        public Color surface = new Color32(0x1E, 0x22, 0x2B, 0xFF);
        public Color primary = new Color32(0x2F, 0x6F, 0xDB, 0xFF);
        public Color onPrimary = Color.white;
        public Color text = new Color32(0xF2, 0xF4, 0xF8, 0xFF);
        public Color textMuted = new Color32(0xA9, 0xB1, 0xC1, 0xFF);
        public Color focus = new Color32(0xFF, 0xD1, 0x4A, 0xFF);
        public Color danger = new Color32(0xF2, 0x5C, 0x54, 0xFF);
        public Color success = new Color32(0x3F, 0xC1, 0x7A, 0xFF);
        [Tooltip("Minimum touch target in density-independent points (48 matches Android; iOS asks for 44 pt).")]
        [Min(44)] public float minTouchTargetDp = 48f;

        public Color Get(ColorRole role)
        {
            switch (role)
            {
                case ColorRole.Background: return background;
                case ColorRole.Surface: return surface;
                case ColorRole.Primary: return primary;
                case ColorRole.OnPrimary: return onPrimary;
                case ColorRole.Text: return text;
                case ColorRole.TextMuted: return textMuted;
                case ColorRole.Focus: return focus;
                case ColorRole.Danger: return danger;
                default: return success;
            }
        }
    }

    /// <summary>Holds the active theme. Accessibility (Phase 3) switches it for high contrast.</summary>
    public static class ThemeContext
    {
        private static UITheme _current;
        public static event Action<UITheme> Changed;

        public static UITheme Current
        {
            get => _current;
            set { if (_current == value) return; _current = value; Changed?.Invoke(value); }
        }
    }

    /// <summary>Paints a Graphic with a theme role and follows theme changes.</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class ThemedGraphic : MonoBehaviour
    {
        [SerializeField] private ColorRole role = ColorRole.Surface;
        private Graphic _graphic;

        public ColorRole Role { get => role; set { role = value; Apply(ThemeContext.Current); } }

        private void OnEnable()
        {
            _graphic = GetComponent<Graphic>();
            ThemeContext.Changed += Apply;
            Apply(ThemeContext.Current);
        }

        private void OnDisable() => ThemeContext.Changed -= Apply;

        private void Apply(UITheme theme)
        {
            if (theme != null && _graphic != null) _graphic.color = theme.Get(role);
        }
    }

    /// <summary>WCAG relative-luminance contrast, used to check theme pairs in tests and the editor.</summary>
    public static class ContrastMath
    {
        public static float Ratio(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        private static float Luminance(Color c) => 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        private static float Lin(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
    }
}
