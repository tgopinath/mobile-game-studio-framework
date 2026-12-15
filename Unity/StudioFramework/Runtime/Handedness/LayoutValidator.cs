using System.Collections.Generic;
using UnityEngine;

namespace Studio.Handedness
{
    public enum LayoutIssueKind { TooSmall, Overlap, OffScreen, Missing, Duplicate }

    public readonly struct LayoutIssue
    {
        public readonly LayoutIssueKind Kind;
        public readonly string Control;
        public readonly string Other;
        public LayoutIssue(LayoutIssueKind kind, string control, string other = null) { Kind = kind; Control = control; Other = other; }
        public override string ToString() => Other == null ? $"{Kind}: {Control}" : $"{Kind}: {Control} / {Other}";
    }

    /// <summary>
    /// Checks a layout on a given screen: every required control present and visible, at least the minimum
    /// size, fully on screen, and not overlapping another control (including spacing). Custom layouts are
    /// validated before they can be saved, so a player can never save an unusable layout.
    /// </summary>
    public static class LayoutValidator
    {
        public static List<LayoutIssue> Validate(ControlLayout layout, Vector2 safeAreaPx, float dpi,
            float minSizeDp, float minSpacingDp, IEnumerable<string> requiredControls = null)
        {
            var issues = new List<LayoutIssue>();
            var seen = new HashSet<string>();
            var rects = new List<(string name, Rect rect)>();
            foreach (var c in layout.controls)
            {
                if (!seen.Add(c.controlName)) { issues.Add(new LayoutIssue(LayoutIssueKind.Duplicate, c.controlName)); continue; }
                if (!c.visible) continue;
                if (c.sizeDp < minSizeDp - 0.01f) issues.Add(new LayoutIssue(LayoutIssueKind.TooSmall, c.controlName));
                var r = LayoutMath.PixelRect(c, safeAreaPx, dpi);
                if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > safeAreaPx.x + 0.5f || r.yMax > safeAreaPx.y + 0.5f)
                    issues.Add(new LayoutIssue(LayoutIssueKind.OffScreen, c.controlName));
                rects.Add((c.controlName, r));
            }
            float gap = LayoutMath.DpToPixels(minSpacingDp, dpi);
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    var a = rects[i].rect;
                    var grown = new Rect(a.x - gap, a.y - gap, a.width + 2 * gap, a.height + 2 * gap);
                    if (grown.Overlaps(rects[j].rect)) issues.Add(new LayoutIssue(LayoutIssueKind.Overlap, rects[i].name, rects[j].name));
                }
            if (requiredControls != null)
                foreach (var name in requiredControls)
                {
                    var c = layout.Find(name);
                    if (c == null || !c.visible) issues.Add(new LayoutIssue(LayoutIssueKind.Missing, name));
                }
            return issues;
        }
    }
}
