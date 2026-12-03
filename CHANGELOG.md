# Changelog

## [6.0.0] - 2026-12-03

Breaking release: saves are written by Newtonsoft with Unity's field rules, subclasses are saved through labels, a
save that does not fit its class is blocked instead of overwritten, and cloud sync is removed.

### Added

- Dictionaries (string, number and enum keys) and `[JsonExtensionData]`: fields written by a newer build are kept and
  written back.
- `SubtypeJsonConverter<TBase>`: fields and lists of a base class keep each value's subclass under a label of the
  game's choosing (`{"kind":"coin", …}`); renaming a class keeps old saves readable.
- `LocalDataStorageConfig.WithConverters` / `LocalDataStorageVContainerInstaller.WithConverters` for that converter and
  the game's own.

### Changed (breaking)

- Saves are Newtonsoft JSON instead of `JsonUtility`. Members follow Unity's rules: public and `[SerializeField]`
  fields, without `[NonSerialized]` or readonly ones; properties only with `[JsonProperty]`. `Vector2Int`, `Rect`,
  `Bounds` and `LayerMask` are written through their private fields. Saves of 5.x with these members read as before.
- A list or object created by a field initializer is replaced by the stored one, not appended to.
- A stored payload whose JSON does not fit its class is not loaded: it becomes `Blocked`, and `Save` over it throws
  `LocalDataWriteBlockedException` until it is deleted. Before, the load failed silently and the next save overwrote it.

### Removed

- Cloud sync: `ICloudSaveSync`, `ICloudSaveProvider`, `ICloudConflictResolver`, `CloudConflict`, `CloudSaveSummary`,
  `CloudSaveSyncConfig`, `ECloudSyncResult`, `ECloudConflictReason`, `ECloudConflictChoice`, `[CloudSync]` and
  `WithCloudSaveConfig`. A game that needs a cloud builds it over `ILocalDataStorage`.

## [5.0.1] - 2026-11-30

Patch release: the 5.0.0 changelog section opens with its summary. No code changes.

### Changed

- The 5.0.0 section of this changelog starts with a one-line summary of that release.
- README install examples point to the patch tags.

## [5.0.0] - 2026-11-30

Breaking release: the namespace becomes `GDF.LocalDataStorage`, and the cloud sync state of 4.0.0 is not read: a device
holding both a local and a cloud copy asks the conflict resolver once.

### Changed (breaking)

- Namespaces carry the `GDF.` prefix: `LocalDataStorage` → `GDF.LocalDataStorage` (with `.Internal`, `.R3` and
  `.Installers.VContainer`). Replace `using LocalDataStorage;` with `using GDF.LocalDataStorage;`. Assembly names do
  not change.
- The cloud sync state saved by 4.0.0 is not read. On the first sync after the update, a device holding both local and
  cloud data asks the game's conflict resolver once (`BothChanged`); a device with only one copy keeps it.

## [4.0.0] - 2026-11-29

Breaking release: a new storage format and a stricter contract. **Saves written by 1.x, 2.x and 3.x are not read.**
They stay on disk and are ignored; `DeleteAll` removes old files from the save folder.

### Changed

- Storage format: magic, format, schema version, type, slot, IV and an HMAC-SHA256 signature over the record. The
  signature detects damage; it is not protection against editing.
- File names: a readable type name plus hashes of `Type.ToString()` and the slot. Any slot text works on every
  file system, and names that differ only in case no longer collide.
- `Save` validates what it replaces. A damaged current file is set aside as `.sav.damaged` instead of becoming the
  backup. A save of a newer build, a save missing a migration step, or one encrypted with another pass phrase
  throws `LocalDataWriteBlockedException` and stays untouched.
- `Save` uses the runtime type of the payload, not the declared one.
- `TryLoad` returns a new instance on every call.
- A missing or throwing migration step blocks the save instead of loading unmigrated data.
- Async calls apply in call order, capture the payload when called, run PlayerPrefs work on the main thread and
  raise events on the main thread.
- The encryption key is derived once per storage instance: a 1 KB save measured 3.45 ms before and 0.41 ms after
  on a development Mac, validation included.
- `IStorageBackend`: `Read` returns only the current entry; `ReadBackup`, `RestoreBackup` and `SetAside` added;
  `Delete` removes the primary last.
- The R3 adapter compiles only when `com.cysharp.r3` is installed.

### Added

- `ILocalDataStorage.GetStatus<T>(slot)` and `ELocalDataStatus`: `Missing`, `Available`, `Damaged`, `Blocked`.
- `LocalDataWriteBlockedException`.
- `GdfLocalDataStorage.jslib`, the WebGL IndexedDB flush the file backend calls.
- Managed code stripping annotations for migration steps and the storage constructors.
- Cloud saves: `ICloudSaveSync` and its implementation `CloudSaveSync`, `ICloudSaveProvider` for the game's adapter,
  `ICloudConflictResolver` and `CloudConflict`, `[CloudSync]`, `CloudSaveSyncConfig`, `CloudSaveSummary`,
  `ECloudSyncResult`, `ECloudConflictChoice`, `ECloudConflictReason`. The VContainer installer registers
  `ICloudSaveSync`; it syncs when the container holds an `ICloudSaveProvider`.

### Fixed

- A damaged primary file (empty, truncated, garbage) no longer hides a valid backup, and the next save no longer
  replaces that backup with the damaged file.
- A valid backup is returned even when restoring the primary from it fails.
- A save folder that cannot be created no longer stops the game at startup: with no persistent data path (Android
  without shared storage) or an unwritable folder, file-backed data is `Blocked` for the session — loads find
  nothing, saves throw `LocalDataWriteBlockedException` — and an error is logged. PlayerPrefs-backed data keeps working.
