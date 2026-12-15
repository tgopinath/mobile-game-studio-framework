using System.Collections.Generic;
using NUnit.Framework;
using Studio.Accessibility;
using Studio.Core;
using Studio.Input;
using Studio.VoiceControl;
using UnityEngine;

namespace Studio.Tests
{
    public class VoiceParserTests
    {
        private LanguagePack _en;
        private VoiceCommandParser _p;

        [SetUp] public void SetUp() { _en = LanguagePack.English(); _p = new VoiceCommandParser(_en); }
        [TearDown] public void TearDown() => Object.DestroyImmediate(_en);

        [TestCase("Please move to the LEFT!", "move left")]
        [TestCase("um, can you jump now", "jump")]
        [TestCase("Leap", "jump")]
        [TestCase("shift left", "move left")]
        [TestCase("Okay go back", "go back")]
        [TestCase("  ", "")]
        public void Normalizes(string heard, string expected) => Assert.AreEqual(expected, _p.Normalize(heard).Text);

        [TestCase("move slightly left", VoiceModifier.Slightly)]
        [TestCase("move a little to the left", VoiceModifier.Slightly)]
        [TestCase("run fast", VoiceModifier.Fast)]
        [TestCase("walk slowly", VoiceModifier.Slow)]
        [TestCase("jump", VoiceModifier.None)]
        public void Extracts_modifiers(string heard, VoiceModifier expected)
        {
            var n = _p.Normalize(heard);
            Assert.AreEqual(expected, n.Modifier);
            StringAssert.DoesNotContain("slightly", n.Text);
        }

        [Test]
        public void Splits_chained_commands()
        {
            CollectionAssert.AreEqual(new[] { "jump", "move left" }, _p.SplitSequence("Jump, then move left"));
            CollectionAssert.AreEqual(new[] { "open settings", "go back" }, _p.SplitSequence("open settings and then go back"));
            CollectionAssert.AreEqual(new[] { "move left" }, _p.SplitSequence("move left"));
        }

        [Test]
        public void Similarity()
        {
            Assert.AreEqual(1f, VoiceCommandParser.Similarity("jump", "jump"));
            Assert.AreEqual(0.75f, VoiceCommandParser.Similarity("jumb", "jump"), 1e-5);
            Assert.Less(VoiceCommandParser.Similarity("stop", "shop"), VoiceCommandEngine.MinimumMatch + 0.01f);
        }
    }

    public class VoiceEngineTests
    {
        private LanguagePack _en;
        private VoiceCommandParser _parser;
        private VoiceCommandRegistry _registry;
        private HashSet<string> _contexts;
        private VoiceCommandEngine _engine;

        [SetUp]
        public void SetUp()
        {
            _en = LanguagePack.English();
            _parser = new VoiceCommandParser(_en);
            _registry = new VoiceCommandRegistry();
            _registry.Register(VoiceCommandLibrary.SystemSet, VoiceCommandLibrary.System());
            _registry.Register(VoiceCommandLibrary.NavigationSet, VoiceCommandLibrary.Navigation());
            _registry.Register("moves", VoiceCommandLibrary.Movement("move", Vector2.up));
            var game = new List<VoiceCommandDefinition>
            {
                VoiceCommandLibrary.Action("jump", "jump", "gameplay", "jump"),
                VoiceCommandLibrary.Action("attack", "fire", "gameplay", "attack"),
                VoiceCommandLibrary.Action("attach", "fire", "gameplay", "attach"),
                VoiceCommandLibrary.Action("shop.cmd", "jump", "gameplay", "shop"),
            };
            var buy = VoiceCommandDefinition.Create("buy.gems", VoiceCommandKind.Ui, "buy gems");
            buy.uiCommand = "purchase.gems"; buy.safety = VoiceSafety.NeverByVoiceAlone;
            game.Add(buy);
            var dash = VoiceCommandLibrary.Action("dash", "fire", "gameplay", "dash");
            dash.cooldownSeconds = 3;
            game.Add(dash);
            _registry.Register("game", game);
            _contexts = new HashSet<string> { "gameplay", "ui" };
            _engine = new VoiceCommandEngine(_registry, () => _parser, () => 0.55f, () => _contexts);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_en);

        private VoiceDecision One(string text, double now = 0, float conf = 0.9f) => _engine.Process(new[] { new SpeechHypothesis(text, conf) }, now)[0];

