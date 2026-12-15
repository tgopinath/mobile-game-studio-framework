using System;
using Studio.Core;
using UnityEngine;

namespace Studio.Platform
{
    /// <summary>Forwards <see cref="StudioLog"/> to the Unity console / device log.</summary>
    public sealed class UnityLogSink : ILogSink
    {
        public void Write(LogLevel level, string category, string message, Exception exception)
        {
            var line = $"[{category}] {message}";
            switch (level)
            {
                case LogLevel.Error:
                    Debug.LogError(line);
                    if (exception != null) Debug.LogException(exception);
                    break;
                case LogLevel.Warning: Debug.LogWarning(line); break;
                default: Debug.Log(line); break;
            }
        }
    }
}
