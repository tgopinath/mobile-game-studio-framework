using System.Collections.Generic;
using Studio.Accessibility;
using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    [System.Serializable]
    public sealed class ThemeVariant
    {
        public ColorVisionMode mode = ColorVisionMode.Deuteranopia;
        public UITheme theme;
    }

    /// <summary>Picks the theme for the current preferences: high contrast wins, then a colour-vision variant, then standard.</summary>
    public static class ThemeSelection
    {
        public static UITheme Select(AccessibilityPreferences prefs, UITheme standard, UITheme highContrast, IReadOnlyList<ThemeVariant> variants)
        {
            if (prefs == null) return standard;
            if (prefs.highContrast && highContrast != null) return highContrast;
            if (prefs.colorVision != ColorVisionMode.None && variants != null)
                foreach (var v in variants) if (v != null && v.mode == prefs.colorVision && v.theme != null) return v.theme;
            return standard;
        }
    }

    /// <summary>Keeps <see cref="ThemeContext.Current"/> in step with accessibility preferences.</summary>
    public sealed class ThemeSwitcher : MonoBehaviour
    {
        [SerializeField] private UITheme standard;
        [SerializeField] private UITheme highContrast;
        [SerializeField] private List<ThemeVariant> colorVisionVariants = new List<ThemeVariant>();
        private IAccessibilityService _service;

        private void OnEnable()
        {
            AccessibilityContext.ServiceChanged += Bind;
            Bind(AccessibilityContext.Service);
        }

        private void OnDisable()
        {
            AccessibilityContext.ServiceChanged -= Bind;
            Bind(null);
        }

        private void Bind(IAccessibilityService service)
        {
            if (_service != null) _service.Changed -= Apply;
            _service = service;
            if (_service != null) _service.Changed += Apply;
            Apply();
        }

        private void Apply() => ThemeContext.Current = ThemeSelection.Select(_service?.Preferences, standard, highContrast, colorVisionVariants);
    }

    /// <summary>Scales a Text or TMP_Text by the player's text-size setting (or the OS font scale), and applies bold text.</summary>
    [ExecuteAlways]
    public sealed class TextScaler : MonoBehaviour
    {
        [Tooltip("Captions use captionScale on top of the text scale.")]
        [SerializeField] private bool isCaption;
        private Text _text;
        private TMPro.TMP_Text _tmp;
        private float _baseSize = -1f;
        private TMPro.FontStyles _baseStyle;
        private FontStyle _baseLegacyStyle;
        private IAccessibilityService _service;

        private void OnEnable()
        {
            _text = GetComponent<Text>();
            _tmp = GetComponent<TMPro.TMP_Text>();
            if (_baseSize < 0f)
            {
                _baseSize = _tmp ? _tmp.fontSize : _text ? _text.fontSize : 14f;
                if (_tmp) _baseStyle = _tmp.fontStyle;
                if (_text) _baseLegacyStyle = _text.fontStyle;
            }
            AccessibilityContext.ServiceChanged += Bind;
            Bind(AccessibilityContext.Service);
        }

        private void OnDisable()
        {
            AccessibilityContext.ServiceChanged -= Bind;
            Bind(null);
        }

        private void Bind(IAccessibilityService s)
        {
            if (_service != null) _service.Changed -= Apply;
            _service = s;
            if (_service != null) _service.Changed += Apply;
            Apply();
        }

        public void Apply()
        {
            float scale = _service?.EffectiveTextScale ?? 1f;
            if (isCaption && _service != null) scale *= _service.Preferences.captionScale;
            bool bold = _service != null && _service.System.BoldText;
            if (_tmp)
            {
                _tmp.fontSize = _baseSize * scale;
                _tmp.fontStyle = bold ? _baseStyle | TMPro.FontStyles.Bold : _baseStyle;
            }
            else if (_text)
            {
                _text.fontSize = Mathf.RoundToInt(_baseSize * scale);
                _text.fontStyle = bold && _baseLegacyStyle == FontStyle.Normal ? FontStyle.Bold : _baseLegacyStyle;
            }
        }
    }

    /// <summary>
    /// Shows captions from the accessibility caption bus. Critical cues are always shown (sound may never be the
    /// only signal); others follow the player's caption setting, speech follows the subtitle setting.
    /// Direction is shown with arrows, not colour.
    /// </summary>
    public sealed class CaptionPresenter : MonoBehaviour
    {
        [SerializeField] private Text output;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private bool alwaysShowCritical = true;
        [Min(1)] [SerializeField] private int maxLines = 3;

        private readonly List<(string text, float until)> _lines = new List<(string, float)>();
        private IAccessibilityService _service;

        public IReadOnlyList<(string text, float until)> Lines => _lines;

        private void OnEnable()
        {
            AccessibilityContext.ServiceChanged += Bind;
            Bind(AccessibilityContext.Service);
            Render();
        }

        private void OnDisable()
        {
            AccessibilityContext.ServiceChanged -= Bind;
            Bind(null);
        }

        private void Bind(IAccessibilityService s)
        {
            if (_service != null) _service.Captions.CaptionRaised -= Show;
            _service = s;
            if (_service != null) _service.Captions.CaptionRaised += Show;
        }

        public static bool ShouldShow(CaptionEvent c, IAccessibilityService s, bool alwaysShowCritical)
        {
            if (s == null) return false;
            if (c.IsSpeech) return s.Preferences.subtitles;
            if (c.Importance == CueImportance.Critical && alwaysShowCritical) return true;
            return s.CaptionsOn;
        }

        public static string Format(CaptionEvent c) =>
            c.Direction < -0.33f ? "◀ " + c.Text : c.Direction > 0.33f ? c.Text + " ▶" : c.Text;

        public void Show(CaptionEvent c)
        {
            if (!ShouldShow(c, _service, alwaysShowCritical)) return;
            _lines.Add((Format(c), Time.unscaledTime + c.DurationSeconds));
            while (_lines.Count > maxLines) _lines.RemoveAt(0);
            Render();
        }

        private void Update()
        {
            if (_lines.Count == 0) return;
            int before = _lines.Count;
            _lines.RemoveAll(l => Time.unscaledTime >= l.until);
            if (_lines.Count != before) Render();
        }

        private void Render()
        {
            if (output)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var l in _lines) { if (sb.Length > 0) sb.Append('\n'); sb.Append(l.text); }
                output.text = sb.ToString();
            }
            if (panel) panel.alpha = _lines.Count > 0 ? 1f : 0f;
        }
    }
}
