using System;
using UnityEngine;

namespace Studio.SaveSystem
{
    /// <summary>Converts save data to and from text. Swap in a Newtonsoft or custom serializer per game if needed.</summary>
    public interface ISaveSerializer
    {
        string Serialize<T>(T value);
        T Deserialize<T>(string text);
    }

    /// <summary>Unity's JsonUtility: fast, no dependencies, but only [Serializable] fields (no dictionaries, no properties).</summary>
    public sealed class JsonUtilitySaveSerializer : ISaveSerializer
    {
        public string Serialize<T>(T value) => JsonUtility.ToJson(value);
        public T Deserialize<T>(string text) => JsonUtility.FromJson<T>(text);
    }

    /// <summary>On-disk wrapper around every save: schema version for migration, checksum for corruption detection.</summary>
    [Serializable]
    public sealed class SaveEnvelope
    {
        public const int CurrentFormat = 1;
        public int format = CurrentFormat;
        public int schemaVersion;
        public string savedAtUtc = "";
        public string checksum = "";
        public string payload = "";
    }

    /// <summary>Upgrades a payload from <see cref="FromVersion"/> to FromVersion + 1. Migrations run in sequence.</summary>
    public interface ISaveMigration
    {
        int FromVersion { get; }
        string Migrate(string payload);
    }

    /// <summary>Migration from a delegate, for small changes.</summary>
    public sealed class SaveMigration : ISaveMigration
    {
        private readonly Func<string, string> _migrate;
        public SaveMigration(int fromVersion, Func<string, string> migrate)
        {
            FromVersion = fromVersion;
            _migrate = migrate ?? throw new ArgumentNullException(nameof(migrate));
        }
        public int FromVersion { get; }
        public string Migrate(string payload) => _migrate(payload);
    }
}
