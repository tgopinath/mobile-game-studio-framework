using System;
using UnityEngine;

namespace Studio.VoiceControl
{
    public enum ListeningMode { PushToTalk, Continuous }

    /// <summary>Player voice preferences, persisted under "voice.settings". Voice is off until the player turns it on.</summary>
    [Serializable]
    public sealed class VoiceSettings
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public bool enabled;
        public ListeningMode mode = ListeningMode.PushToTalk;
        [Tooltip("Continuous listening needs explicit, recorded consent.")]
        public bool continuousConsent;
        public string continuousConsentUtc = "";
        public string language = "en";
        [Tooltip("Minimum combined confidence (recogniser × phrase match) to act. Higher = fewer mistakes, more 'didn't catch that'.")]
        [Range(0.3f, 0.95f)] public float minConfidence = 0.55f;
        [Tooltip("Speak a short confirmation of what was done.")]
        public bool spokenConfirmation;
        public bool showRecognizedText = true;
        [Tooltip("Continuous listening switches itself off after this many seconds without a command, to save battery.")]
        [Min(30)] public float continuousTimeoutSeconds = 300f;

        public string ToJson() => JsonUtility.ToJson(this);

        public static VoiceSettings FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var s = JsonUtility.FromJson<VoiceSettings>(json);
                if (s == null || s.version > CurrentVersion) return null;
                s.minConfidence = Mathf.Clamp(s.minConfidence, 0.3f, 0.95f);
                if (s.mode == ListeningMode.Continuous && !s.continuousConsent) s.mode = ListeningMode.PushToTalk;
                return s;
            }
            catch (ArgumentException) { return null; }
        }
    }
}