        [Test]
        public void Exact_and_natural_variants_execute()
        {
            Assert.AreEqual(VoiceOutcome.Execute, One("jump").Outcome);
            var d = One("please move to the left", 1);
            Assert.AreEqual(VoiceOutcome.Execute, d.Outcome);
            Assert.AreEqual("move.left", d.Command.id);
            Assert.AreEqual("ui.back", One("go back", 2).Command.id);
        }

        [Test]
        public void Small_misrecognitions_still_match_but_weak_ones_are_rejected()
        {
            var d = One("jumpp", 0, 0.9f);
            Assert.AreEqual(VoiceOutcome.Execute, d.Outcome);
            Assert.AreEqual("jump", d.Command.id);
            Assert.AreEqual(VoiceOutcome.NoMatch, One("banana").Outcome);
            Assert.AreEqual(VoiceOutcome.LowConfidence, One("jump", 5, 0.4f).Outcome, "recogniser unsure");
        }

        [Test]
        public void Similar_sounding_commands_are_asked_not_guessed()
        {
            var d = One("attac");
            Assert.AreEqual(VoiceOutcome.Ambiguous, d.Outcome);
            Assert.AreEqual(2, d.Alternatives.Count);
            Assert.AreEqual("shop.cmd", One("shop", 1).Command.id, "exact beats near neighbour 'stop'");
            Assert.AreEqual("voice.stop", One("stop", 2).Command.id);
        }

        [Test]
        public void Commands_outside_the_active_context_are_reported()
        {
            _contexts.Remove("gameplay");
            var d = One("jump");
            Assert.AreEqual(VoiceOutcome.NotAvailableHere, d.Outcome);
            Assert.AreEqual(VoiceOutcome.Execute, One("stop", 1).Outcome, "system commands work everywhere");
        }

        [Test]
        public void Duplicates_and_cooldowns_are_suppressed()
        {
            Assert.AreEqual(VoiceOutcome.Execute, One("jump", 10.0).Outcome);
            Assert.AreEqual(VoiceOutcome.Duplicate, One("jump", 10.3).Outcome);
            Assert.AreEqual(VoiceOutcome.Execute, One("jump", 11.0).Outcome);
            Assert.AreEqual(VoiceOutcome.Execute, One("dash", 20).Outcome);
            Assert.AreEqual(VoiceOutcome.CoolingDown, One("dash", 21).Outcome);
            Assert.AreEqual(VoiceOutcome.Execute, One("dash", 23.1).Outcome);
        }

        [Test]
        public void Confirm_required_commands_wait_for_confirmation_and_can_be_cancelled()
        {
            var d = One("restart");
            Assert.AreEqual(VoiceOutcome.NeedsConfirmation, d.Outcome);
            Assert.IsNotNull(_engine.Pending);
            var c = One("yes", 1);
            Assert.AreEqual(VoiceOutcome.Confirmed, c.Outcome);
            Assert.AreEqual("ui.game.restart", c.Command.id);

            One("restart", 2);
            Assert.AreEqual(VoiceOutcome.Cancelled, One("cancel", 3).Outcome);
            Assert.IsNull(_engine.Pending);

            One("restart", 4);
            Assert.AreEqual(VoiceOutcome.NoMatch, One("confirm", 4 + VoiceCommandEngine.ConfirmationTimeoutSeconds + 1).Outcome, "confirmation expired");
        }

        [Test]
        public void Purchases_can_never_be_completed_by_voice()
        {
            var d = One("buy gems");
            Assert.AreEqual(VoiceOutcome.SensitiveBlocked, d.Outcome);
            Assert.IsNull(_engine.Pending);
            Assert.AreNotEqual(VoiceOutcome.Confirmed, One("confirm", 1).Outcome);
        }

        [Test]
        public void N_best_hypotheses_are_used_and_chains_stop_at_the_first_failure()
        {
            var d = _engine.Process(new[] { new SpeechHypothesis("dump", 0.6f), new SpeechHypothesis("jump", 0.85f) }, 0)[0];
            Assert.AreEqual("jump", d.Command.id);

            var chain = _engine.Process(new[] { new SpeechHypothesis("attack then move left", 0.9f) }, 10);
            Assert.AreEqual(2, chain.Count);
            Assert.IsTrue(chain[0].Executes && chain[1].Executes);

            chain = _engine.Process(new[] { new SpeechHypothesis("jump then banana then move right", 0.9f) }, 20);
            Assert.AreEqual(2, chain.Count, "stops after 'banana'");
            Assert.AreEqual(VoiceOutcome.NoMatch, chain[1].Outcome);
        }
    }