- Schema versions 9, 10, 13 and 32 were read as version 1 and migrated again; versions 91, 123 and 265 could not be
  loaded.
- Date-like strings are no longer rewritten during migration.
- Overlapping async saves no longer fail on a shared temporary file or let an older payload win.
- `ListSlots` lists a slot that has only its backup left.
- The package tests no longer erase the PlayerPrefs and save files of the project that runs them.

### Notes

- The 2.0.0 entry below says existing v1 saves are read unchanged. That was true only for non-generic types on the
  PlayerPrefs backend: v1 keyed generic types by `Type.ToString()`, and switching to the file backend hid every
  PlayerPrefs save.

## [3.0.0] - 2026-11-06

Breaking release for projects on Zenject or Reflex. VContainer projects upgrade with no code changes.

### Changed

- `LocalDataStorage.Internal.LocalDataStorage` is `public sealed`, so any DI container can bind it.

### Removed

- Zenject installer (`LocalDataStorageZenjectInstaller`) and Reflex installer
  (`LocalDataStorageReflexInstaller`). The README section "Using with Zenject / Reflex" shows the
  replacement bindings.

## [2.0.0] - 2026-11-01

Breaking release. Keeps the v1 synchronous API intact — single-arg
`Save<T>(T)` / `TryLoad<T>(out T)` / `Delete<T>()` / `DeleteAll()` still work and
read existing v1 PlayerPrefs saves unchanged. Downstream packages that only used
these calls recompile against v2 with no code changes.

### Added

- **Pluggable storage backends.** `IStorageBackend` abstraction with two
  built-in implementations: `PlayerPrefsStorageBackend` (v1 layout) and
  `FileStorageBackend` (one `.sav` per key under
  `Application.persistentDataPath/saves/`, atomic `tmp -> move + .bak` writes,
  WebGL IDBFS auto-flush).
- **`[Storage(BackendType.File)]` attribute** to override the installer-level
  default backend for a single `LocalData` type.
- **Slots.** `Save<T>(string slot, T)` / `TryLoad<T>(string slot, out T)` /
  `Delete<T>(string slot)` / `ListSlots<T>()` for multi-slot workflows
  (profiles, autosaves). The empty slot is the default slot used by the
  single-arg overloads.
- **Schema migrations.** `[DataVersion(N)]` on the data class and
  `[MigrationFor(typeof(T), from, to)]` on `ILocalDataMigration`
  implementations. Steps are discovered on startup and run as a chain against
  a Newtonsoft `JObject` before deserialization. Classes without the attribute
  are implicitly version 1.
- **Change events.** `event Action<Type> DataSaved`, `event Action<Type>
  DataDeleted`, `event Action AllDeleted`.
- **R3 adapter.** New `GDF.LocalDataStorage.R3` assembly exposes `OnDataSaved`,
  `OnDataSaved<T>()`, `OnDataDeleted`, `OnDataDeleted<T>()`, `OnAllDeleted` as
  R3 `Observable<T>` streams for debouncing, filtering and lifetime binding.
- **Async API.** `SaveAsync<T>` / `TryLoadAsync<T>` / `DeleteAsync<T>` /
  `DeleteAllAsync` run serialization and encryption on the thread pool via
  UniTask. Returns `(bool Found, T Data)` so callers can `await` directly.
- **Fluent installer configuration.** `.WithFileBackend(subPath)`,
  `.WithPlayerPrefsBackend()`, `.WithEncryption(passPhrase)`,
  `.WithoutEncryption()` on the VContainer installer; equivalent fields on the
  Zenject and Reflex installers.

### Changed

- `AES encryption` can be disabled through `.WithoutEncryption()` for debug or
  tests. Default remains AES-256 with the legacy `"LocalDataStorage"` pass
  phrase (configurable).
- Payload layout now carries a 4-byte little-endian version prefix before the
  JSON. v1 payloads (no prefix, JSON starting with `{` / `[`) are detected
  automatically and treated as schema version 1 for the migration chain.
- Package now depends on `com.cysharp.unitask` (async API) and
  `com.unity.nuget.newtonsoft-json` (migration payload manipulation).

### Migration guide (v1 → v2)

1. Bump the dependency in `Packages/manifest.json` to
   `"com.gdf.local-data-storage": "https://github.com/AlexPyriel/LocalDataStorage.git#v2.0.0"`.
2. Existing `Save<T>` / `TryLoad<T>` / `Delete<T>` / `DeleteAll` calls keep
   working without modifications.
3. Existing PlayerPrefs saves are read as schema v1 and migrated on load (no
   explicit migration if the schema has not changed).
4. If the installer previously passed no configuration, the defaults (PlayerPrefs
   backend + AES + legacy pass phrase) match v1 behavior exactly.
5. To opt into the file backend:
   `new LocalDataStorageVContainerInstaller().WithFileBackend().Install(builder);`
   Mix with `[Storage(BackendType.PlayerPrefs)]` on individual types to keep a
   subset on PlayerPrefs.

## [1.0.0] - 2026-05-26

- Initial public release of the package.
- Encrypted `PlayerPrefs`-backed local storage runtime with typed save payloads.
- `TryLoad<TData>(out TData data)`-based read contract.
- Persistent key registry for package-scoped `DeleteAll()` behavior.
- Package-owned installer assemblies for `VContainer`, `Zenject`, and `Reflex`.
- EditMode coverage for roundtrip, delete, cache-clearing, and invalid-payload scenarios.
