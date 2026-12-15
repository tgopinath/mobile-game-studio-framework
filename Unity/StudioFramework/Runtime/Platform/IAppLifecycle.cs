using System;

namespace Studio.Platform
{
    /// <summary>
    /// Application lifecycle events. On mobile, <see cref="Paused"/> is the last reliable moment to save:
    /// the OS may kill a backgrounded app without <see cref="Quitting"/> ever firing.
    /// </summary>
    public interface IAppLifecycle
    {
        bool IsPaused { get; }
        bool HasFocus { get; }
        event Action Paused;
        event Action Resumed;
        event Action<bool> FocusChanged;
        event Action Quitting;
    }
}
