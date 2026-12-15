using System.Collections.Generic;
using UnityEngine;

namespace Studio.Accessibility
{
    /// <summary>
    /// Simulates colour-vision deficiencies (Machado, Oliveira &amp; Fernandes 2009, severity 1.0) so palettes
    /// can be checked in tests and the editor. Simulation is a check, not a fix: important information must
    /// also use shape, pattern, icon or text.
    /// </summary>
    public static class ColorVision
    {
        private static readonly float[] Protan = { 0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f };
        private static readonly float[] Deutan = { 0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f };
        private static readonly float[] Tritan = { 1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f };

        public static Color Simulate(Color c, ColorVisionMode mode)
        {
            if (mode == ColorVisionMode.None) return c;
            float r = ToLinear(c.r), g = ToLinear(c.g), b = ToLinear(c.b);
            if (mode == ColorVisionMode.Monochrome)
            {
                float y = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                float s = ToSrgb(y);
                return new Color(s, s, s, c.a);
            }
            var m = mode == ColorVisionMode.Protanopia ? Protan : mode == ColorVisionMode.Deuteranopia ? Deutan : Tritan;
            return new Color(
                ToSrgb(Mathf.Clamp01(m[0] * r + m[1] * g + m[2] * b)),
                ToSrgb(Mathf.Clamp01(m[3] * r + m[4] * g + m[5] * b)),
                ToSrgb(Mathf.Clamp01(m[6] * r + m[7] * g + m[8] * b)), c.a);
        }

        /// <summary>CIE76 distance in Lab. Below ~10 colours are hard to tell apart at a glance; below ~2.3 they look identical.</summary>
        public static float Distance(Color a, Color b)
        {
            var x = ToLab(a); var y = ToLab(b);
            return (x - y).magnitude;
        }

        /// <summary>The closest pair in <paramref name="palette"/> as seen with <paramref name="mode"/>.</summary>
        public static float MinPairDistance(IReadOnlyList<Color> palette, ColorVisionMode mode)
        {
            float min = float.MaxValue;
            for (int i = 0; i < palette.Count; i++)
                for (int j = i + 1; j < palette.Count; j++)
                    min = Mathf.Min(min, Distance(Simulate(palette[i], mode), Simulate(palette[j], mode)));
            return min;
        }

        private static float ToLinear(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
        private static float ToSrgb(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(v, 1f / 2.4f) - 0.055f;

        private static Vector3 ToLab(Color c)
        {
            float r = ToLinear(c.r), g = ToLinear(c.g), b = ToLinear(c.b);
            float x = (0.4124f * r + 0.3576f * g + 0.1805f * b) / 0.95047f;
            float y = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float z = (0.0193f * r + 0.1192f * g + 0.9505f * b) / 1.08883f;
            float fx = F(x), fy = F(y), fz = F(z);
            return new Vector3(116f * fy - 16f, 500f * (fx - fy), 200f * (fy - fz));
        }

        private static float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
    }
}
