using UnityEngine;

namespace Studio.Platform
{
    /// <summary>Pure safe-area maths, separated from the component so it can be unit-tested.</summary>
    public static class SafeAreaMath
    {
        /// <summary>Converts a pixel safe area into RectTransform anchors (0..1) for a screen of the given size.</summary>
        public static void ToAnchors(Rect safeArea, int screenWidth, int screenHeight, out Vector2 anchorMin, out Vector2 anchorMax)
        {
            if (screenWidth <= 0 || screenHeight <= 0) { anchorMin = Vector2.zero; anchorMax = Vector2.one; return; }
            anchorMin = new Vector2(Mathf.Clamp01(safeArea.xMin / screenWidth), Mathf.Clamp01(safeArea.yMin / screenHeight));
            anchorMax = new Vector2(Mathf.Clamp01(safeArea.xMax / screenWidth), Mathf.Clamp01(safeArea.yMax / screenHeight));
        }
    }

    /// <summary>Keeps a full-screen RectTransform inside the device safe area (notches, rounded corners, home bar).</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;

        private void OnEnable() => Apply(force: true);
        private void Update() => Apply(force: false);

        private void Apply(bool force)
        {
            var safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (!force && safe == _lastSafeArea && size == _lastScreen) return;
            _lastSafeArea = safe;
            _lastScreen = size;
            SafeAreaMath.ToAnchors(safe, size.x, size.y, out var min, out var max);
            var rt = (RectTransform)transform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
