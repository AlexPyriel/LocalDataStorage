# GDF Local Data Storage

Typed, crash-safe local data storage for Unity. Pluggable backends (PlayerPrefs or file), any slot names,
schema migrations, change events, synchronous and UniTask-based async APIs, a VContainer installer, and public
implementation types for any other DI container.

Package name: `com.gdf.local-data-storage`
Assembly name: `GDF.LocalDataStorage`

## Features

- Typed save/load through `ILocalDataStorage.Save<T>(T)` / `TryLoad<T>(out T)` / `Delete<T>()` / `DeleteAll()`.
- **Damage recovery.** Every save is signed. A damaged file is detected, its backup is loaded instead, and the
  damaged copy is set aside. A save never turns a damaged file into the backup.
- **Saves this build cannot use are kept.** A save from a newer build, one missing a migration step, or one
  encrypted with another pass phrase is never overwritten: `Save` throws `LocalDataWriteBlockedException`.
- **Status.** `GetStatus<T>()` tells `Missing`, `Available`, `Damaged` and `Blocked` apart without loading.
- **Pluggable backends.** `FileStorageBackend` (one `.sav` per key under `Application.persistentDataPath/saves/`,
  flushed atomic write, `.bak` copy, WebGL IndexedDB flush) and `PlayerPrefsStorageBackend` (no backup copy).
  When the platform gives no persistent data path or the folder cannot be created, the game still starts: file-backed
  data is `Blocked` for that session (nothing loads, `Save` throws) and an error is logged.
- **Per-type backend override** via `[Storage(BackendType.File)]` on a `LocalData` subclass.
- **Slots.** `Save<T>(string slot, T)`, `TryLoad<T>(string slot, out T)`, `ListSlots<T>()`. Any slot text works,
  including `/`, `:` and names that differ only in case.
- **Schema migrations.** `[DataVersion(N)]` on data + `[MigrationFor(type, from, to)]` on steps that implement
  `ILocalDataMigration`. Steps run as a chain against a Newtonsoft `JObject`; date-like strings stay untouched.
- **Copies, not shared instances.** `TryLoad` returns a new instance every time; editing it changes nothing until saved.
- **Change events.** `DataSaved<Type>`, `DataDeleted<Type>`, `AllDeleted`.
- **Cloud saves (opt-in).** Data marked `[CloudSync]` travels to one cloud as a single signed bundle through an
  `ICloudSaveProvider` the game writes over the platform SDK (Google Play Saved Games, iCloud, Steam Remote Storage,
  UGS Cloud Save). Saves stay local first: the game plays offline and uploads later. The newer copy wins; a conflict
  or an account change can go to the game's `ICloudConflictResolver`, for example to ask the player.
- **Async API.** `SaveAsync` / `TryLoadAsync` / `DeleteAsync` / `DeleteAllAsync`. Calls apply in call order and
  capture the payload when called. File work runs on the thread pool, PlayerPrefs on the main thread, events fire
  on the main thread.
- **R3 adapter** in a separate assembly that compiles only when `com.cysharp.r3` is installed.
- **AES-256 encryption** of the body with a fresh IV per save. `.WithoutEncryption()` writes plain JSON;
  saves written either way stay readable.
- Migration steps and the storage constructors are annotated for managed code stripping, checked on an Android
  IL2CPP build with High stripping (migration, and `.bak` after a restart). Cloud sync has not run on a device
  build yet.

## What it does not do

- **It does not stop cheating.** The pass phrase and the signature key ship inside every build, so a player can
  edit their own save. Keep anything that must be trusted (purchases, leaderboards) on a server.
