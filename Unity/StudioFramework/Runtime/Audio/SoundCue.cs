using System.Collections.Generic;
using Studio.Accessibility;
using UnityEngine;

namespace Studio.Audio
{
    /// <summary>
    /// A game sound with its meaning: clips, channel, importance and caption. Gameplay plays cues, not clips,
    /// so every sound that carries information also produces a caption event.
    /// </summary>
    [CreateAssetMenu(menuName = "Studio/Sound Cue", fileName = "SoundCue")]
    public sealed class SoundCue : ScriptableObject
    {
        [Tooltip("One is picked at random each play, to avoid repetition.")]
        public List<AudioClip> clips = new List<AudioClip>();
        public AudioChannel channel = AudioChannel.Effects;
        [Range(0, 1)] public float volume = 1f;
        [Range(0, 0.5f)] public float pitchVariance;
        public bool loop;
        public CueImportance importance = CueImportance.Informative;
        [Tooltip("Short caption, e.g. \"[door creaks]\" or \"Timer: 10 seconds\". Required for Critical cues.")]
        public string caption = "";
        [Min(0.5f)] public float captionSeconds = 2.5f;

        public AudioClip PickClip()
        {
            if (clips == null || clips.Count == 0) return null;
            return clips[clips.Count == 1 ? 0 : Random.Range(0, clips.Count)];
        }

        /// <summary>Design-time problems; empty when the cue is fine.</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            bool anyClip = false;
            if (clips != null) foreach (var c in clips) if (c != null) anyClip = true;
            if (!anyClip) problems.Add("No audio clip assigned.");
            if (importance == CueImportance.Critical && string.IsNullOrWhiteSpace(caption))
                problems.Add("Critical cues must have a caption: information may never be sound-only.");
            if (loop && channel != AudioChannel.Music && importance == CueImportance.Critical)
                problems.Add("Looping critical cues need a persistent visual indicator; a one-off caption is not enough.");
            return problems;
        }
    }
}
