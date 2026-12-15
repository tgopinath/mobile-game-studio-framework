using System.Collections.Generic;
using NUnit.Framework;
using Studio.Accessibility;
using Studio.Animation;
using Studio.Core;
using Studio.UI;
using UnityEngine;

namespace Studio.Tests
{
    public class AccessibilityTests
    {
        [Test]
        public void Text_scale_follows_the_device_until_the_player_overrides_it()
        {
            var os = new FakeSystemAccessibility { FontScale = 1.3f };
            var a = new AccessibilityService(os);
            Assert.AreEqual(1.3f, a.EffectiveTextScale, 1e-4);
            os.FontScale = 5f;
            Assert.AreEqual(AccessibilityPreferences.MaxTextScale, a.EffectiveTextScale, 1e-4, "clamped");
            a.Update(p => { p.followSystemTextSize = false; p.textScale = 1.6f; });
            Assert.AreEqual(1.6f, a.EffectiveTextScale, 1e-4);
        }

        [Test]
        public void Captions_follow_the_device_setting_by_default()
        {
            var os = new FakeSystemAccessibility();
            var a = new AccessibilityService(os);
            Assert.IsFalse(a.CaptionsOn);
            os.ClosedCaptions = true;
            Assert.IsTrue(a.CaptionsOn);
            a.Update(p => p.captions = FollowSystem.Off);
            Assert.IsFalse(a.CaptionsOn);
        }

