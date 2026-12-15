using System;
using UnityEngine;

namespace Studio.Audio
{
    public enum AudioChannel { Music, Effects, Voice, Interface }

    /// <summary>Player audio preferences, persisted as JSON under "audio.settings".</summary>
    [Serializable]
    public sealed class AudioLevels
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        [Range(0, 1)] public float master = 1f;
        [Range(0, 1)] public float music = 0.8f;
        [Range(0, 1)] public float effects = 1f;
        [Range(0, 1)] public float voice = 1f;
        [Range(0, 1)] public float ui = 1f;
        public bool muted;
        [Tooltip("Mix all output to one channel, for players with hearing loss in one ear or a single earbud.")]
        public bool mono;

        public float Get(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Music: return music;
                case AudioChannel.Effects: return effects;
                case AudioChannel.Voice: return voice;
                default: return ui;
            }
        }

        public void Set(AudioChannel channel, float value)
        {
            value = Mathf.Clamp01(value);
            switch (channel)
            {
                case AudioChannel.Music: music = value; break;
                case AudioChannel.Effects: effects = value; break;
                case AudioChannel.Voice: voice = value; break;
                default: ui = value; break;
            }
        }

        /// <summary>Final linear gain for a channel, including master and mute.</summary>
        public float Effective(AudioChannel channel) => muted ? 0f : Mathf.Clamp01(master) * Mathf.Clamp01(Get(channel));

        public string ToJson() => JsonUtility.ToJson(this);

        public static AudioLevels FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var l = JsonUtility.FromJson<AudioLevels>(json);
                return l != null && l.version <= CurrentVersion ? l : null;
            }
            catch (ArgumentException) { return null; }
        }
    }

    public static class VolumeMath
    {
        public const float SilentDb = -80f;

        /// <summary>Linear gain (0..1) to decibels for an AudioMixer exposed parameter. 0 maps to -80 dB.</summary>
        public static float LinearToDecibels(float linear)
        {
            linear = Mathf.Clamp01(linear);
            return linear <= 0.0001f ? SilentDb : Mathf.Max(SilentDb, 20f * Mathf.Log10(linear));
        }
    }
}
