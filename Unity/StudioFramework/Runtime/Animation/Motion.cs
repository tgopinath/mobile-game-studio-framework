using System;
using System.Collections.Generic;
using Studio.Accessibility;
using UnityEngine;

namespace Studio.Animation
{
    public enum MotionKind
    {
        /// <summary>Opacity/colour changes. Kept under reduced motion, but shortened.</summary>
        Fade,
        /// <summary>Position, scale, rotation. Skipped (jumps to the end) under reduced motion.</summary>
        Movement,
        /// <summary>Camera shake, parallax, bounce, spin. Disabled under reduced motion.</summary>
        Decorative,
    }

    /// <summary>How long an animation should take for a player, given their reduced-motion preference.</summary>
    public static class MotionPolicy
    {
        public const float ReducedFadeFactor = 0.5f;

        /// <summary>0 means "apply the end state immediately".</summary>
        public static float Duration(float baseSeconds, MotionKind kind, bool reducedMotion)
        {
            if (!reducedMotion) return Mathf.Max(0f, baseSeconds);
            return kind == MotionKind.Fade ? Mathf.Max(0f, baseSeconds) * ReducedFadeFactor : 0f;
        }

        public static bool Allowed(MotionKind kind, bool reducedMotion) => !reducedMotion || kind != MotionKind.Decorative;
    }

    /// <summary>A single eased interpolation, advanced manually so it is testable and pause-friendly.</summary>
    public sealed class Tween
    {
        private readonly Action<float> _apply;
        private readonly Func<float, float> _ease;
        private float _elapsed;

        public float Duration { get; }
        public bool Done { get; private set; }
        public event Action Completed;

        public Tween(float duration, Action<float> apply, Func<float, float> ease = null)
        {
            Duration = Mathf.Max(0f, duration);
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            _ease = ease ?? Ease.OutCubic;
            if (Duration <= 0f) Finish();
        }

        public void Step(float dt)
        {
            if (Done) return;
            _elapsed += Mathf.Max(0f, dt);
            if (_elapsed >= Duration) { Finish(); return; }
            _apply(_ease(_elapsed / Duration));
        }

        public void Finish()
        {
            if (Done) return;
            Done = true;
            _apply(1f);
            Completed?.Invoke();
        }
    }

    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
    }

    /// <summary>
    /// Runs tweens with unscaled time and applies the player's motion preferences automatically.
    /// Flashes go through the accessibility <see cref="FlashGuard"/>.
    /// </summary>
    public sealed class MotionRunner : MonoBehaviour
    {
        private readonly List<Tween> _tweens = new List<Tween>();
        private static MotionRunner _instance;

        public static MotionRunner Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[Studio Motion]");
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MotionRunner>();
                }
                return _instance;
            }
        }

        private static bool Reduced => AccessibilityContext.Service?.ReducedMotion ?? false;

        public int Running => _tweens.Count;

        public Tween Run(float baseSeconds, MotionKind kind, Action<float> apply, Func<float, float> ease = null)
        {
            if (!MotionPolicy.Allowed(kind, Reduced)) { apply(1f); return new Tween(0f, _ => { }); }
            var t = new Tween(MotionPolicy.Duration(baseSeconds, kind, Reduced), apply, ease);
            if (!t.Done) _tweens.Add(t);
            return t;
        }

        public Tween Fade(CanvasGroup group, float to, float seconds = 0.2f)
        {
            float from = group.alpha;
            return Run(seconds, MotionKind.Fade, k => { if (group) group.alpha = Mathf.Lerp(from, to, k); });
        }

        public Tween Move(RectTransform rt, Vector2 to, float seconds = 0.25f)
        {
            var from = rt.anchoredPosition;
            return Run(seconds, MotionKind.Movement, k => { if (rt) rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k); });
        }

        /// <summary>Briefly tints a graphic. Refused (returns false) when the flash guard says no; show a static highlight instead.</summary>
        public bool Flash(UnityEngine.UI.Graphic graphic, Color color, float seconds = 0.15f)
        {
            var guard = AccessibilityContext.Service?.Flash;
            if (guard != null && !guard.TryFlash(Time.unscaledTimeAsDouble)) return false;
            var original = graphic.color;
            graphic.color = color;
            Run(seconds, MotionKind.Fade, k => { if (graphic) graphic.color = Color.Lerp(color, original, k); });
            return true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _tweens.Count - 1; i >= 0; i--)
            {
                _tweens[i].Step(dt);
                if (_tweens[i].Done) _tweens.RemoveAt(i);
            }
        }
    }
}