        [Test]
        public void Os_changes_and_updates_raise_changed()
        {
            var os = new FakeSystemAccessibility();
            var a = new AccessibilityService(os);
            int changes = 0;
            a.Changed += () => changes++;
            os.RaiseChanged();
            a.Update(p => p.highContrast = true);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void Announcements_reach_the_screen_reader_only_when_it_is_on_but_always_raise_the_event()
        {
            var os = new FakeSystemAccessibility();
            var a = new AccessibilityService(os);
            var seen = new List<string>();
            a.Announced += x => seen.Add(x.Text);
            a.Announce("Level complete");
            os.ScreenReaderOn = true;
            a.Announce("Paused");
            CollectionAssert.AreEqual(new[] { "Level complete", "Paused" }, seen);
            CollectionAssert.AreEqual(new[] { "Paused" }, os.Announcements);
        }

        [Test]
        public void Preferences_persist_clamp_and_reset_to_game_defaults()
        {
            var store = new InMemorySettingsStore();
            var gameDefaults = new AccessibilityPreferences { captions = FollowSystem.On };
            var a = new AccessibilityService(new FakeSystemAccessibility(), store, gameDefaults);
            Assert.IsTrue(a.CaptionsOn, "game default applied");
            a.Update(p => { p.reducedMotion = true; p.gameSpeed = 0.1f; });
            Assert.AreEqual(0.5f, a.Preferences.gameSpeed, 1e-5, "clamped to the minimum");

            var b = new AccessibilityService(new FakeSystemAccessibility(), store, gameDefaults);
            Assert.IsTrue(b.ReducedMotion);
            b.ResetToDefaults();
            Assert.IsFalse(b.ReducedMotion);
            Assert.AreEqual(FollowSystem.On, b.Preferences.captions);

            store.Write(AccessibilityService.SettingsKey, "{broken");
            Assert.IsFalse(new AccessibilityService(new FakeSystemAccessibility(), store).ReducedMotion);
        }

        [Test]
        public void Preferences_are_not_mutated_from_outside_update()
        {
            var a = new AccessibilityService(new FakeSystemAccessibility());
            var before = a.Preferences;
            a.Update(p => p.highContrast = true);
            Assert.IsFalse(before.highContrast, "Update works on a copy");
            Assert.IsTrue(a.Preferences.highContrast);
        }

        [Test]
        public void Flash_guard_allows_at_most_three_per_second()
        {
            var g = new FlashGuard();
            Assert.IsTrue(g.TryFlash(0.0));
            Assert.IsTrue(g.TryFlash(0.2));
            Assert.IsTrue(g.TryFlash(0.4));
            Assert.IsFalse(g.TryFlash(0.6));
            Assert.IsFalse(g.TryFlash(0.99));
            Assert.IsTrue(g.TryFlash(1.0), "first flash left the window");
            Assert.AreEqual(2, g.Denied);

            bool off = true;
            var disabled = new FlashGuard(() => off);
            Assert.IsFalse(disabled.TryFlash(0), "remove flashing = no flashes at all");
        }

        [Test]
        public void Colour_vision_simulation_catches_red_green_palettes()
        {
            var redGreen = new List<Color> { new Color(0.85f, 0.15f, 0.15f), new Color(0.2f, 0.6f, 0.2f) };
            Assert.Greater(ColorVision.MinPairDistance(redGreen, ColorVisionMode.None), 40f);
            Assert.Less(ColorVision.MinPairDistance(redGreen, ColorVisionMode.Deuteranopia), 25f, "much closer for deuteranopia");
            var grey = ColorVision.Simulate(new Color(0.2f, 0.6f, 0.9f), ColorVisionMode.Monochrome);
            Assert.AreEqual(grey.r, grey.g, 1e-5);
            Assert.AreEqual(grey.g, grey.b, 1e-5);
            var white = ColorVision.Simulate(Color.white, ColorVisionMode.Protanopia);
            Assert.Less(ColorVision.Distance(white, Color.white), 1f, "white stays white");
        }

        [Test]
        public void Default_theme_status_colours_stay_distinguishable_for_colour_blind_players()
        {
            var t = ScriptableObject.CreateInstance<UITheme>();
            var status = new List<Color> { t.danger, t.success, t.focus };
            foreach (ColorVisionMode m in System.Enum.GetValues(typeof(ColorVisionMode)))
            {
                if (m == ColorVisionMode.Monochrome) continue; // monochrome relies on icons/text, checked by design review
                Assert.Greater(ColorVision.MinPairDistance(status, m), 10f, m.ToString());
            }
            Object.DestroyImmediate(t);
        }

        [Test]
        public void Theme_selection_prefers_high_contrast_then_colour_vision_variant()
        {
            var std = ScriptableObject.CreateInstance<UITheme>();
            var hc = ScriptableObject.CreateInstance<UITheme>();
            var deut = ScriptableObject.CreateInstance<UITheme>();
            var variants = new List<ThemeVariant> { new ThemeVariant { mode = ColorVisionMode.Deuteranopia, theme = deut } };
            var p = new AccessibilityPreferences();
            Assert.AreSame(std, ThemeSelection.Select(p, std, hc, variants));
            p.colorVision = ColorVisionMode.Deuteranopia;
            Assert.AreSame(deut, ThemeSelection.Select(p, std, hc, variants));
            p.colorVision = ColorVisionMode.Tritanopia;
            Assert.AreSame(std, ThemeSelection.Select(p, std, hc, variants), "no variant: standard");
            p.highContrast = true;
            Assert.AreSame(hc, ThemeSelection.Select(p, std, hc, variants));
            Object.DestroyImmediate(std); Object.DestroyImmediate(hc); Object.DestroyImmediate(deut);
        }

        [Test]
        public void Captions_critical_always_shown_speech_follows_subtitles_and_direction_uses_arrows()
        {
            var a = new AccessibilityService(new FakeSystemAccessibility());
            a.Update(p => p.captions = FollowSystem.Off);
            Assert.IsTrue(CaptionPresenter.ShouldShow(new CaptionEvent("[alarm]", CueImportance.Critical, 2, 0), a, true));
            Assert.IsFalse(CaptionPresenter.ShouldShow(new CaptionEvent("[coin]", CueImportance.Informative, 2, 0), a, true));
            Assert.IsTrue(CaptionPresenter.ShouldShow(new CaptionEvent("Hello", CueImportance.Informative, 2, 0, isSpeech: true), a, true));
            a.Update(p => p.subtitles = false);
            Assert.IsFalse(CaptionPresenter.ShouldShow(new CaptionEvent("Hello", CueImportance.Informative, 2, 0, isSpeech: true), a, true));
            Assert.AreEqual("◀ [steps]", CaptionPresenter.Format(new CaptionEvent("[steps]", CueImportance.Informative, 2, -1)));
            Assert.AreEqual("[steps] ▶", CaptionPresenter.Format(new CaptionEvent("[steps]", CueImportance.Informative, 2, 0.8f)));
        }

        [Test]
        public void Motion_policy_and_tweens_respect_reduced_motion()
        {
            Assert.AreEqual(0.3f, MotionPolicy.Duration(0.3f, MotionKind.Movement, false), 1e-5);
            Assert.AreEqual(0f, MotionPolicy.Duration(0.3f, MotionKind.Movement, true));
            Assert.AreEqual(0.15f, MotionPolicy.Duration(0.3f, MotionKind.Fade, true), 1e-5);
            Assert.IsFalse(MotionPolicy.Allowed(MotionKind.Decorative, true));

            float value = -1;
            var instant = new Tween(0f, k => value = k);
            Assert.IsTrue(instant.Done);
            Assert.AreEqual(1f, value);

            var t = new Tween(1f, k => value = k, Ease.Linear);
            t.Step(0.25f);
            Assert.AreEqual(0.25f, value, 1e-5);
            bool completed = false;
            t.Completed += () => completed = true;
            t.Step(1f);
            Assert.IsTrue(t.Done && completed);
            Assert.AreEqual(1f, value);
        }

        [Test]
        public void Reading_order_is_explicit_first_then_rows_then_columns()
        {
            // Top-left origin: smaller y is higher on screen.
            var frames = new List<Rect>
            {
                new Rect(200, 100, 100, 50), // 0: row 1, right
                new Rect(0, 102, 100, 50),   // 1: row 1, left (slightly lower but same row)
                new Rect(0, 300, 100, 50),   // 2: row 2
                new Rect(0, 500, 100, 50),   // 3: explicit first
            };
            var order = ReadingOrder.Sort(frames, new List<int> { 0, 0, 0, 1 });
            CollectionAssert.AreEqual(new[] { 3, 1, 0, 2 }, order);
        }
    }

