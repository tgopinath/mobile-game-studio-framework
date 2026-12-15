using System;
using System.Text;
using System.Text.RegularExpressions;
using Studio.Core;
using Studio.Platform;

namespace Studio.SaveSystem
{
    /// <summary>
    /// <see cref="ISettingsStore"/> on an <see cref="IFileStore"/>: one small JSON file per key under "settings/".
    /// Writes are atomic. Phase 5 can wrap this to sync preferences to the studio account.
    /// </summary>
    public sealed class FileSettingsStore : ISettingsStore
    {
        private static readonly Regex KeyPattern = new Regex("^[a-z0-9][a-z0-9._-]{0,99}$");
        private readonly IFileStore _files;

        public FileSettingsStore(IFileStore files) => _files = files ?? throw new ArgumentNullException(nameof(files));

        private static string PathFor(string key)
        {
            if (key == null || !KeyPattern.IsMatch(key) || key.Contains(".."))
                throw new ArgumentException($"Invalid settings key '{key}'. Use lower-case letters, digits, '.', '-', '_'.", nameof(key));
            return "settings/" + key + ".json";
        }

        public bool TryRead(string key, out string json)
        {
            var path = PathFor(key);
            json = null;
            if (!_files.Exists(path)) return false;
            try { json = Encoding.UTF8.GetString(_files.Read(path)); return true; }
            catch (Exception ex) { StudioLog.Warning("Settings", $"Could not read {path}: {ex.Message}"); return false; }
        }

        public void Write(string key, string json) =>
            _files.WriteAtomic(PathFor(key), Encoding.UTF8.GetBytes(json ?? ""), keepBackup: false);

        public void Delete(string key) => _files.Delete(PathFor(key));
    }
}
