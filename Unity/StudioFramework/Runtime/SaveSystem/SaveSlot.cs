using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Studio.Core;
using Studio.Platform;

namespace Studio.SaveSystem
{
    /// <summary>
    /// One versioned save file (e.g. "progress.json") holding a <typeparamref name="T"/>.
    ///
    /// Guarantees:
    /// - Writes are atomic and keep the previous good file as a backup.
    /// - Every load verifies a SHA-256 checksum; a corrupt file falls back to the backup and the corrupt
    ///   file is quarantined (renamed), never silently deleted.
    /// - Older schema versions are migrated step by step. Data from a newer app version is never
    ///   overwritten: <see cref="Save"/> refuses until the app is updated.
    ///
    /// Local saves are a convenience copy. Anything of value (currency, purchases) is server-owned.
    /// </summary>
    public sealed class SaveSlot<T> where T : class, new()
    {
        private const string LogCategory = "Save";
        private readonly IFileStore _files;
        private readonly ISaveSerializer _serializer;
        private readonly Dictionary<int, ISaveMigration> _migrations = new Dictionary<int, ISaveMigration>();
        private readonly Func<DateTime> _clock;
        private bool _protectNewerData;

        public string FileName { get; }
        public int SchemaVersion { get; }

        public SaveSlot(IFileStore files, string fileName, int schemaVersion,
            IEnumerable<ISaveMigration> migrations = null, ISaveSerializer serializer = null, Func<DateTime> utcClock = null)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("File name is empty.", nameof(fileName));
            if (schemaVersion < 1) throw new ArgumentOutOfRangeException(nameof(schemaVersion), "Schema versions start at 1.");
            FileName = fileName;
            SchemaVersion = schemaVersion;
            _serializer = serializer ?? new JsonUtilitySaveSerializer();
            _clock = utcClock ?? (() => DateTime.UtcNow);
            if (migrations != null)
                foreach (var m in migrations)
                {
                    if (_migrations.ContainsKey(m.FromVersion)) throw new ArgumentException($"Two migrations from version {m.FromVersion}.");
                    _migrations.Add(m.FromVersion, m);
                }
        }

        public bool Exists => _files.Exists(FileName);

        /// <summary>
        /// Loads the save. Error codes: save.not_found, save.corrupt, save.too_new, save.migration_missing,
        /// save.migration_failed, save.unreadable.
        /// </summary>
        public Result<T> Load()
        {
            if (!_files.Exists(FileName)) return Result<T>.Fail("save.not_found", $"{FileName} does not exist.");

            byte[] primary;
            try { primary = _files.Read(FileName); }
            catch (Exception ex) { return Result<T>.Fail("save.unreadable", ex.Message); }

            var result = Decode(primary);
            if (result.IsSuccess || result.Error.Code == "save.too_new") return result;

            // Primary is damaged: keep it for support, then try the backup.
            var quarantined = Quarantine();
            if (_files.TryReadBackup(FileName, out var backupBytes))
            {
                var fromBackup = Decode(backupBytes);
                if (fromBackup.IsSuccess)
                {
                    StudioLog.Warning(LogCategory, $"{FileName} was damaged ({result.Error.Code}); restored from backup. Damaged copy: {quarantined}.");
                    return fromBackup;
                }
            }
            StudioLog.Error(LogCategory, $"{FileName} and its backup are unusable ({result.Error.Code}). Damaged copy: {quarantined}.");
            return result;
        }

        /// <summary>Loads, or returns a fresh <typeparamref name="T"/> when there is no usable save. Never returns null.</summary>
        public T LoadOrDefault()
        {
            var r = Load();
            return r.IsSuccess && r.Value != null ? r.Value : new T();
        }

        public Result Save(T data)
        {
            if (data == null) return Result.Fail("save.null", "Cannot save null.");
            if (_protectNewerData)
                return Result.Fail("save.too_new_protected", $"{FileName} was written by a newer app version; update the app before saving.");
            try
            {
                var payload = _serializer.Serialize(data);
                var envelope = new SaveEnvelope
                {
                    schemaVersion = SchemaVersion,
                    savedAtUtc = _clock().ToString("o"),
                    checksum = Hash(payload),
                    payload = payload,
                };
                _files.WriteAtomic(FileName, Encoding.UTF8.GetBytes(UnityEngine.JsonUtility.ToJson(envelope)), keepBackup: true);
                return Result.Ok();
            }
            catch (Exception ex)
            {
                StudioLog.Error(LogCategory, $"Saving {FileName} failed.", ex);
                return Result.Fail("save.write_failed", ex.Message);
            }
        }

        public void Delete()
        {
            _files.Delete(FileName);
            _protectNewerData = false;
        }

        private Result<T> Decode(byte[] bytes)
        {
            SaveEnvelope env;
            try { env = UnityEngine.JsonUtility.FromJson<SaveEnvelope>(Encoding.UTF8.GetString(bytes)); }
            catch (Exception) { return Result<T>.Fail("save.corrupt", "Envelope is not valid JSON."); }
            if (env == null || env.payload == null || env.format < 1) return Result<T>.Fail("save.corrupt", "Envelope is missing fields.");
            if (env.format > SaveEnvelope.CurrentFormat || env.schemaVersion > SchemaVersion)
            {
                _protectNewerData = true;
                return Result<T>.Fail("save.too_new", $"{FileName} has schema {env.schemaVersion}; this app understands up to {SchemaVersion}.");
            }
            if (!string.Equals(env.checksum, Hash(env.payload), StringComparison.Ordinal))
                return Result<T>.Fail("save.corrupt", "Checksum mismatch.");

            var payload = env.payload;
            for (int v = env.schemaVersion; v < SchemaVersion; v++)
            {
                if (!_migrations.TryGetValue(v, out var m))
                    return Result<T>.Fail("save.migration_missing", $"No migration from schema {v} to {v + 1}.");
                try { payload = m.Migrate(payload); }
                catch (Exception ex) { return Result<T>.Fail("save.migration_failed", $"Migration {v}->{v + 1} failed: {ex.Message}"); }
            }

            try
            {
                var value = _serializer.Deserialize<T>(payload);
                return value != null ? Result<T>.Ok(value) : Result<T>.Fail("save.corrupt", "Payload deserialised to null.");
            }
            catch (Exception ex) { return Result<T>.Fail("save.corrupt", "Payload could not be read: " + ex.Message); }
        }

        private string Quarantine()
        {
            var name = $"{FileName}.corrupt-{_clock():yyyyMMddTHHmmssfff}";
            try { _files.Move(FileName, name); return name; }
            catch (Exception ex) { StudioLog.Error(LogCategory, $"Could not quarantine {FileName}.", ex); return "(not quarantined)"; }
        }

        internal static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
