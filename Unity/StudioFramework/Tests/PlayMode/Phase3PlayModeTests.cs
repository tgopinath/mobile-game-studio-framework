using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Studio.Accessibility;
using Studio.Handedness;
using Studio.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Studio.Tests.PlayMode
{
    public class Phase3PlayModeTests
    {
        private readonly List<Object> _spawned = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var o in _spawned) if (o != null) Object.Destroy(o);
            _spawned.Clear();
            AccessibilityContext.Service = null;
            yield return null;
        }

        private static void SetPrivate(object target, string field, object value) =>
            target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(target, value);

        private GameObject Canvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _spawned.Add(go);
            _spawned.Add(new GameObject("EventSystem", typeof(EventSystem)));
            return go;
        }

        private static Button MakeButton(Transform parent, string text, Vector2 pos)
        {
            var b = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
            b.transform.SetParent(parent, false);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200, 60);
            rt.anchoredPosition = pos;
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text));
            t.transform.SetParent(b.transform, false);
            t.GetComponent<Text>().text = text;
            return b.GetComponent<Button>();
        }

        [UnityTest]
        public IEnumerator Screen_reader_bridge_exposes_only_the_top_screen_in_reading_order()
        {
            var canvas = Canvas();
            canvas.SetActive(false);
            var home = new GameObject("home", typeof(RectTransform), typeof(CanvasGroup), typeof(UIScreen));
            home.transform.SetParent(canvas.transform, false);
            Stretch(home);
            int clicks = 0;
            var lower = MakeButton(home.transform, "Settings", new Vector2(0, -100));
            var upper = MakeButton(home.transform, "Play", new Vector2(0, 100));
            upper.onClick.AddListener(() => clicks++);
            var icon = new GameObject("icon", typeof(RectTransform), typeof(Image), typeof(Button));
            icon.transform.SetParent(home.transform, false);
            icon.AddComponent<AccessibleElement>().Label = "Close";

            var dialog = new GameObject("dialog", typeof(RectTransform), typeof(CanvasGroup), typeof(UIScreen));
            dialog.transform.SetParent(canvas.transform, false);
            SetPrivate(dialog.GetComponent<UIScreen>(), "isModal", true);
            MakeButton(dialog.transform, "OK", Vector2.zero);

            var nav = canvas.AddComponent<ScreenNavigator>();
            SetPrivate(nav, "rootScreenId", "home");
            var bridge = canvas.AddComponent<ScreenReaderBridge>();
            canvas.SetActive(true);
            yield return null;
            bridge.Rebuild();

            var labels = bridge.Ordered.ConvertAll(e => e.Label);
            Assert.AreEqual("Play", labels[0], "top of screen first");
            CollectionAssert.Contains(labels, "Settings");
            CollectionAssert.Contains(labels, "Close", "icon button uses its explicit label");
            Assert.AreEqual(3, bridge.Hierarchy.rootNodes.Count);

            AccessibilityNodeInvoke(bridge, "Play");
            Assert.AreEqual(1, clicks, "screen-reader activate presses the button");

            nav.Push("dialog");
            yield return null;
            var modal = bridge.Ordered.ConvertAll(e => e.Label);
            CollectionAssert.AreEqual(new[] { "OK" }, modal, "covered screen is hidden from the screen reader");
        }

        private static void AccessibilityNodeInvoke(ScreenReaderBridge bridge, string label)
        {
            foreach (var kv in bridge.Nodes) if (kv.Value.Label == label) { kv.Value.Activate(); return; }
            Assert.Fail("no node " + label);
        }

        private static void Stretch(GameObject go)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator Layout_applier_places_controls_and_editor_saves_only_valid_layouts()
        {
            var canvas = Canvas();
            var root = new GameObject("Controls", typeof(RectTransform), typeof(OnScreenControlsRoot), typeof(HandednessLayoutApplier), typeof(LayoutEditor));
            root.transform.SetParent(canvas.transform, false);
            Stretch(root);
            foreach (var n in new[] { "jump", "stick" })
            {
                var c = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
                c.transform.SetParent(root.transform, false);
            }
            var profile = ScriptableObject.CreateInstance<HandednessProfile>();
            _spawned.Add(profile);
            profile.rightHand.controls.Add(new ControlPlacement { controlName = "jump", anchor = new Vector2(0.85f, 0.25f), sizeDp = 72 });
            profile.rightHand.controls.Add(new ControlPlacement { controlName = "stick", anchor = new Vector2(0.15f, 0.25f), sizeDp = 96 });
            var service = new HandednessService(profile);
            var applier = root.GetComponent<HandednessLayoutApplier>();
            applier.Bind(service);
            yield return null;

            var jump = (RectTransform)root.transform.Find("jump");
            Assert.AreEqual(new Vector2(0.85f, 0.25f), jump.anchorMin);
            service.SetMode(HandednessMode.Left);
            Assert.AreEqual(0.15f, jump.anchorMin.x, 1e-4, "left-hand mode mirrored the control");

            var editor = root.GetComponent<LayoutEditor>();
            editor.Bind(service);
            editor.BeginEditing();
            Assert.IsFalse(root.transform.Find("jump").GetComponent<OnScreenButton>().enabled, "controls are inert while editing");
            editor.MoveTo("jump", editor.Draft.Find("stick").anchor);
            Assert.IsNotEmpty(editor.Issues);
            Assert.IsFalse(editor.Save().IsSuccess, "overlapping layout refused");
            editor.Nudge("jump", new Vector2(0f, 0.4f));
            editor.Resize("jump", LayoutEditor.ResizeStepDp);
            var saved = editor.Save();
            Assert.IsTrue(saved.IsSuccess, saved.ToString());
            Assert.AreEqual(HandednessMode.Custom, service.Mode);
            Assert.IsTrue(root.transform.Find("jump").GetComponent<OnScreenButton>().enabled);
        }

        [UnityTest]
        public IEnumerator Settings_view_builds_accessible_rows_and_buttons_change_values()
        {
            var canvas = Canvas();
            var a = new AccessibilityService(new FakeSystemAccessibility());
            AccessibilityContext.Service = a;
            var page = StandardSettings.Build(new StandardSettingsSources { Accessibility = a });
            var go = new GameObject("Settings", typeof(RectTransform), typeof(SettingsScreenView));
            go.transform.SetParent(canvas.transform, false);
            Stretch(go);
            var view = go.GetComponent<SettingsScreenView>();
            view.Build(page);
            yield return null;

            Assert.AreEqual(page.Items.Count, view.Rows.Count);
            foreach (var row in view.Rows)
            {
                Assert.IsFalse(string.IsNullOrEmpty(row.element.Label), row.item.Id);
                Assert.GreaterOrEqual(row.element.GetComponent<LayoutElement>().minHeight, SettingsScreenView.RowHeight);
            }
            var contrast = view.Rows[page.Items.FindIndex(i => i.Id == "contrast")];
            Assert.AreEqual("Off", contrast.value.text);
            contrast.element.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsTrue(a.Preferences.highContrast);
            Assert.AreEqual("On", contrast.value.text, "state shown as text, not colour");

            var size = view.Rows[page.Items.FindIndex(i => i.Id == "text.size")];
            var buttons = size.element.GetComponentsInChildren<Button>();
            buttons[buttons.Length - 1].onClick.Invoke();
            Assert.AreEqual("115%", size.value.text);
        }
    }
}
