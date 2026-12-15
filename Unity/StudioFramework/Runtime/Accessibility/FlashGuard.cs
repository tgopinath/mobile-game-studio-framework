using System;
using System.Collections.Generic;

namespace Studio.Accessibility
{
    /// <summary>
    /// Enforces the WCAG 2.3.1 general flash threshold: no more than three flashes in any one-second window.
    /// Every flash, strobe or full-screen blink must ask permission here first. When the player turns on
    /// "reduce flashing", no flash is allowed at all; show a static highlight instead.
    /// </summary>
    public sealed class FlashGuard
    {
        public const int MaxFlashesPerSecond = 3;
        private readonly Queue<double> _recent = new Queue<double>();
        private readonly Func<bool> _flashingDisabled;

        public FlashGuard(Func<bool> flashingDisabled = null) => _flashingDisabled = flashingDisabled ?? (() => false);

        public int Denied { get; private set; }

        /// <summary>Returns true and records the flash if allowed at <paramref name="now"/> (seconds).</summary>
        public bool TryFlash(double now)
        {
            if (_flashingDisabled()) { Denied++; return false; }
            while (_recent.Count > 0 && now - _recent.Peek() >= 1.0) _recent.Dequeue();
            if (_recent.Count >= MaxFlashesPerSecond) { Denied++; return false; }
            _recent.Enqueue(now);
            return true;
        }
    }
}