    public class VoiceServiceTests
    {
        private InputProfile _profile;
        private InputRouter _router;
        private TextSpeechProvider _mic;
        private VoiceCommandRegistry _registry;
        private InMemorySettingsStore _store;
        private FakeSystemAccessibility _os;
        private VoiceService _voice;
        private double _t;

        [SetUp]
        public void SetUp()
        {
            _profile = TestProfiles.Standard();
            _router = new InputRouter(_profile);
            _mic = new TextSpeechProvider();
            _registry = new VoiceCommandRegistry();
            _registry.Register(VoiceCommandLibrary.SystemSet, VoiceCommandLibrary.System());
            _registry.Register(VoiceCommandLibrary.NavigationSet, VoiceCommandLibrary.Navigation());
            _registry.Register("moves", VoiceCommandLibrary.Movement("move", Vector2.up));
            var crouch = VoiceCommandLibrary.Action("crouch", "crouch", "gameplay", "crouch", "duck");
            crouch.kind = VoiceCommandKind.Hold; crouch.holdSeconds = 1f;
            _registry.Register("game", new[] { VoiceCommandLibrary.Action("jump", "jump", "gameplay", "jump"), crouch });
            _store = new InMemorySettingsStore();
            _os = new FakeSystemAccessibility { ScreenReaderOn = true };
            _voice = new VoiceService(_mic, _router, _registry, () => new[] { "gameplay", "ui" }, _store, new AccessibilityService(_os));
            _t = 0;
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_profile);

        private void Advance(double seconds) { _t += seconds; _voice.Tick(_t); _router.Tick(_t); }

        private void Ready()
        {
            _voice.SetEnabled(true);
            Assert.IsTrue(_voice.BeginPushToTalk().IsSuccess);
        }

        [Test]
        public void Voice_is_off_by_default_and_never_required()
        {
            Assert.AreEqual(VoiceState.Off, _voice.State);
            Assert.AreEqual("voice.off", _voice.BeginPushToTalk().Error.Code);
            _router.SubmitButton("<OnScreen>/jump", true);
            Assert.IsTrue(_router.IsActive("jump"), "touch works regardless");
        }

        [Test]
        public void Permission_is_never_assumed()
        {
            _mic.Permission = VoicePermission.NotDetermined;
            _voice.SetEnabled(true);
            Assert.AreEqual(VoiceState.NeedsPermission, _voice.State);
            Assert.AreEqual("voice.permission_needed", _voice.BeginPushToTalk().Error.Code);
            Assert.IsFalse(_mic.IsListening);

            _mic.AnswerToRequest = VoicePermission.Denied;
            Assert.AreEqual(VoicePermission.Denied, _voice.RequestPermissionAsync().GetAwaiter().GetResult());
            Assert.AreEqual(VoiceState.NeedsPermission, _voice.State);

            _mic.AnswerToRequest = VoicePermission.Granted;
            _voice.RequestPermissionAsync().GetAwaiter().GetResult();
            Assert.AreEqual(VoiceState.Idle, _voice.State);
        }

        [Test]
        public void Unavailable_recogniser_falls_back_cleanly()
        {
            _mic.IsAvailable = false;
            _voice.SetEnabled(true);
            Assert.AreEqual(VoiceState.Unavailable, _voice.State);
            Assert.AreEqual("voice.unavailable", _voice.BeginPushToTalk().Error.Code);
        }

        [Test]
        public void Push_to_talk_press_command_taps_the_action()
        {
            Ready();
            Assert.AreEqual(VoiceState.Listening, _voice.State);
            Assert.Greater(_mic.LastRequest.PhraseHints.Count, 10, "phrase hints sent to the recogniser");
            _mic.Say("jump");
            Assert.IsTrue(_router.IsActive("jump"));
            Assert.AreEqual(InputSourceKind.Voice, _router.ActiveSource);
            Advance(0.2);
            Assert.IsFalse(_router.IsActive("jump"), "released after the tap");
            _voice.EndPushToTalk();
            Assert.AreEqual(VoiceState.Idle, _voice.State);
        }

