using UnityEngine;

namespace Studio.Input
{
    /// <summary>Stick and axis shaping. Pure functions so tuning is unit-tested.</summary>
    public static class AxisProcessing
    {
        /// <summary>
        /// Radial dead zone with rescaling: inside <paramref name="deadZone"/> returns zero; outside, the
        /// remaining range maps smoothly onto 0..1 so there is no jump at the edge. Magnitude is clamped to 1.
        /// </summary>
        public static Vector2 Shape(Vector2 raw, float deadZone, float sensitivity)
        {
            deadZone = Mathf.Clamp(deadZone, 0f, 0.99f);
            float mag = raw.magnitude;
            if (mag <= deadZone || mag <= 0f) return Vector2.zero;
            float rescaled = Mathf.Clamp01((Mathf.Min(mag, 1f) - deadZone) / (1f - deadZone));
            float shaped = Mathf.Clamp01(rescaled * Mathf.Max(0f, sensitivity));
            return raw / mag * shaped;
        }

        public static float Shape(float raw, float deadZone, float sensitivity)
        {
            var v = Shape(new Vector2(raw, 0f), deadZone, sensitivity);
            return v.x;
        }
    }
}
