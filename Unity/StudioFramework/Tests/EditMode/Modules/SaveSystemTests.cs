using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Studio.Platform;
using Studio.SaveSystem;
using UnityEngine;

namespace Studio.Tests
{
    public class SaveSystemTests
    {
        [Serializable] public class ProgressV2 { public int level; public int stars; }

        private static readonly DateTime Fixed = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

        private static SaveSlot<ProgressV2> Slot(IFileStore files, int version = 2, params ISaveMigration[] migrations) =>
            new SaveSlot<ProgressV2>(files, "progress.json", version, migrations, null, () => Fixed);

        [Test]
        public void Round_trip()
        {
            var files = new InMemoryFileStore();
            var slot = Slot(files);
            Assert.AreEqual("save.not_found", slot.Load().Error.Code);
            Assert.IsTrue(slot.Save(new ProgressV2 { level = 3, stars = 7 }).IsSuccess);
            var loaded = slot.Load();
            Assert.IsTrue(loaded.IsSuccess, loaded.ToString());
            Assert.AreEqual(3, loaded.Value.level);
            Assert.AreEqual(7, loaded.Value.stars);
        }

        [Test]
        public void Corrupt_primary_restores_from_backup_and_is_quarantined()
        {
            var files = new InMemoryFileStore();
            var slot = Slot(files);
            slot.Save(new ProgressV2 { level = 1 });
            slot.Save(new ProgressV2 { level = 2 }); // backup now holds level 1
            files.CorruptForTest("progress.json", Encoding.UTF8.GetBytes("{\"format\":1,\"schemaVersion\":2,\"checksum\":\"x\",\"payload\":\"{}\"}"));

            var loaded = slot.Load();
            Assert.IsTrue(loaded.IsSuccess, loaded.ToString());
            Assert.AreEqual(1, loaded.Value.level, "falls back to the last good save");
            CollectionAssert.Contains(files.Paths, "progress.json.corrupt-20261215T100000000");
        }

        [Test]
        public void Corrupt_without_backup_reports_corrupt()
        {
            var files = new InMemoryFileStore();
            files.WriteAtomic("progress.json", Encoding.UTF8.GetBytes("garbage"), false);
            var r = Slot(files).Load();
            Assert.AreEqual("save.corrupt", r.Error.Code);
            Assert.AreEqual(0, Slot(files).LoadOrDefault().level, "LoadOrDefault still gives a usable object");
        }

        [Test]
        public void Migrations_run_in_sequence()
        {
            var files = new InMemoryFileStore();
            new SaveSlot<ProgressV2>(files, "progress.json", 1, null, null, () => Fixed).Save(new ProgressV2 { level = 5 });
            var m = new SaveMigration(1, json => json.Replace("\"stars\":0", "\"stars\":99"));
            var r = Slot(files, 2, m).Load();
            Assert.IsTrue(r.IsSuccess, r.ToString());
            Assert.AreEqual(99, r.Value.stars);

            Assert.AreEqual("save.migration_missing", Slot(files, 3, m).Load().Error.Code);
        }

        [Test]
        public void Data_from_a_newer_app_is_never_overwritten()
        {
            var files = new InMemoryFileStore();
            Slot(files, 3).Save(new ProgressV2 { level = 9 });
            var older = Slot(files, 2);
            Assert.AreEqual("save.too_new", older.Load().Error.Code);
            Assert.AreEqual("save.too_new_protected", older.Save(new ProgressV2()).Error.Code);
            Assert.AreEqual(9, Slot(files, 3).Load().Value.level);
        }

        [Test]
        public void Persistent_store_writes_atomically_and_keeps_backup()
        {
            var root = Path.Combine(Application.temporaryCachePath, "studio-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new PersistentFileStore(root);
                store.WriteAtomic("a/b.txt", Encoding.UTF8.GetBytes("one"), true);
                store.WriteAtomic("a/b.txt", Encoding.UTF8.GetBytes("two"), true);
                Assert.AreEqual("two", Encoding.UTF8.GetString(store.Read("a/b.txt")));
                Assert.IsTrue(store.TryReadBackup("a/b.txt", out var backup));
                Assert.AreEqual("one", Encoding.UTF8.GetString(backup));
                Assert.IsFalse(File.Exists(Path.Combine(root, "a/b.txt.tmp")));
                store.Delete("a/b.txt");
                Assert.IsFalse(store.Exists("a/b.txt"));
                Assert.IsFalse(store.TryReadBackup("a/b.txt", out _));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [TestCase("../escape.txt")]
        [TestCase("/etc/passwd")]
        [TestCase("a/./b")]
        [TestCase("")]
        public void Store_paths_cannot_escape_the_root(string path)
        {
            Assert.Throws<ArgumentException>(() => new InMemoryFileStore().Exists(path));
        }

        [Test]
        public void File_settings_store_round_trip_and_key_rules()
        {
            var store = new FileSettingsStore(new InMemoryFileStore());
            Assert.IsFalse(store.TryRead("audio.settings", out _));
            store.Write("audio.settings", "{\"a\":1}");
            Assert.IsTrue(store.TryRead("audio.settings", out var json));
            Assert.AreEqual("{\"a\":1}", json);
            Assert.Throws<ArgumentException>(() => store.Write("../x", "{}"));
            Assert.Throws<ArgumentException>(() => store.Write("Upper", "{}"));
        }
    }
}
