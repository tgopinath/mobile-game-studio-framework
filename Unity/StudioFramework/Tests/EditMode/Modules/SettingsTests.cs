using System.Collections.Generic;
using NUnit.Framework;
using Studio.Accessibility;
using Studio.Core;
using Studio.Handedness;
using Studio.Input;
using Studio.UI;
using Studio.VoiceControl;
using UnityEngine;

namespace Studio.Tests
{
    public class SettingsTests
    {
        private InputProfile _input;
        private HandednessProfile _hands;
        private AccessibilityService _a;
        private VoiceService _v;
        private HandednessService _h;
        private TextSpeechProvider _mic;
        private VoiceCommandRegistry _registry;
        private float _music;

        [SetUp]
        public void SetUp()
        {
            _music = 0.8f;
            _input = TestProfiles.Standard();
            _hands = ScriptableObject.CreateInstance<HandednessProfile>();
            _hands.rightHand.controls.Add(new ControlPlacement { controlName = "jump", anchor = new Vector2(0.8f, 0.2f) });
            _a = new AccessibilityService(new FakeSystemAccessibility());
            _mic = new TextSpeechProvider();
            _registry = new VoiceCommandRegistry();
            _registry.Register(VoiceCommandLibrary.SystemSet, VoiceCommandLibrary.System());
            _v = new VoiceService(_mic, new InputRouter(_input), _registry, () => new[] { "settings" }, null, _a);
            _h = new HandednessService(_hands);
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_input); Object.DestroyImmediate(_hands); }

        private SettingsPage Page(System.Action<StandardSettingsSources> configure = null)
        {
            var src = new StandardSettingsSources
            {
                Accessibility = _a, Voice = _v, Handedness = _h,
                GetMusicVolume = () => _music, SetMusicVolume = x => _music = x,
                GetEffectsVolume = () => 1f, SetEffectsVolume = _ => { },
            };
            configure?.Invoke(src);
            return StandardSettings.Build(src);
        }

        [Test]
        public void Page_covers_every_setting_the_brief_requires()
        {
            var ids = new List<string>();
            foreach (var i in Page().Items) ids.Add(i.Id);
            foreach (var required in new[]
            {
                "voice.enabled", "voice.mode", "voice.permission.status", "voice.language", "voice.sensitivity", "voice.feedback",
                "voice.spoken", "voice.help", "hands.mode", "hands.custom", "text.size", "contrast", "colorvision", "motion",
                "captions", "subtitles", "volume.music", "volume.effects", "haptics", "screenreader", "reset",
            })
                CollectionAssert.Contains(ids, required);
        }

        [Test]
        public void Items_change_the_underlying_services()
        {
            var page = Page();
            int changes = 0;
            page.Changed += () => changes++;
            page.Find("contrast").SetBool(true);
            Assert.IsTrue(_a.Preferences.highContrast);
            page.Find("hands.mode").SetChoice(1);
            Assert.AreEqual(HandednessMode.Left, _h.Mode);
            page.Find("volume.music").Nudge(-1);
            Assert.AreEqual(0.7f, _music, 1e-4);
            page.Find("text.size").Nudge(+1);
            Assert.IsFalse(_a.Preferences.followSystemTextSize);
            Assert.AreEqual("115%", page.Find("text.size").ValueText());
            Assert.AreEqual("On", page.Find("contrast").ValueText());
            Assert.AreEqual(4, changes);
        }

        [Test]
        public void Continuous_listening_asks_for_consent_and_respects_a_no()
        {
            bool asked = false;
            var page = Page(s => s.AskContinuousConsent = answer => { asked = true; answer(false); });
            _v.SetEnabled(true);
            page.Find("voice.mode").SetChoice(1);
            Assert.IsTrue(asked);
            Assert.AreEqual(ListeningMode.PushToTalk, _v.Settings.mode);
        }

        [Test]
        public void Reset_asks_for_confirmation_first()
        {
            string question = null;
            System.Action pending = null;
            var page = Page(s => s.Confirm = (q, yes) => { question = q; pending = yes; });
            page.Find("motion").SetBool(true);
            page.Find("reset").Invoke();
            Assert.IsNotNull(question);
            Assert.IsTrue(_a.ReducedMotion, "nothing reset until confirmed");
            pending();
            Assert.IsFalse(_a.ReducedMotion);
        }

        [Test]
        public void Settings_screen_is_fully_operable_by_voice()
        {
            var page = Page();
            _registry.Register("settings", SettingsVoiceCommands.Build(page));
            _v.UiCommandRequested += c => SettingsVoiceCommands.Apply(c, page);
            _v.SetEnabled(true);
            _v.BeginPushToTalk();

            _mic.Say("turn on high contrast");
            Assert.IsTrue(_a.Preferences.highContrast);
            _mic.Say("set hand preference to left hand");
            Assert.AreEqual(HandednessMode.Left, _h.Mode);
            _mic.Say("increase music volume");
            Assert.AreEqual(0.9f, _music, 1e-4);
            _mic.Say("reduce motion on");
            Assert.IsTrue(_a.ReducedMotion);
            Assert.IsFalse(SettingsVoiceCommands.Apply("open.settings", page), "non-settings commands pass through");
        }
    }
}
