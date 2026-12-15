using System;
using System.Collections.Generic;

namespace Studio.Core
{
    public enum LogLevel { Debug = 0, Info = 1, Warning = 2, Error = 3 }

    /// <summary>Destination for log lines. The Unity console sink lives in the Platform module.</summary>
    public interface ILogSink
    {
        void Write(LogLevel level, string category, string message, Exception exception);
    }

    /// <summary>
    /// Engine-free logging facade. Core cannot reference UnityEngine, so sinks are attached at start-up.
    /// Never log personal data, auth tokens, receipts or voice transcripts at Info level or above.
    /// </summary>
    public static class StudioLog
    {
        private static readonly List<ILogSink> Sinks = new List<ILogSink>();
        private static readonly object Gate = new object();

        public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

        public static void AddSink(ILogSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            lock (Gate) { if (!Sinks.Contains(sink)) Sinks.Add(sink); }
        }

        public static void RemoveSink(ILogSink sink)
        {
            lock (Gate) { Sinks.Remove(sink); }
        }

        public static void Debug(string category, string message) => Write(LogLevel.Debug, category, message, null);
        public static void Info(string category, string message) => Write(LogLevel.Info, category, message, null);
        public static void Warning(string category, string message) => Write(LogLevel.Warning, category, message, null);
        public static void Error(string category, string message, Exception exception = null) => Write(LogLevel.Error, category, message, exception);

        private static void Write(LogLevel level, string category, string message, Exception exception)
        {
            if (level < MinimumLevel) return;
            ILogSink[] snapshot;
            lock (Gate) { snapshot = Sinks.ToArray(); }
            foreach (var sink in snapshot)
            {
                // A failing sink must never take the game down.
                try { sink.Write(level, category, message, exception); }
                catch { /* deliberately swallowed */ }
            }
        }
    }
}
