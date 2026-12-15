using System.Collections.Generic;
using NUnit.Framework;
using Studio.Accessibility;
using Studio.Audio;
using Studio.Core;
using UnityEngine;

namespace Studio.Tests
{
    public class AudioTests
    {
        [Test]
        public void Linear_to_decibels()
        {
            Assert.AreEqual(0f, VolumeMath.LinearToDecibels(1f), 1e-4);
            Assert.AreEqual(-6.0206f, VolumeMath.LinearToDecibels(0.5f), 1e-3);
            Assert.AreEqual(VolumeMath.SilentDb, VolumeMath.LinearToDecibels(0f));
        }

        [Test]
        public void Levels_combine_master_and_mute_and_round_trip()
        {
            var l = new AudioLevels { master = 0.5f, effects = 0.5f };
            Assert.AreEqual(0.25f, l.Effective(AudioChannel.Effects), 1e-5);
            l.muted = true;
            Assert.AreEqual(0f, l.Effective(AudioChannel.Effects));
            l.Set(AudioChannel.Music, 2f);
            Assert.AreEqual(1f, l.music, "clamped");
            var back = AudioLevels.FromJson(l.ToJson());
            Assert.IsTrue(back.muted);
            Assert.IsNull(AudioLevels.FromJson("{\"version\":5}"));
        }

        [Test]
        public void Critical_cues_need_captions()
        {
            var cue = ScriptableObject.CreateInstance<SoundCue>();
            cue.importance = CueImportance.Critical;
            var problems = cue.Validate();
            Assert.AreEqual(2, problems.Count, string.Join("; ", problems)); // no clip, no caption
            Object.DestroyImmediate(cue);
        }

        [Test]
        public void Captions_are_raised_even_when_muted_and_levels_persist()
        {
            var store = new InMemorySettingsStore();
            var audio = new AudioService(store);
            audio.InitializeAsync(default).GetAwaiter().GetResult();
            var captions = new List<CaptionEvent>();
            audio.Captions.CaptionRaised += c => captions.Add(c);

            var cue = ScriptableObject.CreateInstance<SoundCue>();
            cue.clips.Add(AudioClip.Create("beep", 441, 1, 44100, false));
            cue.caption = "[alarm]";
            cue.importance = CueImportance.Critical;

            audio.SetMuted(true);
            audio.Play(cue, direction: 0.7f);
            Assert.AreEqual(1, captions.Count);
            Assert.AreEqual("[alarm]", captions[0].Text);
            Assert.AreEqual(0.7f, captions[0].Direction, 1e-5);

            audio.SetLevel(AudioChannel.Effects, 0.3f);
            audio.ShutdownAsync().GetAwaiter().GetResult();
            var reloaded = new AudioService(store);
            Assert.AreEqual(0.3f, reloaded.Levels.effects, 1e-5);
            Assert.IsTrue(reloaded.Levels.muted);

            Object.DestroyImmediate(cue.clips[0]);
            Object.DestroyImmediate(cue);
        }
    }
}
