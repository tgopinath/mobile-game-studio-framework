using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    /// <summary>Checks that interactive controls are big enough to hit reliably.</summary>
    public static class TouchTargets
    {
        public static float PixelsToDp(float pixels, float dpi) => pixels * 160f / (dpi > 0f ? dpi : 160f);

        public static bool MeetsMinimum(Vector2 sizePixels, float dpi, float minDp) =>
            PixelsToDp(sizePixels.x, dpi) >= minDp - 0.01f && PixelsToDp(sizePixels.y, dpi) >= minDp - 0.01f;

        /// <summary>On-screen size in pixels of a UI element (screen-space canvases).</summary>
        public static Vector2 ScreenSize(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            var c = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return new Vector2(Mathf.Abs(c.x - a.x), Mathf.Abs(c.y - a.y));
        }

        /// <summary>Active, interactable selectables under <paramref name="root"/> that are smaller than <paramref name="minDp"/>.</summary>
        public static List<Selectable> FindUndersized(Transform root, float minDp, float dpi)
        {
            var result = new List<Selectable>();
            foreach (var s in root.GetComponentsInChildren<Selectable>(false))
                if (s.IsInteractable() && !MeetsMinimum(ScreenSize((RectTransform)s.transform), dpi, minDp)) result.Add(s);
            return result;
        }
    }
}