    public class HandednessTests
    {
        private static Studio.Handedness.HandednessProfile Profile()
        {
            var p = ScriptableObject.CreateInstance<Studio.Handedness.HandednessProfile>();
            p.profileId = "test";
            p.rightHand.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "stick", anchor = new Vector2(0.8f, 0.2f), sizeDp = 120 });
            p.rightHand.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "jump", anchor = new Vector2(0.15f, 0.2f), sizeDp = 72 });
            p.rightHand.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "pause", anchor = new Vector2(0.95f, 0.9f), sizeDp = 48 });
            p.doNotMirror.Add("pause");
            return p;
        }

        private static readonly Vector2 Phone = new Vector2(2000, 900); // landscape safe area in px
        private const float Dpi = 320;

        [Test]
        public void Left_hand_mirrors_controls_but_not_exceptions()
        {
            var p = Profile();
            var left = p.LayoutFor(Studio.Handedness.HandednessMode.Left);
            Assert.AreEqual(0.2f, left.Find("stick").anchor.x, 1e-5);
            Assert.AreEqual(0.85f, left.Find("jump").anchor.x, 1e-5);
            Assert.AreEqual(0.95f, left.Find("pause").anchor.x, 1e-5, "pause stays in its corner");
            Assert.AreEqual(0.8f, p.rightHand.Find("stick").anchor.x, 1e-5, "profile untouched");
            Object.DestroyImmediate(p);
        }

        [Test]
        public void Validator_reports_small_overlapping_offscreen_missing_and_duplicate_controls()
        {
            var layout = new Studio.Handedness.ControlLayout();
            layout.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "a", anchor = new Vector2(0.5f, 0.5f), sizeDp = 30 });
            layout.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "b", anchor = new Vector2(0.51f, 0.5f), sizeDp = 72 });
            layout.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "c", anchor = new Vector2(0.0f, 0.5f), sizeDp = 72 });
            layout.controls.Add(new Studio.Handedness.ControlPlacement { controlName = "c", anchor = new Vector2(0.3f, 0.5f), sizeDp = 72 });
            var issues = Studio.Handedness.LayoutValidator.Validate(layout, Phone, Dpi, 48, 8, new[] { "a", "z" });
            var text = string.Join("\n", issues);
            StringAssert.Contains("TooSmall: a", text);
            StringAssert.Contains("Overlap: a / b", text);
            StringAssert.Contains("OffScreen: c", text);
            StringAssert.Contains("Duplicate: c", text);
            StringAssert.Contains("Missing: z", text);
        }

        [Test]
        public void Service_saves_only_valid_custom_layouts_and_persists_mode_studio_wide()
        {
            var store = new InMemorySettingsStore();
            var profile = Profile();
            var input = TestProfiles.Standard();
            var svc = new Studio.Handedness.HandednessService(profile, store);
            Assert.AreEqual(Studio.Handedness.HandednessMode.Right, svc.Mode);

            var bad = svc.CurrentLayout;
            bad.Find("jump").anchor = bad.Find("stick").anchor; // overlap
            var r = svc.SaveCustomLayout(bad, Phone, Dpi);
            Assert.AreEqual("layout.invalid", r.Error.Code);
            Assert.IsFalse(svc.HasCustomLayout);

            var good = svc.CurrentLayout;
            good.Find("jump").anchor = new Vector2(0.15f, 0.5f);
            Assert.IsTrue(svc.SaveCustomLayout(good, Phone, Dpi).IsSuccess);
            Assert.AreEqual(Studio.Handedness.HandednessMode.Custom, svc.Mode);

            var reloaded = new Studio.Handedness.HandednessService(profile, store);
            Assert.AreEqual(Studio.Handedness.HandednessMode.Custom, reloaded.Mode);
            Assert.AreEqual(0.5f, reloaded.CurrentLayout.Find("jump").anchor.y, 1e-5);

            reloaded.SetMode(Studio.Handedness.HandednessMode.Left);
            Assert.IsTrue(store.TryRead(Studio.Handedness.HandednessService.ModeKey, out _), "mode is stored under the studio-wide key");
            reloaded.ResetToDefaults();
            Assert.AreEqual(Studio.Handedness.HandednessMode.Right, reloaded.Mode);
            Assert.IsFalse(reloaded.HasCustomLayout);

            CollectionAssert.AreEquivalent(new[] { "stick", "jump", "crouch", "charge", "fire", "left", "right", "back" },
                Studio.Handedness.HandednessService.RequiredControls(input));
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(input);
        }

        [Test]
        public void Custom_mode_without_a_saved_layout_falls_back_to_default()
        {
            var p = Profile();
            var svc = new Studio.Handedness.HandednessService(p);
            svc.SetMode(Studio.Handedness.HandednessMode.Custom);
            Assert.AreEqual(Studio.Handedness.HandednessMode.Right, svc.Mode);
            Object.DestroyImmediate(p);
        }
    }
}
