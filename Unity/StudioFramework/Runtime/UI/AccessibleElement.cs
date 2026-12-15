using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    public enum AccessibleRole { Auto, Button, Toggle, Slider, Header, StaticText, Image, TextField, Dropdown }

    /// <summary>
    /// Screen-reader semantics for a UGUI element: label, hint, role, value and reading order. Selectables
    /// without one get an automatic element (label from their text) when a screen is exposed to the screen reader.
    /// Image-only buttons MUST set a label.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccessibleElement : MonoBehaviour
    {
        [SerializeField] private string label = "";
        [SerializeField] private string hint = "";
        [SerializeField] private AccessibleRole role = AccessibleRole.Auto;
        [Tooltip("Explicit reading position. 0 = automatic (top-to-bottom, left-to-right).")]
        [SerializeField] private int order;
        [Tooltip("Hide decorative elements from the screen reader.")]
        [SerializeField] private bool hidden;

        /// <summary>Optional dynamic value (e.g. "3 of 5 lives").</summary>
        public Func<string> ValueProvider { get; set; }
        public event Action Activated;

        public int Order => order;
        public bool Hidden => hidden;
        public string Hint { get => hint; set => hint = value ?? ""; }

        public string Label
        {
            get => !string.IsNullOrWhiteSpace(label) ? label : AutoLabel(gameObject);
            set => label = value ?? "";
        }

        public AccessibleRole Role
        {
            get
            {
                if (role != AccessibleRole.Auto) return role;
                if (GetComponent<Toggle>()) return AccessibleRole.Toggle;
                if (GetComponent<Slider>()) return AccessibleRole.Slider;
                if (GetComponent<InputField>()) return AccessibleRole.TextField;
                if (GetComponent<Dropdown>()) return AccessibleRole.Dropdown;
                if (GetComponent<Selectable>()) return AccessibleRole.Button;
                if (GetComponent<Image>() && !GetComponent<Text>()) return AccessibleRole.Image;
                return AccessibleRole.StaticText;
            }
            set => role = value;
        }

        public bool Interactable
        {
            get { var s = GetComponent<Selectable>(); return s == null || s.IsInteractable(); }
        }

        public bool IsOn
        {
            get { var t = GetComponent<Toggle>(); return t != null && t.isOn; }
        }

        public string Value
        {
            get
            {
                if (ValueProvider != null) return ValueProvider() ?? "";
                var t = GetComponent<Toggle>();
                if (t) return t.isOn ? "On" : "Off";
                var s = GetComponent<Slider>();
                if (s) return Mathf.RoundToInt(Mathf.InverseLerp(s.minValue, s.maxValue, s.value) * 100f) + "%";
                return "";
            }
        }

        /// <summary>Screen-reader "activate" (double-tap). Returns false if nothing happened.</summary>
        public bool Activate()
        {
            if (!Interactable) return false;
            bool handled = Activated != null;
            Activated?.Invoke();
            var toggle = GetComponent<Toggle>();
            if (toggle) { toggle.isOn = !toggle.isOn; return true; }
            var button = GetComponent<Button>();
            if (button) { button.onClick.Invoke(); return true; }
            return handled;
        }

        public void Increment() => Step(+1);
        public void Decrement() => Step(-1);

        private void Step(int dir)
        {
            var s = GetComponent<Slider>();
            if (!s || !s.IsInteractable()) return;
            float step = s.wholeNumbers ? 1f : (s.maxValue - s.minValue) * 0.1f;
            s.value = Mathf.Clamp(s.value + dir * step, s.minValue, s.maxValue);
        }

        public static string AutoLabel(GameObject go)
        {
            var text = go.GetComponentInChildren<Text>(true);
            if (text != null && !string.IsNullOrWhiteSpace(text.text)) return text.text.Trim();
            var tmp = go.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (tmp != null && !string.IsNullOrWhiteSpace(tmp.text)) return tmp.text.Trim();
            return "";
        }
    }

    /// <summary>Reading order: explicit order first, then rows top-to-bottom, then left-to-right.</summary>
    public static class ReadingOrder
    {
        /// <param name="frames">Screen rects with a top-left origin, as the screen reader uses.</param>
        public static List<int> Sort(IReadOnlyList<Rect> frames, IReadOnlyList<int> explicitOrder)
        {
            var idx = new List<int>();
            for (int i = 0; i < frames.Count; i++) idx.Add(i);
            idx.Sort((a, b) =>
            {
                int oa = explicitOrder[a], ob = explicitOrder[b];
                if (oa > 0 || ob > 0)
                {
                    if (oa > 0 && ob > 0 && oa != ob) return oa.CompareTo(ob);
                    if (oa > 0 && ob <= 0) return -1;
                    if (ob > 0 && oa <= 0) return 1;
                }
                var ra = frames[a]; var rb = frames[b];
                float rowTolerance = Mathf.Min(ra.height, rb.height) * 0.5f;
                if (Mathf.Abs(ra.center.y - rb.center.y) > rowTolerance) return ra.center.y.CompareTo(rb.center.y);
                int x = ra.xMin.CompareTo(rb.xMin);
                return x != 0 ? x : a.CompareTo(b);
            });
            return idx;
        }

        /// <summary>UGUI RectTransform → screen rect with top-left origin.</summary>
        public static Rect TopLeftScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            float x = Mathf.Min(min.x, max.x), w = Mathf.Abs(max.x - min.x);
            float top = Screen.height - Mathf.Max(min.y, max.y), h = Mathf.Abs(max.y - min.y);
            return new Rect(x, top, w, h);
        }
    }
}