        [Test]
        public void Move_continues_until_stop_and_slight_moves_are_short_and_small()
        {
            Ready();
            _mic.Say("move left");
            Assert.AreEqual(-1f, _router.GetVector("move").x, 1e-4);
            Advance(5);
            Assert.AreEqual(-1f, _router.GetVector("move").x, 1e-4, "keeps moving");
            _mic.Say("move right");
            Assert.AreEqual(1f, _router.GetVector("move").x, 1e-4, "new direction replaces the old one");
            _mic.Say("stop");
            Assert.AreEqual(Vector2.zero, _router.GetVector("move"));

            Advance(1);
            _mic.Say("move slightly left");
            float x = _router.GetVector("move").x;
            Assert.Less(x, 0f);
            Assert.Greater(x, -0.5f, "slight = small magnitude (after the router's dead zone)");
            Advance(0.5);
            Assert.AreEqual(Vector2.zero, _router.GetVector("move"), "slight move ends by itself");
        }

        [Test]
        public void Hold_commands_release_after_their_duration_and_touch_still_combines()
        {
            Ready();
            _mic.Say("duck");
            Assert.IsTrue(_router.IsActive("crouch"));
            _router.SubmitButton("<OnScreen>/crouch", true);
            Advance(1.1);
            Assert.IsTrue(_router.IsActive("crouch"), "finger still holds it");
            _router.SubmitButton("<OnScreen>/crouch", false);
            Assert.IsFalse(_router.IsActive("crouch"));
        }

        [Test]
        public void Continuous_listening_requires_consent_and_times_out_to_save_battery()
        {
            _voice.SetEnabled(true);
            Assert.AreEqual("voice.consent_required", _voice.SetContinuous(true, false).Error.Code);
            Assert.IsFalse(_mic.IsListening);
            Assert.IsTrue(_voice.SetContinuous(true, true).IsSuccess);
            Assert.IsTrue(_mic.IsListening);
            Assert.IsTrue(_voice.Settings.continuousConsent);
            Assert.IsNotEmpty(_voice.Settings.continuousConsentUtc);

            _voice.Pause();
            Assert.AreEqual(VoiceState.Paused, _voice.State);
            Assert.IsFalse(_mic.IsListening, "no listening in the background");
            _voice.Resume();
            Assert.IsTrue(_mic.IsListening);

            Advance(_voice.Settings.continuousTimeoutSeconds + 1);
            Assert.IsFalse(_mic.IsListening);
        }

        [Test]
        public void Feedback_history_and_spoken_confirmation()
        {
            Ready();
            var feedback = new List<VoiceFeedback>();
            _voice.Feedback += f => feedback.Add(f);
            _mic.Say("banana");
            _mic.Say("restart");
            Assert.AreEqual(VoiceOutcome.NoMatch, feedback[0].Outcome);
            Assert.AreEqual(VoiceOutcome.NeedsConfirmation, feedback[1].Outcome);
            StringAssert.Contains("confirm", _os.Announcements[_os.Announcements.Count - 1], "confirmation questions are always spoken");
            Assert.AreEqual(2, _voice.History.Count);
            Assert.GreaterOrEqual(feedback[0].LatencyMs, 0);

            _voice.SetSpokenConfirmation(true);
            _mic.Say("jump");
            Assert.AreEqual("jump", _os.Announcements[_os.Announcements.Count - 1]);
            _voice.History.Clear();
            Assert.AreEqual(0, _voice.History.Count);
        }

        [Test]
        public void Ui_help_and_voice_off_commands()
        {
            Ready();
            string ui = null;
            IReadOnlyList<VoiceCommandDefinition> help = null;
            _voice.UiCommandRequested += c => ui = c;
            _voice.HelpRequested += h => help = h;
            _mic.Say("open settings");
            Assert.AreEqual("open.settings", ui);
            _mic.Say("what can I say");
            Assert.IsNotNull(help);
            Assert.Greater(help.Count, 20);
            _mic.Say("turn voice control off");
            Assert.AreEqual(VoiceState.Off, _voice.State);
            Assert.IsFalse(_voice.Settings.enabled);
        }

        [Test]
        public void Settings_persist_and_continuous_without_consent_is_never_restored()
        {
            _voice.SetEnabled(true);
            _voice.SetMinConfidence(0.8f);
            _voice.SaveSettings();
            var again = new VoiceService(new TextSpeechProvider(), _router, _registry, null, _store);
            Assert.IsTrue(again.Settings.enabled);
            Assert.AreEqual(0.8f, again.Settings.minConfidence, 1e-5);

            _store.Write(VoiceService.SettingsKey, "{\"version\":1,\"enabled\":true,\"mode\":1,\"continuousConsent\":false}");
            var tampered = new VoiceService(new TextSpeechProvider(), _router, _registry, null, _store);
            Assert.AreEqual(ListeningMode.PushToTalk, tampered.Settings.mode);
        }
    }
}
