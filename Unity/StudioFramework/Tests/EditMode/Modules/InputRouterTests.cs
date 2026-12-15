using System.Collections.Generic;
using NUnit.Framework;
using Studio.Core;
using Studio.Input;
using UnityEngine;

namespace Studio.Tests
{
    public class InputRouterTests
    {
        private InputProfile _profile;
        private InputRouter _router;
        private List<InputActionEvent> _events;

        [SetUp]
        public void SetUp()
        {
            _profile = TestProfiles.Standard();
            _router = new InputRouter(_profile);
            _events = new List<InputActionEvent>();
            _router.ActionEvent += e => _events.Add(e);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_profile);

        private List<string> Log(string id)
        {
            var l = new List<string>();
            foreach (var e in _events) if (e.ActionId == id) l.Add(e.Phase.ToString());
            return l;
        }

        [Test]
        public void Button_press_and_release_emit_started_and_canceled()
        {
            _router.SubmitButton("<Keyboard>/space", true);
            Assert.IsTrue(_router.IsActive("jump"));
            _router.SubmitButton("<Keyboard>/space", false);
            Assert.IsFalse(_router.IsActive("jump"));
            CollectionAssert.AreEqual(new[] { "Started", "Canceled" }, Log("jump"));
        }

        [Test]
        public void Two_holders_keep_the_action_held_until_both_release()
        {
            _router.SubmitButton("<OnScreen>/jump", true, 1);
            _router.SubmitButton("<Keyboard>/space", true);
            _router.SubmitButton("<OnScreen>/jump", false, 1);
            Assert.IsTrue(_router.IsActive("jump"));
            _router.SubmitButton("<Keyboard>/space", false);
            Assert.IsFalse(_router.IsActive("jump"));
            CollectionAssert.AreEqual(new[] { "Started", "Canceled" }, Log("jump"));
        }

        [Test]
        public void Hold_duration_delays_start_and_scales_with_player_setting()
        {
            _router.Tick(10.0);
            _router.SubmitButton("<OnScreen>/charge", true);
            Assert.IsFalse(_router.IsActive("charge"));
            _router.Tick(10.3);
            Assert.IsFalse(_router.IsActive("charge"));
            _router.Tick(10.5);
            Assert.IsTrue(_router.IsActive("charge"));
            _router.SubmitButton("<OnScreen>/charge", false);

            _router.Settings.holdDurationScale = 0.2f; // 0.1 s
            _router.SubmitButton("<OnScreen>/charge", true);
            _router.Tick(10.61);
            Assert.IsTrue(_router.IsActive("charge"));
        }

        [Test]
        public void Toggle_mode_turns_a_hold_into_tap_on_tap_off()
        {
            Assert.IsTrue(_router.SetToggleEnabled("crouch", true));
            _router.SubmitButton("<OnScreen>/crouch", true);
            _router.SubmitButton("<OnScreen>/crouch", false);
            Assert.IsTrue(_router.IsActive("crouch"), "stays on after release");
            _router.SubmitButton("<OnScreen>/crouch", true);
            _router.SubmitButton("<OnScreen>/crouch", false);
            Assert.IsFalse(_router.IsActive("crouch"));
            Assert.IsFalse(_router.SetToggleEnabled("jump", true), "designer did not allow toggle for jump");
        }

        [Test]
        public void Auto_repeat_fires_performed_after_delay_then_at_interval()
        {
            Assert.IsTrue(_router.SetAutoRepeatEnabled("fire", true));
            _router.Tick(0);
            _router.SubmitButton("<OnScreen>/fire", true);
            _router.Tick(0.39);
            _router.Tick(0.41);
            _router.Tick(0.52);
            _router.Tick(0.60);
            CollectionAssert.AreEqual(new[] { "Started", "Performed", "Performed" }, Log("fire"));
        }

        [Test]
        public void Stick_dead_zone_and_sensitivity_apply_and_older_source_resumes()
        {
            _router.SubmitVector("<OnScreen>/stick", new Vector2(0.1f, 0f), 1);
            Assert.IsFalse(_router.IsActive("move"), "inside dead zone");
            _router.SubmitVector("<OnScreen>/stick", new Vector2(0.6f, 0f), 1);
            Assert.AreEqual(0.5f, _router.GetVector("move").x, 1e-4, "rescaled: (0.6-0.2)/0.8");

            _router.SubmitVector("composite:<Keyboard>/w,<Keyboard>/s,<Keyboard>/a,<Keyboard>/d", new Vector2(0f, 1f));
            Assert.AreEqual(1f, _router.GetVector("move").y, 1e-4, "newest source wins");
            _router.SubmitVector("composite:<Keyboard>/w,<Keyboard>/s,<Keyboard>/a,<Keyboard>/d", Vector2.zero);
            Assert.AreEqual(0.5f, _router.GetVector("move").x, 1e-4, "stick still held, so it takes over again");
        }

        [Test]
        public void Last_wins_conflict_group_suppresses_and_restores()
        {
            _router.SubmitButton("<Keyboard>/leftArrow", true);
            _router.SubmitButton("<Keyboard>/rightArrow", true);
            Assert.IsFalse(_router.IsActive("left"));
            Assert.IsTrue(_router.IsActive("right"));
            _router.SubmitButton("<Keyboard>/rightArrow", false);
            Assert.IsTrue(_router.IsActive("left"), "left is still held and resumes");
            CollectionAssert.AreEqual(new[] { "Started", "Canceled", "Started" }, Log("left"));
        }

