using System;
using System.Collections.Generic;
using NUnit.Framework;
using Studio.Platform;
using Studio.UI;
using UnityEngine;

namespace Studio.Tests
{
    public class UIAndPlatformTests
    {
        [Test]
        public void Screen_stack_modals_back_and_root()
        {
            var m = new ScreenStackModel();
            m.Push("home", false);
            m.Push("shop", false);
            m.Push("confirm", true);
            CollectionAssert.AreEqual(new[] { "shop", "confirm" }, m.Visible(), "modal shows the screen beneath");

            Assert.AreEqual(BackOutcome.HandledByScreen, m.Back(id => id == "confirm", out _));
            Assert.AreEqual(BackOutcome.Popped, m.Back(_ => false, out var popped));
            Assert.AreEqual("confirm", popped);
            CollectionAssert.AreEqual(new[] { "shop" }, m.Visible());
            m.Back(_ => false, out _);
            Assert.AreEqual(BackOutcome.AtRoot, m.Back(_ => false, out _), "root never pops");
            Assert.AreEqual("home", m.Top);

            Assert.Throws<InvalidOperationException>(() => m.Push("home", false));
            Assert.Throws<InvalidOperationException>(() => new ScreenStackModel().Push("x", true));
        }

        [Test]
        public void Default_theme_meets_wcag_contrast_for_its_text_and_ui_pairs()
        {
            var t = ScriptableObject.CreateInstance<UITheme>();
            var textPairs = new List<(Color fg, Color bg, string name)>
            {
                (t.text, t.background, "text/background"),
                (t.text, t.surface, "text/surface"),
                (t.textMuted, t.surface, "textMuted/surface"),
                (t.onPrimary, t.primary, "onPrimary/primary"),
            };
            foreach (var p in textPairs)
                Assert.GreaterOrEqual(ContrastMath.Ratio(p.fg, p.bg), 4.5f, p.name);
            foreach (var ui in new[] { t.primary, t.focus, t.danger, t.success })
                Assert.GreaterOrEqual(ContrastMath.Ratio(ui, t.surface), 3f, "UI component vs surface");
            UnityEngine.Object.DestroyImmediate(t);
        }

        [Test]
        public void Contrast_math_matches_known_values()
        {
            Assert.AreEqual(21f, ContrastMath.Ratio(Color.white, Color.black), 0.01f);
            Assert.AreEqual(1f, ContrastMath.Ratio(Color.gray, Color.gray), 0.001f);
        }

        [Test]
        public void Touch_target_minimum_uses_density_independent_points()
        {
            Assert.IsTrue(TouchTargets.MeetsMinimum(new Vector2(48, 48), 160, 48));
            Assert.IsFalse(TouchTargets.MeetsMinimum(new Vector2(100, 100), 480, 48), "100 px at 480 dpi is ~33 dp");
            Assert.IsTrue(TouchTargets.MeetsMinimum(new Vector2(144, 144), 480, 48));
        }

        [Test]
        public void Safe_area_to_anchors()
        {
            SafeAreaMath.ToAnchors(new Rect(0, 100, 1000, 1800), 1000, 2000, out var min, out var max);
            Assert.AreEqual(new Vector2(0f, 0.05f), min);
            Assert.AreEqual(new Vector2(1f, 0.95f), max);
            SafeAreaMath.ToAnchors(new Rect(0, 0, 10, 10), 0, 0, out min, out max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }

        [Test]
        public void Editor_permission_simulation_supports_denied_flows()
        {
            var svc = new UnityPermissionService();
            var previous = UnityPermissionService.EditorSimulatedStatus;
            try
            {
                UnityPermissionService.EditorSimulatedStatus = PermissionStatus.Denied;
                Assert.AreEqual(PermissionStatus.Denied, svc.GetStatus(PermissionKind.Microphone));
                Assert.AreEqual(PermissionStatus.Denied, svc.RequestAsync(PermissionKind.Microphone).GetAwaiter().GetResult());
            }
            finally { UnityPermissionService.EditorSimulatedStatus = previous; }
        }
    }
}
