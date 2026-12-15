namespace Studio.Core
{
    /// <summary>
    /// Small keyed store for player preferences (input bindings, audio levels, accessibility settings).
    /// Defined in Core so any module can persist settings without depending on SaveSystem;
    /// SaveSystem provides the file-backed implementation, and Phase 5 can add account sync.
    /// Values are JSON text. Keys are lower-case dotted names, e.g. "input.settings".
    /// </summary>
    public interface ISettingsStore
    {
        bool TryRead(string key, out string json);
        void Write(string key, string json);
        void Delete(string key);
    }

    /// <summary>Non-persistent store for tests and for running before storage is available.</summary>
    public sealed class InMemorySettingsStore : ISettingsStore
    {
        private readonly System.Collections.Generic.Dictionary<string, string> _values =
            new System.Collections.Generic.Dictionary<string, string>();

        public bool TryRead(string key, out string json) => _values.TryGetValue(key, out json);
        public void Write(string key, string json) => _values[key] = json;
        public void Delete(string key) => _values.Remove(key);
    }
}
