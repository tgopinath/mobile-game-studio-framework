# SaveSystem

Local, versioned, corruption-tolerant saves on `Platform.IFileStore`.

```csharp
var files = PersistentFileStore.ForPersistentData();
var progress = new SaveSlot<Progress>(files, "progress.json", schemaVersion: 2,
    migrations: new[] { new SaveMigration(1, json => /* v1 → v2 */ json) });
var data = progress.LoadOrDefault();
lifecycle.Paused += () => progress.Save(data);
```

- Atomic writes; the previous good file is kept as a backup.
- SHA-256 checksum on every load. A damaged file is renamed `<name>.corrupt-<timestamp>` (never deleted) and the backup is used.
- Step-by-step schema migrations. A save from a **newer** app version is never overwritten: `Save` returns `save.too_new_protected`.
- `FileSettingsStore` implements `Core.ISettingsStore` for player preferences (`settings/<key>.json`).

Local saves are a convenience copy. Currency, purchases and anything else of value are server-owned (Phase 5+).