- **It does not talk to a cloud by itself.** The game writes a small `ICloudSaveProvider` over its platform SDK;
  the package decides what to send, when, and which copy wins (see [8. Cloud saves](#8-cloud-saves)).
- **It does not read saves of versions before 4.0.0.** See the changelog.

## Requirements

- Unity `6000.0+`
- `com.cysharp.unitask`
- `com.unity.nuget.newtonsoft-json`
- `jp.hadashikick.vcontainer` is required only when using the bundled installer.
- `com.cysharp.r3` is required only when using the `GDF.LocalDataStorage.R3` adapter assembly.

## Installation (UPM via Git)

Add the package and its git-hosted dependencies to `Packages/manifest.json`. Package Manager reads only version
numbers from a package's own `dependencies`, so it cannot fetch git-hosted ones by itself; skip lines the project
already has:

```json
"com.gdf.local-data-storage": "https://github.com/AlexPyriel/LocalDataStorage.git#v5.0.1",
"com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11"
```

For development tracking (not recommended for production), use `#main` instead of a tag.

You can also install it from Unity Package Manager:

- `Window -> Package Manager -> + -> Add package from git URL...`
- `https://github.com/AlexPyriel/LocalDataStorage.git#v5.0.1`

## Usage

### 1. Register the service

```csharp
protected override void Configure(IContainerBuilder builder)
{
    new LocalDataStorageVContainerInstaller()
        .WithFileBackend()                          // or .WithPlayerPrefsBackend()
        .Install(builder);
}
```

Keep the default pass phrase. Changing it after a build has shipped makes every existing save `Blocked`.

Other DI containers bind the public types directly (see [Using with Zenject / Reflex](#using-with-zenject--reflex)).

### 2. Define a save payload

```csharp
[DataVersion(2)]
[Serializable]
public sealed class PlayerData : LocalData
{
    public int Coins;
    public int Gems;        // added in v2
}

// Settings are small and can be recreated: PlayerPrefs is fine. Keep progress on the file backend, which has a backup.
[Storage(BackendType.PlayerPrefs)]
[Serializable]
public sealed class SettingsData : LocalData
{
    public float Volume;
}
```

### 3. Save / load

```csharp
_storage.Save(new PlayerData { Coins = 100, Gems = 5 });

if (_storage.TryLoad(out PlayerData loaded))
    Debug.Log(loaded.Coins);

// Slots
_storage.Save("Slot 1", new PlayerData { Coins = 200 });
foreach (string slot in _storage.ListSlots<PlayerData>())
    Debug.Log(slot);
```

### 4. Handle a save that cannot be used

```csharp
switch (_storage.GetStatus<PlayerData>())
{
    case ELocalDataStatus.Missing:   StartNewGame(); break;
    case ELocalDataStatus.Available: Continue();     break;
    case ELocalDataStatus.Damaged:   StartNewGame(); break;   // saving sets the damaged copy aside
    case ELocalDataStatus.Blocked:   AskToUpdate();  break;   // a newer build wrote it: do not overwrite
}

try
{
    _storage.Save(progress);
}
catch (LocalDataWriteBlockedException)
{
    // The stored save belongs to another build. Delete<PlayerData>() only if the player chooses to start over.
}
```

`Save` throws for a disk error too (no space, no access). The previous save stays intact, so treat a failed
save of a purchase or a reward as "it did not happen".

### 5. Migrate between schema versions

```csharp
[MigrationFor(typeof(PlayerData), from: 1, to: 2)]
public sealed class PlayerData_1_to_2 : ILocalDataMigration
{
    public JObject Migrate(JObject payload)
    {
        payload["Gems"] = 0;        // default value for the new field
        return payload;
    }
}
```

The chain runs when the stored version is below the current `[DataVersion(N)]`. Steps are discovered through
assembly scanning. A step must be pure: it may run on a worker thread and must not call the storage or Unity.
A missing or throwing step leaves the save `Blocked` instead of loading half-migrated data.

### 6. Observe changes

```csharp
_storage.DataSaved += type => Debug.Log($"{type.Name} saved");

// With R3 (via GDF.LocalDataStorage.R3):
_storage.OnDataSaved<PlayerData>()
    .Debounce(TimeSpan.FromSeconds(1))
    .Subscribe(_ => Debug.Log("Player data settled"));
```

### 7. Async

```csharp
await _storage.SaveAsync(new PlayerData { Coins = 999 });
(bool found, PlayerData data) = await _storage.TryLoadAsync<PlayerData>();
```

### 8. Cloud saves

Mark the data that belongs to the player's progress. Device settings (volume, graphics) stay unmarked and stay on
the device. Types owned by other packages (a wallet, tutorial progress) are listed in the config instead.

```csharp
[Serializable, CloudSync]
public sealed class PlayerProgress : LocalData { public int Level; }
```

Write the adapter: three calls over the platform SDK. The bundle is opaque; store it byte for byte.

```csharp
public sealed class MyCloudProvider : ICloudSaveProvider
{
    public UniTask<string> GetAccountIdAsync(CancellationToken ct) { /* sign in, return the player id or null */ }
    public UniTask<byte[]> DownloadAsync(CancellationToken ct)     { /* read the save, null when there is none */ }
    public UniTask UploadAsync(byte[] bundle, CloudSaveSummary summary, CancellationToken ct) { /* write the save */ }
}
```

| Cloud | Where the three calls go |
|---|---|
| Google Play Saved Games | `OpenWithAutomaticConflictResolution`, then read the snapshot or `CommitUpdate` |
| iCloud (GameKit) | `fetchSavedGames` + `loadData`, `saveGameData`; needs iCloud Drive on the device |
| Steam | `ISteamRemoteStorage` file read and write. Do not also list the save folder in Steam Auto-Cloud |
| UGS Cloud Save | player data or player files of the Cloud Save SDK, after Authentication sign-in |

These are pointers, not tested adapters: they need the platform's own accounts and setup. A call that fails or runs
past `RequestTimeout` (10 s) counts as an unreachable cloud.

Register the adapter in the same container as the installer; the installer picks it up. An optional
`ICloudConflictResolver` goes next to it.

```csharp
new LocalDataStorageVContainerInstaller()
    .WithFileBackend()
    .WithCloudSaveConfig(CloudSaveSyncConfig.Default().WithSyncedType<CurrencyWalletData>())
    .Install(builder);
builder.Register<MyCloudProvider>(Lifetime.Singleton).As<ICloudSaveProvider>();
```

Sync at startup, after the platform sign-in and before services load their data. Uploads then follow local saves on
their own: merged after `UploadDelay` (10 s), sent when the app loses focus, retried after a failure.

```csharp
ECloudSyncResult result = await _cloudSaves.SyncAsync();
// Unavailable: no network or not signed in, play on the local save. NeedsGameUpdate: a newer build wrote the cloud copy.
```

A cloud copy that arrives later replaces the local data, keeps the old file as `.bak` and raises `DataApplied` with
the changed types; reload those services or the scene. `Delete` and `DeleteAll` of synced data reach the cloud too.

| Situation | What happens by default |
|---|---|
| Only one side changed | that side wins, no question |
| Both changed (offline play on two devices) | the newer copy by the device clocks; a resolver can decide instead |
| Another account signed in | an empty cloud receives the local data; another player's cloud copy replaces it (local kept as `.bak`) |
| Cloud written by a newer build | `NeedsGameUpdate`: nothing applied, nothing overwritten |
| Cloud copy damaged | treated as empty and replaced by the local data |

Save times come from the device clocks, so a device with a wrong clock can win or lose a conflict it should not.

## Assembly Definition Notes

`GDF.LocalDataStorage` is the runtime assembly. The R3 bridge lives in `GDF.LocalDataStorage.R3` and compiles only
when `com.cysharp.r3` is installed. The VContainer installer lives in `GDF.LocalDataStorage.Installers.VContainer`
and compiles only when `jp.hadashikick.vcontainer` is installed. The service implementations
(`GDF.LocalDataStorage.Internal.LocalDataStorage`, `GDF.LocalDataStorage.Internal.CloudSaveSync`) are `public sealed`;
backends, encryption, the migration registry and the cloud bundle format stay internal.

## Using with Zenject / Reflex

The package ships only a VContainer installer. Other containers bind the public types directly.

Zenject (`MonoInstaller` or `Installer`):

```csharp
Container.BindInstance(LocalDataStorageConfig.Default().WithFileBackend());
Container.Bind<ILocalDataStorage>().To<LocalDataStorage.Internal.LocalDataStorage>().AsSingle();
```

Reflex (`IInstaller`):

```csharp
builder.AddSingleton(LocalDataStorageConfig.Default().WithFileBackend(), typeof(LocalDataStorageConfig));
builder.AddSingleton(typeof(LocalDataStorage.Internal.LocalDataStorage), typeof(ILocalDataStorage));
```

Cloud saves pass the adapter to the constructor explicitly, so nothing depends on how a container treats optional
constructor parameters. Zenject:

```csharp
Container.Bind<ICloudSaveSync>().FromMethod(context => new LocalDataStorage.Internal.CloudSaveSync(
    context.Container.Resolve<ILocalDataStorage>(), new MyCloudProvider())).AsSingle().NonLazy();
```

Reflex, with the storage built as an instance:

```csharp
LocalDataStorage.Internal.LocalDataStorage storage = new(LocalDataStorageConfig.Default().WithFileBackend());
builder.AddSingleton(storage, typeof(ILocalDataStorage));
builder.AddSingleton(new LocalDataStorage.Internal.CloudSaveSync(storage, new MyCloudProvider()), typeof(ICloudSaveSync));
```

## Crash safety

The file backend writes in three steps:

1. The payload is written to `<key>.sav.tmp` and flushed to disk.
2. The current `<key>.sav` is renamed to `<key>.sav.bak` (the previous backup is deleted first).
3. `<key>.sav.tmp` is renamed to `<key>.sav`.

A crash between any two steps leaves a readable copy. Before step 2 the storage checks the current file; a damaged
one is moved to `<key>.sav.damaged` instead of becoming the backup. On load, a damaged or missing `<key>.sav` is
replaced from the backup. `Delete` removes the backup first and the primary last, so an interrupted delete never
brings an older save back. `DeleteAll` also removes the set-aside copies.

## License

MIT. See `LICENSE.md`.
