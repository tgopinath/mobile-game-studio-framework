using System;
using System.Collections.Generic;
using System.IO;

namespace Studio.Platform
{
    /// <summary>
    /// Sandboxed file access with crash-safe writes. Paths are relative, use '/' separators, and may not
    /// escape the store root. SaveSystem builds on this; tests use <see cref="InMemoryFileStore"/>.
    /// </summary>
    public interface IFileStore
    {
        bool Exists(string path);
        /// <exception cref="FileNotFoundException">When the file does not exist.</exception>
        byte[] Read(string path);
        /// <summary>Writes via a temporary file so a crash never leaves a half-written file. When
        /// <paramref name="keepBackup"/> is true the previous contents stay readable via <see cref="TryReadBackup"/>.</summary>
        void WriteAtomic(string path, byte[] data, bool keepBackup);
        bool TryReadBackup(string path, out byte[] data);
        /// <summary>Deletes the file and its backup, if any.</summary>
        void Delete(string path);
        /// <summary>Renames a file, e.g. to quarantine a corrupt save. Overwrites the destination.</summary>
        void Move(string from, string to);
    }

    internal static class StorePath
    {
        public static string Normalise(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path is empty.", nameof(path));
            var p = path.Replace('\\', '/').Trim('/');
            if (Path.IsPathRooted(path) || p.Contains(":"))
                throw new ArgumentException($"Path must be relative: '{path}'.", nameof(path));
            foreach (var part in p.Split('/'))
                if (part == ".." || part == "." || part.Length == 0)
                    throw new ArgumentException($"Path may not contain empty, '.' or '..' segments: '{path}'.", nameof(path));
            return p;
        }
    }

    /// <summary>Disk-backed store under a root folder (normally Application.persistentDataPath/&lt;sub&gt;).</summary>
    public sealed class PersistentFileStore : IFileStore
    {
        private const string TempSuffix = ".tmp";
        private const string BackupSuffix = ".bak";
        private readonly string _root;

        public PersistentFileStore(string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory)) throw new ArgumentException("Root is empty.", nameof(rootDirectory));
            _root = Path.GetFullPath(rootDirectory);
            Directory.CreateDirectory(_root);
        }

        /// <summary>Store rooted at Application.persistentDataPath/<paramref name="subfolder"/>.</summary>
        public static PersistentFileStore ForPersistentData(string subfolder = "studio") =>
            new PersistentFileStore(Path.Combine(UnityEngine.Application.persistentDataPath, subfolder));

        public string Root => _root;

        private string Full(string path) => Path.Combine(_root, StorePath.Normalise(path));

        public bool Exists(string path) => File.Exists(Full(path));

        public byte[] Read(string path) => File.ReadAllBytes(Full(path));

        public void WriteAtomic(string path, byte[] data, bool keepBackup)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var target = Full(path);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            var temp = target + TempSuffix;
            var backup = target + BackupSuffix;

            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true); // reach the disk before the rename
            }

            if (!File.Exists(target)) { File.Move(temp, target); return; }

            if (keepBackup) File.Copy(target, backup, overwrite: true);
            File.Delete(target);
            File.Move(temp, target);
        }

        public bool TryReadBackup(string path, out byte[] data)
        {
            var backup = Full(path) + BackupSuffix;
            if (File.Exists(backup)) { data = File.ReadAllBytes(backup); return true; }
            data = null;
            return false;
        }

        public void Delete(string path)
        {
            var target = Full(path);
            if (File.Exists(target)) File.Delete(target);
            if (File.Exists(target + BackupSuffix)) File.Delete(target + BackupSuffix);
            if (File.Exists(target + TempSuffix)) File.Delete(target + TempSuffix);
        }

        public void Move(string from, string to)
        {
            var src = Full(from);
            var dst = Full(to);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(src, dst);
        }
    }

    /// <summary>In-memory store with the same semantics, for tests and editor tooling.</summary>
    public sealed class InMemoryFileStore : IFileStore
    {
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();
        private readonly Dictionary<string, byte[]> _backups = new Dictionary<string, byte[]>();

        public IEnumerable<string> Paths => _files.Keys;

        public bool Exists(string path) => _files.ContainsKey(StorePath.Normalise(path));

        public byte[] Read(string path)
        {
            if (_files.TryGetValue(StorePath.Normalise(path), out var d)) return (byte[])d.Clone();
            throw new FileNotFoundException(path);
        }

        public void WriteAtomic(string path, byte[] data, bool keepBackup)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var p = StorePath.Normalise(path);
            if (keepBackup && _files.TryGetValue(p, out var old)) _backups[p] = old;
            _files[p] = (byte[])data.Clone();
        }

        public bool TryReadBackup(string path, out byte[] data)
        {
            if (_backups.TryGetValue(StorePath.Normalise(path), out var d)) { data = (byte[])d.Clone(); return true; }
            data = null;
            return false;
        }

        public void Delete(string path)
        {
            var p = StorePath.Normalise(path);
            _files.Remove(p);
            _backups.Remove(p);
        }

        public void Move(string from, string to)
        {
            var src = StorePath.Normalise(from);
            if (!_files.TryGetValue(src, out var d)) throw new FileNotFoundException(from);
            _files.Remove(src);
            _files[StorePath.Normalise(to)] = d;
        }

        /// <summary>Test helper: overwrite bytes without touching the backup, to simulate corruption.</summary>
        public void CorruptForTest(string path, byte[] bytes) => _files[StorePath.Normalise(path)] = bytes;
    }
}
