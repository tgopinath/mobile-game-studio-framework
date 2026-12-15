using NUnit.Framework;
using Studio.Input;
using UnityEngine;

namespace Studio.Tests
{
    public class InputSupportTests
    {
        [Test]
        public void Standard_test_profile_is_valid()
        {
            var p = TestProfiles.Standard();
            var issues = InputProfileValidator.Validate(p);
            Assert.IsFalse(InputProfileValidator.HasErrors(issues), string.Join("\n", issues));
            Object.DestroyImmediate(p);
        }

        [Test]
        public void Validator_requires_touch_bindings_unique_ids_and_correct_composites()
        {
            var p = TestProfiles.Standard();
            p.actions.Add(TestProfiles.Button("pause", "<Keyboard>/p"));
            p.actions.Add(TestProfiles.Button("jump", "<OnScreen>/jump2"));
            p.actions.Add(TestProfiles.Axis2D("aim", "<OnScreen>/aim", "composite:<Keyboard>/a,<Keyboard>/d"));
            p.conflictGroups[0].actionIds.Add("ghost");
            var text = string.Join("\n", InputProfileValidator.Validate(p));
            StringAssert.Contains("[pause] No touch binding", text);
            StringAssert.Contains("[jump] Duplicate action id", text);
            StringAssert.Contains("[aim] 2D axis composites need 4 parts", text);
            StringAssert.Contains("unknown action 'ghost'", text);
            Object.DestroyImmediate(p);
        }

        [TestCase("<Keyboard>/space", InputSourceKind.Keyboard)]
        [TestCase("<Gamepad>/buttonSouth", InputSourceKind.Gamepad)]
        [TestCase("<XInputController>/leftStick", InputSourceKind.Gamepad)]
        [TestCase("<Touchscreen>/primaryTouch/tap", InputSourceKind.Touch)]
        [TestCase("<OnScreen>/jump", InputSourceKind.OnScreen)]
        [TestCase("<Gesture>/swipe-left", InputSourceKind.Gesture)]
        [TestCase("composite:<Keyboard>/a,<Keyboard>/d", InputSourceKind.Keyboard)]
        [TestCase("garbage", InputSourceKind.None)]
        public void Binding_kinds(string path, InputSourceKind expected) => Assert.AreEqual(expected, BindingPath.KindOf(path));

        [TestCase("<Keyboard>/space", true)]
        [TestCase("<Keyboard>/", false)]
        [TestCase("Keyboard/space", false)]
        [TestCase("composite:<Keyboard>/a,<Keyboard>/d", true)]
        [TestCase("composite:<Keyboard>/a,<Keyboard>/d,<Keyboard>/w", false)]
        public void Binding_well_formedness(string path, bool expected) => Assert.AreEqual(expected, BindingPath.IsWellFormed(path));

        [Test]
        public void Axis_shaping_has_no_jump_at_the_dead_zone_edge_and_clamps()
        {
            Assert.AreEqual(Vector2.zero, AxisProcessing.Shape(new Vector2(0.19f, 0), 0.2f, 1f));
            Assert.AreEqual(0f, AxisProcessing.Shape(new Vector2(0.2001f, 0), 0.2f, 1f).x, 1e-3);
            Assert.AreEqual(1f, AxisProcessing.Shape(new Vector2(1f, 0), 0.2f, 1f).magnitude, 1e-4);
            Assert.AreEqual(1f, AxisProcessing.Shape(new Vector2(0.9f, 0.9f), 0f, 3f).magnitude, 1e-4);
            Assert.AreEqual(-0.5f, AxisProcessing.Shape(-0.6f, 0.2f, 1f), 1e-4);
        }

        [Test]
        public void Swipe_classifier_uses_physical_distance()
        {
            // 160 dpi: 1 px = 1 dp.
            Assert.AreEqual(GestureKind.Swipe, SwipeClassifier.Classify(Vector2.zero, new Vector2(100, 10), 0.2f, 160, out var d));
            Assert.AreEqual(SwipeDirection.Right, d);
            Assert.AreEqual(GestureKind.Swipe, SwipeClassifier.Classify(Vector2.zero, new Vector2(-5, -80), 0.2f, 160, out d));
            Assert.AreEqual(SwipeDirection.Down, d);
            Assert.AreEqual(GestureKind.Tap, SwipeClassifier.Classify(Vector2.zero, new Vector2(5, 5), 0.1f, 160, out _));
            // Same 100 px on a 480 dpi phone is only ~33 dp: not a swipe.
            Assert.AreEqual(GestureKind.None, SwipeClassifier.Classify(Vector2.zero, new Vector2(100, 0), 0.2f, 480, out _));
            Assert.AreEqual(GestureKind.None, SwipeClassifier.Classify(Vector2.zero, new Vector2(100, 0), 1.5f, 160, out _), "too slow");
        }

        [Test]
        public void Settings_json_round_trip_and_future_versions_are_rejected()
        {
            var s = new InputSettings { sensitivity = 2f };
            s.toggleActions.Add("crouch");
            var back = InputSettings.FromJson(s.ToJson());
            Assert.AreEqual(2f, back.sensitivity);
            CollectionAssert.AreEqual(new[] { "crouch" }, back.toggleActions);
            Assert.IsNull(InputSettings.FromJson("{\"version\":99}"));
            Assert.IsNull(InputSettings.FromJson("nope"));
        }
    }
}
