using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.Handedness
{
    public enum HandednessMode { Right, Left, TwoHand, Custom }

    /// <summary>Where one on-screen control sits. Anchor is its centre, normalised 0..1 inside the safe area (0,0 = bottom-left).</summary>
    [Serializable]
    public sealed class ControlPlacement
    {
        [Tooltip("Matches OnScreenControl.ControlName.")]
        public string controlName = "";
        public Vector2 anchor = new Vector2(0.5f, 0.2f);
        [Tooltip("Diameter / side length in density-independent points.")]
        [Min(1)] public float sizeDp = 72f;
        [Range(0.2f, 1f)] public float opacity = 1f;
        public bool visible = true;

        public ControlPlacement Clone() => (ControlPlacement)MemberwiseClone();
    }

    [Serializable]
    public sealed class ControlLayout
    {
        public List<ControlPlacement> controls = new List<ControlPlacement>();

        public ControlPlacement Find(string name)
        {
            foreach (var c in controls) if (c.controlName == name) return c;
            return null;
        }

        public ControlLayout Clone()
        {
            var copy = new ControlLayout();
            foreach (var c in controls) copy.controls.Add(c.Clone());
            return copy;
        }
    }

    /// <summary>
    /// A game's default layouts. Left-hand mode mirrors the right-hand layout unless an explicit
    /// left layout is given; mirroring moves controls, it never flips the screen or gameplay direction.
    /// </summary>
    [CreateAssetMenu(menuName = "Studio/Handedness Profile", fileName = "HandednessProfile")]
    public sealed class HandednessProfile : ScriptableObject
    {
        public string profileId = "default";
        public HandednessMode defaultMode = HandednessMode.Right;
        public ControlLayout rightHand = new ControlLayout();
        [Tooltip("Leave empty to mirror the right-hand layout.")]
        public ControlLayout leftHand = new ControlLayout();
        public ControlLayout twoHand = new ControlLayout();
        [Tooltip("Controls that keep their position when mirrored, e.g. a pause button in a fixed corner.")]
        public List<string> doNotMirror = new List<string>();
        [Min(44)] public float minSizeDp = 48f;
        [Min(0)] public float minSpacingDp = 8f;

        public ControlLayout LayoutFor(HandednessMode mode)
        {
            switch (mode)
            {
                case HandednessMode.Left:
                    return leftHand != null && leftHand.controls.Count > 0 ? leftHand.Clone() : LayoutMath.Mirror(rightHand, doNotMirror);
                case HandednessMode.TwoHand:
                    return twoHand != null && twoHand.controls.Count > 0 ? twoHand.Clone() : rightHand.Clone();
                default:
                    return rightHand.Clone();
            }
        }
    }

    public static class LayoutMath
    {
        public static ControlLayout Mirror(ControlLayout layout, ICollection<string> exceptions = null)
        {
            var copy = layout.Clone();
            foreach (var c in copy.controls)
                if (exceptions == null || !exceptions.Contains(c.controlName))
                    c.anchor = new Vector2(1f - c.anchor.x, c.anchor.y);
            return copy;
        }

        public static float DpToPixels(float dp, float dpi) => dp * (dpi > 0f ? dpi : 160f) / 160f;

        /// <summary>Control bounds in pixels inside a safe area of <paramref name="areaPx"/>.</summary>
        public static Rect PixelRect(ControlPlacement c, Vector2 areaPx, float dpi)
        {
            float size = DpToPixels(c.sizeDp, dpi);
            var centre = new Vector2(c.anchor.x * areaPx.x, c.anchor.y * areaPx.y);
            return new Rect(centre - Vector2.one * size * 0.5f, Vector2.one * size);
        }
    }
}
