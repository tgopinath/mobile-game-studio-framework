using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    /// <summary>
    /// Builds a settings screen from a <see cref="SettingsPage"/> with plain UGUI, no prefabs or imported assets.
    /// Accessibility choices: every row is at least <see cref="RowHeight"/> tall; toggles show "On"/"Off" text,
    /// not colour alone; sliders and choices use − / + steppers (no drag-only control); every control carries
    /// an <see cref="AccessibleElement"/> with label, hint and live value; text follows the text-size setting.
    /// </summary>
    public sealed class SettingsScreenView : MonoBehaviour
    {
        public const float RowHeight = 56f;
        public const int FontSize = 22;

        private SettingsPage _page;
        private readonly List<(SettingItem item, Text value, AccessibleElement element)> _rows = new List<(SettingItem, Text, AccessibleElement)>();
        private Font _font;

        public RectTransform Content { get; private set; }
        public IReadOnlyList<(SettingItem item, Text value, AccessibleElement element)> Rows => _rows;

        public void Build(SettingsPage page)
        {
            if (_page != null) _page.Changed -= Refresh;
            _page = page;
            _page.Changed += Refresh;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (Transform child in transform) Destroy(child.gameObject);
            _rows.Clear();

            Content = BuildScroll();
            foreach (var item in page.Items) BuildRow(item);
            Refresh();
        }

        private void OnDestroy() { if (_page != null) _page.Changed -= Refresh; }

        public void Refresh()
        {
            foreach (var (item, value, element) in _rows)
            {
                bool available = item.IsAvailable();
                if (value) value.text = item.ValueText();
                foreach (var s in element.GetComponentsInChildren<Selectable>(true)) s.interactable = available;
            }
            var bridge = GetComponentInParent<ScreenReaderBridge>();
            if (bridge) bridge.RefreshValues();
        }

        private RectTransform BuildScroll()
        {
            var scrollGo = New("Scroll", transform, typeof(ScrollRect), typeof(Image), typeof(Mask));
            Stretch((RectTransform)scrollGo.transform);
            scrollGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = false;
            var content = New("Content", scrollGo.transform, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var rt = (RectTransform)content.transform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 16, 16); layout.spacing = 8;
            layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = rt; scroll.horizontal = false;
            return rt;
        }

        private void BuildRow(SettingItem item)
        {
            var row = New(item.Id, Content, typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.GetComponent<LayoutElement>().minHeight = RowHeight;
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false;

            var label = Label(row.transform, item.Label, item.Kind == SettingKind.Header ? FontStyle.Bold : FontStyle.Normal, flexible: true);
            var element = row.AddComponent<AccessibleElement>();
            element.Label = item.Label;
            element.Hint = item.Hint;

            if (item.Kind == SettingKind.Header)
            {
                element.Role = AccessibleRole.Header;
                label.color = Theme(ColorRole.TextMuted);
                _rows.Add((item, null, element));
                return;
            }

            Text value = null;
            switch (item.Kind)
            {
                case SettingKind.Toggle:
                    value = Label(row.transform, "", FontStyle.Bold);
                    var toggleButton = ButtonWith(row.transform, "Change", () => item.SetBool?.Invoke(!(item.GetBool?.Invoke() ?? false)));
                    Describe(toggleButton, item, () => item.ValueText());
                    element.Role = AccessibleRole.StaticText;
                    break;
                case SettingKind.Slider:
                case SettingKind.Choice:
                    var minus = ButtonWith(row.transform, "−", () => item.Nudge(-1));
                    Describe(minus, item, () => item.ValueText(), "Decrease " + item.Label);
                    value = Label(row.transform, "", FontStyle.Bold);
                    value.alignment = TextAnchor.MiddleCenter;
                    value.GetComponent<LayoutElement>().minWidth = 140;
                    var plus = ButtonWith(row.transform, "+", () => item.Nudge(+1));
                    Describe(plus, item, () => item.ValueText(), "Increase " + item.Label);
                    break;
                case SettingKind.Action:
                    var b = ButtonWith(row.transform, "Open", () => item.Invoke?.Invoke());
                    Describe(b, item, item.InfoText, item.Label);
                    if (item.InfoText != null) value = Label(row.transform, "", FontStyle.Normal);
                    break;
                case SettingKind.Info:
                    value = Label(row.transform, "", FontStyle.Normal);
                    break;
            }
            element.ValueProvider = () => item.ValueText();
            _rows.Add((item, value, element));
        }

        private static void Describe(Button b, SettingItem item, System.Func<string> value, string label = null)
        {
            var e = b.gameObject.AddComponent<AccessibleElement>();
            e.Label = label ?? item.Label;
            e.Hint = item.Hint;
            e.ValueProvider = value;
        }

        private Text Label(Transform parent, string text, FontStyle style, bool flexible = false)
        {
            var go = New("Label", parent, typeof(Text), typeof(LayoutElement), typeof(TextScaler));
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = FontSize; t.fontStyle = style; t.text = text;
            t.alignment = TextAnchor.MiddleLeft; t.color = Theme(ColorRole.Text);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (flexible) go.GetComponent<LayoutElement>().flexibleWidth = 1;
            return t;
        }

        private Button ButtonWith(Transform parent, string text, System.Action onClick)
        {
            var go = New("Button", parent, typeof(Image), typeof(Button), typeof(LayoutElement));
            var le = go.GetComponent<LayoutElement>();
            le.minWidth = RowHeight; le.minHeight = RowHeight; le.preferredWidth = text.Length > 2 ? 120 : RowHeight;
            go.GetComponent<Image>().color = Theme(ColorRole.Primary);
            var label = Label(go.transform, text, FontStyle.Bold);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Theme(ColorRole.OnPrimary);
            Stretch((RectTransform)label.transform);
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => { onClick(); Refresh(); });
            return button;
        }

        private static Color Theme(ColorRole role) => ThemeContext.Current != null ? ThemeContext.Current.Get(role) : DefaultColor(role);

        private static Color DefaultColor(ColorRole role)
        {
            switch (role)
            {
                case ColorRole.Primary: return new Color32(0x2F, 0x6F, 0xDB, 0xFF);
                case ColorRole.TextMuted: return new Color32(0xA9, 0xB1, 0xC1, 0xFF);
                default: return Color.white;
            }
        }

        private static GameObject New(string name, Transform parent, params System.Type[] components)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            foreach (var c in components) go.AddComponent(c);
            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
