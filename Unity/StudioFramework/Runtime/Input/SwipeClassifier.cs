using UnityEngine;

namespace Studio.Input
{
    public enum SwipeDirection { None, Left, Right, Up, Down }

    public enum GestureKind { None, Tap, Swipe }

    /// <summary>
    /// Classifies a completed touch as a tap or swipe. Distances are in density-independent points
    /// (1/160 inch) so a swipe needs the same physical distance on every device.
    /// </summary>
    public static class SwipeClassifier
    {
        public const float DefaultDpi = 160f;

        public static float PixelsToDp(float pixels, float dpi) => pixels * 160f / (dpi > 0f ? dpi : DefaultDpi);

        public static GestureKind Classify(Vector2 startPx, Vector2 endPx, float seconds, float dpi,
            out SwipeDirection direction, float minSwipeDp = 48f, float maxTapDp = 12f, float maxSwipeSeconds = 0.6f, float maxTapSeconds = 0.3f)
        {
            direction = SwipeDirection.None;
            var delta = endPx - startPx;
            float distDp = PixelsToDp(delta.magnitude, dpi);
            if (distDp <= maxTapDp) return seconds <= maxTapSeconds ? GestureKind.Tap : GestureKind.None;
            if (distDp < minSwipeDp || seconds > maxSwipeSeconds) return GestureKind.None;
            direction = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? (delta.x > 0 ? SwipeDirection.Right : SwipeDirection.Left)
                : (delta.y > 0 ? SwipeDirection.Up : SwipeDirection.Down);
            return GestureKind.Swipe;
        }

        public static string BindingFor(SwipeDirection d)
        {
            switch (d)
            {
                case SwipeDirection.Left: return BindingPath.GesturePrefix + "swipe-left";
                case SwipeDirection.Right: return BindingPath.GesturePrefix + "swipe-right";
                case SwipeDirection.Up: return BindingPath.GesturePrefix + "swipe-up";
                case SwipeDirection.Down: return BindingPath.GesturePrefix + "swipe-down";
                default: return null;
            }
        }

        public const string TapBinding = BindingPath.GesturePrefix + "tap";
    }
}
