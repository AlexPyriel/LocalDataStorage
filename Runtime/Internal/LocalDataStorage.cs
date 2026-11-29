using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// Default <see cref="ILocalDataStorage"/>. Every operation runs under one lock and in call order: async file
    /// work is chained on the thread pool and a synchronous call first waits for that chain, so a later call can
    /// never lose to an earlier one. Every write first validates what it is about to replace.
    /// </summary>
    public sealed class LocalDataStorage : ILocalDataStorage
    {
        private readonly LocalDataStorageConfig _config;
        private readonly IStorageBackend _playerPrefsBackend;
        private readonly IStorageBackend _fileBackend;
        private readonly EncryptionService _encryption;
        private readonly MigrationRegistry _migrations;
        private readonly Dictionary<string, string> _cache = new();
        private readonly object _gate = new();
        private readonly object _queueLock = new();

        private Task _pending = Task.CompletedTask;

        /// <inheritdoc />
        public event Action<Type> DataSaved;

        /// <inheritdoc />
        public event Action<Type> DataDeleted;

        /// <inheritdoc />
        public event Action AllDeleted;

        /// <summary>Creates the storage with <see cref="LocalDataStorageConfig.Default"/>.</summary>
        [Preserve]
        public LocalDataStorage() : this(LocalDataStorageConfig.Default()) { }

        /// <summary>Creates the storage.</summary>
        /// <param name="config">Backend and encryption settings.</param>
        [Preserve]
        public LocalDataStorage(LocalDataStorageConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _playerPrefsBackend = new PlayerPrefsStorageBackend(config.PlayerPrefsPrefix);
            FileStorageBackend fileBackend = new(ResolveFileRoot(config, Application.persistentDataPath));
            if (fileBackend.UnavailableReason != null)
                Debug.LogError($"[LocalDataStorage] File saves are unavailable this session: {fileBackend.UnavailableReason}. The game runs; file-backed data is neither loaded nor saved until the next launch.");

            _fileBackend = fileBackend;
            _encryption = new EncryptionService(config.PassPhrase);
            _migrations = new MigrationRegistry();
        }

        /// <inheritdoc />
        public void Save<TData>(TData data) where TData : LocalData => Save(string.Empty, data);

        /// <inheritdoc />
        public void Save<TData>(string slot, TData data) where TData : LocalData
        {
            if (data == null)
            {
                Delete<TData>(slot);
                return;
            }

            Type type = data.GetType();
            StorageKey key = StorageKey.For(type, slot);
            string json = JsonUtility.ToJson(data);

            WaitForPending();
            WritePayload(type, key, json);
            DataSaved?.Invoke(type);
        }

        /// <inheritdoc />
        public bool TryLoad<TData>(out TData data) where TData : LocalData => TryLoad(string.Empty, out data);

        /// <inheritdoc />
        public bool TryLoad<TData>(string slot, out TData data) where TData : LocalData
        {
            Type type = typeof(TData);
            StorageKey key = StorageKey.For(type, slot);

            WaitForPending();
            data = Deserialize<TData>(key, ReadPayload(type, key));
            return data != null;
        }

        /// <inheritdoc />
        public ELocalDataStatus GetStatus<TData>(string slot = "") where TData : LocalData
        {
            Type type = typeof(TData);
            StorageKey key = StorageKey.For(type, slot);

            WaitForPending();
            lock (_gate)
            {
                return _cache.ContainsKey(key.Name)
                    ? ELocalDataStatus.Available
                    : Inspect(type, key, PickBackend(type)).Status;
            }
        }

        /// <inheritdoc />
        public void Delete<TData>() where TData : LocalData => Delete<TData>(string.Empty);

        /// <inheritdoc />
        public void Delete<TData>(string slot) where TData : LocalData
        {
            Type type = typeof(TData);
            StorageKey key = StorageKey.For(type, slot);

            WaitForPending();
            DeletePayload(type, key);
            DataDeleted?.Invoke(type);
        }

        /// <inheritdoc />
        public IEnumerable<string> ListSlots<TData>() where TData : LocalData
        {
            Type type = typeof(TData);
            string typeName = type.ToString();
            string prefix = StorageKey.PrefixOf(type);
            List<string> slots = new();

            WaitForPending();
            lock (_gate)
            {
                IStorageBackend backend = PickBackend(type);
                foreach (string name in backend.EnumerateKeys())
                {
                    if (!name.StartsWith(prefix, StringComparison.Ordinal))
                        continue;

                    try
                    {
                        if (!PayloadEnvelope.TryOpen(backend.Read(name), out PayloadEnvelope envelope)
                            && !PayloadEnvelope.TryOpen(backend.ReadBackup(name), out envelope))
                        {
                            continue;
                        }

                        if (!envelope.IsNewerFormat && envelope.TypeName == typeName)
                            slots.Add(envelope.Slot);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[LocalDataStorage] Skipped '{name}' while listing slots: {exception.Message}");
                    }
                }
            }

            return slots;
        }

        /// <inheritdoc />
        public void DeleteAll()
        {
            WaitForPending();
            lock (_gate)
            {
                _playerPrefsBackend.DeleteAll();
                _fileBackend.DeleteAll();
                _cache.Clear();
            }

            AllDeleted?.Invoke();
        }

        /// <inheritdoc />
        public UniTask SaveAsync<TData>(TData data, CancellationToken cancellationToken = default) where TData : LocalData =>
            SaveAsync(string.Empty, data, cancellationToken);

        /// <inheritdoc />
        public async UniTask SaveAsync<TData>(string slot, TData data, CancellationToken cancellationToken = default) where TData : LocalData
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (data == null)
            {
                await DeleteAsync<TData>(slot, cancellationToken);
                return;
            }

            Type type = data.GetType();
            StorageKey key = StorageKey.For(type, slot);

            // Taken before any await: the caller may edit the instance as soon as this method returns.
            string json = JsonUtility.ToJson(data);

            await RunOrderedAsync(type, () =>
            {
                WritePayload(type, key, json);
                return true;
            }, cancellationToken);

            DataSaved?.Invoke(type);
        }

        /// <inheritdoc />
        public UniTask<(bool Found, TData Data)> TryLoadAsync<TData>(CancellationToken cancellationToken = default) where TData : LocalData =>
            TryLoadAsync<TData>(string.Empty, cancellationToken);

        /// <inheritdoc />
        public async UniTask<(bool Found, TData Data)> TryLoadAsync<TData>(string slot, CancellationToken cancellationToken = default) where TData : LocalData
        {
            Type type = typeof(TData);
            StorageKey key = StorageKey.For(type, slot);

            string json = await RunOrderedAsync(type, () => ReadPayload(type, key), cancellationToken);
            TData loaded = Deserialize<TData>(key, json);
            return (loaded != null, loaded);
        }

        /// <inheritdoc />
        public async UniTask DeleteAsync<TData>(string slot = "", CancellationToken cancellationToken = default) where TData : LocalData
        {
            Type type = typeof(TData);
            StorageKey key = StorageKey.For(type, slot);

            await RunOrderedAsync(type, () =>
            {
                DeletePayload(type, key);
                return true;
            }, cancellationToken);

            DataDeleted?.Invoke(type);
        }

        /// <inheritdoc />
        public async UniTask DeleteAllAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Clears PlayerPrefs, so the whole operation stays on the main thread.
            await UniTask.SwitchToMainThread();
            DeleteAll();
        }

        // ---------- ordering ----------

        private async UniTask<TResult> RunOrderedAsync<TResult>(Type type, Func<TResult> operation, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!CanRunOnWorkerThread(type))
            {
                await UniTask.SwitchToMainThread();
                WaitForPending();
                return operation();
            }

            Task<TResult> task;
            lock (_queueLock)
            {
                task = _pending.ContinueWith(
                    _ =>
                    {
                        // Checked only before the work: a write that happened is never reported as cancelled.
                        cancellationToken.ThrowIfCancellationRequested();
                        return operation();
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
                _pending = task;
            }

            try
            {
                return await task;
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }
        }

        private bool CanRunOnWorkerThread(Type type)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return false; // WebGL has no worker threads.
#else
            // PlayerPrefs is main-thread only.
            return PickBackend(type) == _fileBackend;
#endif
        }

        private void WaitForPending()
        {
            Task pending;
            lock (_queueLock)
                pending = _pending;

            // WaitAny does not rethrow: a failure belongs to the caller that awaited that operation.
            if (!pending.IsCompleted)
                Task.WaitAny(pending);
        }

        // ---------- cloud sync support ----------

        /// <summary>
        /// Reads the sealed entries of the given types exactly as stored. An unreadable current entry falls back to its
        /// backup; an entry with neither is left out.
        /// </summary>
        internal List<CloudRecord> ReadCloudRecords(IReadOnlyCollection<Type> types, Func<string, Type> resolveType)
        {
            List<CloudRecord> records = new();

            WaitForPending();
            lock (_gate)
            {
                foreach (Type type in types)
                {
                    IStorageBackend backend = PickBackend(type);
                    string prefix = StorageKey.PrefixOf(type);
                    foreach (string name in new List<string>(backend.EnumerateKeys()))
                    {
                        if (!name.StartsWith(prefix, StringComparison.Ordinal))
                            continue;

                        try
                        {
                            if (TryOpenCloudRecord(type, name, backend.Read(name), resolveType, out CloudRecord record)
                                || TryOpenCloudRecord(type, name, backend.ReadBackup(name), resolveType, out record))
                            {
                                records.Add(record);
                            }
                        }
                        catch (Exception exception)
                        {
                            Debug.LogWarning($"[LocalDataStorage] Left '{name}' out of the cloud save: {exception.Message}");
                        }
                    }
                }
            }

            return records;
        }

        /// <summary>
        /// Makes the stored entries of the given types match the incoming ones: changed entries are written (the replaced
        /// copy becomes the backup), entries missing from <paramref name="incoming"/> are deleted. Raises no storage events.
        /// </summary>
        /// <returns>The types whose stored data changed.</returns>
        internal IReadOnlyCollection<Type> ReplaceCloudRecords(IReadOnlyCollection<Type> types, IReadOnlyList<CloudRecord> incoming)
        {
            HashSet<Type> changed = new();

            WaitForPending();
            lock (_gate)
            {
                foreach (Type type in types)
                {
                    IStorageBackend backend = PickBackend(type);
                    string prefix = StorageKey.PrefixOf(type);
                    HashSet<string> stale = new(StringComparer.Ordinal);
                    foreach (string name in backend.EnumerateKeys())
                    {
                        if (name.StartsWith(prefix, StringComparison.Ordinal))
                            stale.Add(name);
                    }

                    foreach (CloudRecord record in incoming)
                    {
                        if (record.Type != type)
                            continue;

                        StorageKey key = StorageKey.For(type, record.Slot);
                        stale.Remove(key.Name);

                        byte[] current = backend.Read(key.Name);
                        if (current != null && current.AsSpan().SequenceEqual(record.Bytes))
                            continue;

                        StoredPayload stored = Inspect(type, key, backend);
                        if (stored.Status == ELocalDataStatus.Blocked)
                        {
                            Debug.LogWarning($"[LocalDataStorage] Kept local {type.Name} (slot '{key.Slot}') over the cloud copy: {stored.Problem}");
                            continue;
                        }

                        if (stored.PrimaryDamaged)
                            backend.SetAside(key.Name);

                        backend.Write(key.Name, record.Bytes);
                        _cache.Remove(key.Name);
                        changed.Add(type);
                    }

                    foreach (string name in stale)
                    {
                        backend.Delete(name);
                        _cache.Remove(name);
                        changed.Add(type);
                    }
                }
            }

            return changed;
        }

        /// <summary>Reads the local data of a type and slot as JSON, or <see langword="null"/> when it is missing or unusable.</summary>
        internal string ReadJson(Type type, string slot)
        {
            WaitForPending();
            return ReadPayload(type, StorageKey.For(type, slot));
        }

        /// <summary>Decodes a sealed entry that is not stored locally (a cloud copy) into JSON, migrating it when older.</summary>
        internal string DecodeSealed(Type type, byte[] record)
        {
            if (!TryOpenOwn(StorageKey.For(type, ReadSlot(record)), record, out PayloadEnvelope envelope))
                return null;

            lock (_gate)
            {
                StoredPayload stored = Decode(type, envelope, primaryDamaged: false, fromBackup: false);
                return stored.Status == ELocalDataStatus.Available ? stored.Json : null;
            }
        }

        private static string ReadSlot(byte[] record) =>
            PayloadEnvelope.TryOpen(record, out PayloadEnvelope envelope) ? envelope.Slot : string.Empty;

        private static bool TryOpenCloudRecord(Type type, string name, byte[] bytes, Func<string, Type> resolveType, out CloudRecord record)
        {
            if (!CloudRecord.TryOpen(bytes, resolveType, out record) || record.Type != type)
                return false;

            // The envelope must belong to the entry it was read from, as for a local load.
            return StorageKey.For(type, record.Slot).Name == name;
        }

        // ---------- payload work ----------

        private void WritePayload(Type type, StorageKey key, string json)
        {
            lock (_gate)
            {
                IStorageBackend backend = PickBackend(type);
                StoredPayload stored = Inspect(type, key, backend);

                if (stored.Status == ELocalDataStatus.Blocked)
                    throw new LocalDataWriteBlockedException(type, key.Slot, stored.Problem);

                byte[] record = Seal(type, key, json);

                if (stored.PrimaryDamaged)
                    backend.SetAside(key.Name);

                backend.Write(key.Name, record);
                _cache[key.Name] = json;
            }
        }

        private string ReadPayload(Type type, StorageKey key)
        {
            lock (_gate)
            {
                if (_cache.TryGetValue(key.Name, out string cached))
                    return cached;

                IStorageBackend backend = PickBackend(type);
                StoredPayload stored = Inspect(type, key, backend);

                if (stored.Status != ELocalDataStatus.Available)
                {
                    if (stored.Status != ELocalDataStatus.Missing)
                        Debug.LogError($"[LocalDataStorage] Cannot load {type.Name} (slot '{key.Slot}'): {stored.Problem}");

                    return null;
                }

                if (stored.FromBackup)
                    RecoverFromBackup(key, backend, stored.PrimaryDamaged);

                _cache[key.Name] = stored.Json;
                return stored.Json;
            }
        }

        private void DeletePayload(Type type, StorageKey key)
        {
            lock (_gate)
            {
                PickBackend(type).Delete(key.Name);
                _cache.Remove(key.Name);
            }
        }

        private static void RecoverFromBackup(StorageKey key, IStorageBackend backend, bool primaryDamaged)
        {
            Debug.LogWarning($"[LocalDataStorage] '{key.Name}' was damaged or missing; loaded its backup.");

            try
            {
                if (primaryDamaged)
                    backend.SetAside(key.Name);

                backend.RestoreBackup(key.Name);
            }
            catch (Exception exception)
            {
                // The backup is already in hand; restoring the file is only housekeeping.
                Debug.LogWarning($"[LocalDataStorage] Could not restore '{key.Name}' from its backup: {exception.Message}");
            }
        }

        private StoredPayload Inspect(Type type, StorageKey key, IStorageBackend backend)
        {
            try
            {
                byte[] primary = backend.Read(key.Name);
                if (TryOpenOwn(key, primary, out PayloadEnvelope envelope))
                    return Decode(type, envelope, primaryDamaged: false, fromBackup: false);

                byte[] backup = backend.ReadBackup(key.Name);
                if (TryOpenOwn(key, backup, out envelope))
                    return Decode(type, envelope, primaryDamaged: primary != null, fromBackup: true);

                return primary == null && backup == null ? StoredPayload.Missing() : StoredPayload.Damaged();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return StoredPayload.Blocked($"the stored copy cannot be read right now ({exception.Message}).");
            }
        }

        private static bool TryOpenOwn(StorageKey key, byte[] record, out PayloadEnvelope envelope)
        {
            if (!PayloadEnvelope.TryOpen(record, out envelope))
                return false;

            return envelope.IsNewerFormat || (envelope.TypeName == key.TypeName && envelope.Slot == key.Slot);
        }

        private StoredPayload Decode(Type type, PayloadEnvelope envelope, bool primaryDamaged, bool fromBackup)
        {
            if (envelope.IsNewerFormat)
                return StoredPayload.Blocked($"it uses storage format {envelope.Format}, written by a newer package.");

            int currentVersion = MigrationRegistry.GetCurrentVersion(type);
            if (envelope.SchemaVersion > currentVersion)
                return StoredPayload.Blocked($"it has schema v{envelope.SchemaVersion}, this build knows v{currentVersion}.");

            try
            {
                byte[] body = envelope.Encrypted ? _encryption.Decrypt(envelope.Body, envelope.Iv) : envelope.Body;
                if (body.Length < 2 || body[0] != (byte)'{' || body[body.Length - 1] != (byte)'}')
                    return StoredPayload.Blocked("the body cannot be decoded with the configured pass phrase.");

                string json = Encoding.UTF8.GetString(body);
                if (envelope.SchemaVersion < currentVersion)
                    json = _migrations.Migrate(type, envelope.SchemaVersion, ParseKeepingStrings(json)).ToString(Formatting.None);

                return StoredPayload.Available(json, primaryDamaged, fromBackup);
            }
            catch (Exception exception)
            {
                // The signature is valid, so the bytes are intact: losing them is never the right answer.
                return StoredPayload.Blocked($"it cannot be decoded or migrated ({exception.Message})");
            }
        }

        private static JObject ParseKeepingStrings(string json)
        {
            using StringReader text = new(json);
            using JsonTextReader reader = new(text) { DateParseHandling = DateParseHandling.None };
            return JObject.Load(reader);
        }

        private byte[] Seal(Type type, StorageKey key, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            byte[] iv = null;

            if (_config.EncryptionEnabled)
                body = _encryption.Encrypt(body, out iv);

            return PayloadEnvelope.Seal(key, MigrationRegistry.GetCurrentVersion(type), _config.EncryptionEnabled, iv, body);
        }

        private static TData Deserialize<TData>(StorageKey key, string json) where TData : LocalData
        {
            if (json == null)
                return null;

            try
            {
                return (TData)JsonUtility.FromJson(json, typeof(TData));
            }
            catch (Exception exception)
            {
                Debug.LogError($"[LocalDataStorage] Failed to deserialize '{key.Name}': {exception}");
                return null;
            }
        }

        private IStorageBackend PickBackend(Type type)
        {
            BackendType backend = _config.DefaultBackend;
            object[] attrs = type.GetCustomAttributes(typeof(StorageAttribute), inherit: false);
            if (attrs.Length > 0)
                backend = ((StorageAttribute)attrs[0]).Backend;

            return backend switch
            {
                BackendType.File => _fileBackend,
                _ => _playerPrefsBackend,
            };
        }

        /// <summary>
        /// Save folder for the file backend, or <see langword="null"/> when the platform gave no persistent data path
        /// (Android without shared storage, tvOS): a relative path would point at the process folder.
        /// </summary>
        internal static string ResolveFileRoot(LocalDataStorageConfig config, string persistentDataPath)
        {
            if (!string.IsNullOrEmpty(config.FileAbsoluteRoot))
                return config.FileAbsoluteRoot;

            if (string.IsNullOrEmpty(persistentDataPath))
                return null;

            string sub = string.IsNullOrEmpty(config.FileSubPath) ? LocalDataStorageConfig.DEFAULT_FILE_SUB_PATH : config.FileSubPath;
            return Path.Combine(persistentDataPath, sub);
        }
    }
}
