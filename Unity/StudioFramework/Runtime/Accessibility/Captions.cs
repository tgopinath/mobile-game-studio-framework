using System;
using UnityEngine;

namespace Studio.Accessibility
{
    /// <summary>How much a sound or event matters to play.</summary>
    public enum CueImportance
    {
        /// <summary>Atmosphere only; nothing is lost without it.</summary>
        Ambient,
        /// <summary>Useful feedback (pickup, hit). Captioned when captions are on.</summary>
        Informative,
        /// <summary>Gameplay-relevant (enemy approaching, timer ending). Always needs a visual equivalent.</summary>
        Critical,
    }

    /// <summary>A caption for a sound or spoken line.</summary>
    public readonly struct CaptionEvent
    {
        public readonly string Text;
        public readonly CueImportance Importance;
        public readonly float DurationSeconds;
        /// <summary>-1 = left, 0 = centre/unknown, 1 = right.</summary>
        public readonly float Direction;
        /// <summary>True for dialogue (subtitles) rather than sound effects (captions).</summary>
        public readonly bool IsSpeech;

        public CaptionEvent(string text, CueImportance importance, float durationSeconds, float direction, bool isSpeech = false)
        {
            Text = text; Importance = importance; DurationSeconds = Mathf.Max(0.5f, durationSeconds);
            Direction = Mathf.Clamp(direction, -1f, 1f); IsSpeech = isSpeech;
        }
    }

    /// <summary>Everything that wants to show a caption raises it here; the UI caption presenter listens.</summary>
    public interface ICaptionBus
    {
        event Action<CaptionEvent> CaptionRaised;
        void Raise(CaptionEvent caption);
    }

    public sealed class CaptionBus : ICaptionBus
    {
        public event Action<CaptionEvent> CaptionRaised;
        public void Raise(CaptionEvent caption) => CaptionRaised?.Invoke(caption);
    }
}