        [Test]
        public void Neutral_conflict_group_cancels_both()
        {
            _profile.conflictGroups[0].policy = ConflictPolicy.Neutral;
            var router = new InputRouter(_profile);
            router.SubmitButton("<Keyboard>/leftArrow", true);
            router.SubmitButton("<Keyboard>/rightArrow", true);
            Assert.IsFalse(router.IsActive("left"));
            Assert.IsFalse(router.IsActive("right"));
        }

        [Test]
        public void Deactivating_a_context_releases_and_ignores_its_actions()
        {
            _router.SubmitButton("<Keyboard>/space", true);
            _router.SetContextActive("gameplay", false);
            Assert.IsFalse(_router.IsActive("jump"));
            _router.SubmitButton("<Keyboard>/space", true);
            Assert.IsFalse(_router.IsActive("jump"));
            _router.SubmitButton("<Keyboard>/escape", true);
            Assert.IsTrue(_router.IsActive("ui.back"), "ui context unaffected");
        }

        [Test]
        public void Voice_and_other_action_sources_share_the_same_action()
        {
            InputSourceKind seen = InputSourceKind.None;
            _router.ActiveSourceChanged += k => seen = k;
            _router.SubmitActionButton("jump", true, InputSourceKind.Voice, "voice");
            Assert.IsTrue(_router.IsActive("jump"));
            Assert.AreEqual(InputSourceKind.Voice, seen);
            _router.SubmitActionButton("jump", false, InputSourceKind.Voice, "voice");
            Assert.IsFalse(_router.IsActive("jump"));
        }

        [Test]
        public void Rebind_rejects_conflicts_by_default_and_can_swap()
        {
            var r = _router.Rebind("jump", 1, "<Keyboard>/f", RebindConflictMode.Reject);
            Assert.IsFalse(r.Success);
            Assert.AreEqual("rebind.conflict", r.ErrorCode);
            CollectionAssert.AreEqual(new[] { "fire" }, r.ConflictingActions);

            r = _router.Rebind("jump", 1, "<Keyboard>/f", RebindConflictMode.Swap);
            Assert.IsTrue(r.Success, r.ToString());
            CollectionAssert.Contains(_router.GetBindings("jump"), "<Keyboard>/f");
            CollectionAssert.Contains(_router.GetBindings("fire"), "<Keyboard>/space");

            _router.SubmitButton("<Keyboard>/f", true);
            Assert.IsTrue(_router.IsActive("jump"));
            Assert.IsFalse(_router.IsActive("fire"));
        }

        [Test]
        public void Rebinding_can_never_remove_the_last_touch_control()
        {
            var r = _router.Rebind("crouch", 0, "<Keyboard>/v", RebindConflictMode.Reject);
            Assert.AreEqual("rebind.no_touch", r.ErrorCode);
            r = _router.RemoveBinding("crouch", 0);
            Assert.AreEqual("rebind.no_touch", r.ErrorCode);
            Assert.IsTrue(_router.RemoveBinding("crouch", 1).Success, "removing the keyboard binding is fine");
        }

        [Test]
        public void Rebind_rejects_wrong_shapes_and_unknown_actions()
        {
            Assert.AreEqual("rebind.shape", _router.Rebind("jump", 0, "composite:<Keyboard>/a,<Keyboard>/d", RebindConflictMode.Reject).ErrorCode);
            Assert.AreEqual("rebind.malformed", _router.Rebind("jump", 0, "space", RebindConflictMode.Reject).ErrorCode);
            Assert.AreEqual("rebind.unknown_action", _router.Rebind("nope", 0, "<Keyboard>/q", RebindConflictMode.Reject).ErrorCode);
        }

        [Test]
        public void Settings_persist_and_reload_and_bad_json_falls_back_to_defaults()
        {
            var store = new InMemorySettingsStore();
            var a = new InputRouter(_profile, store);
            a.Rebind("jump", 1, "<Keyboard>/j", RebindConflictMode.Reject);
            a.SetToggleEnabled("crouch", true);
            a.Settings.sensitivity = 1.5f;
            a.SaveSettings();

            var b = new InputRouter(_profile, store);
            CollectionAssert.Contains(b.GetBindings("jump"), "<Keyboard>/j");
            Assert.IsTrue(b.IsToggleEnabled("crouch"));
            Assert.AreEqual(1.5f, b.Sensitivity);

            b.ResetBindings();
            CollectionAssert.AreEqual(_profile.Find("jump").defaultBindings, b.GetBindings("jump"));

            store.Write("input.test", "{not json");
            var c = new InputRouter(_profile, store);
            Assert.AreEqual(_profile.defaultSensitivity, c.Sensitivity);
        }

        [Test]
        public void Subscriber_exceptions_do_not_break_other_subscribers()
        {
            int calls = 0;
            using (_router.Subscribe("jump", _ => throw new System.Exception("boom")))
            using (_router.Subscribe("jump", _ => calls++))
            {
                LogAssertSink.Silence(() => _router.SubmitButton("<Keyboard>/space", true));
            }
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Unknown_action_queries_throw_clearly()
        {
            Assert.Throws<System.ArgumentException>(() => _router.IsActive("nope"));
        }
    }

    /// <summary>Temporarily raises the log threshold so expected errors don't fail tests via Unity's log assert.</summary>
    internal static class LogAssertSink
    {
        public static void Silence(System.Action action)
        {
            var previous = StudioLog.MinimumLevel;
            StudioLog.MinimumLevel = (LogLevel)99;
            try { action(); } finally { StudioLog.MinimumLevel = previous; }
        }
    }
}
