using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// Default <see cref="ICloudSaveSync"/>. Packs every <see cref="CloudSyncAttribute"/> entry of the storage into one
    /// signed bundle, settles it against the cloud copy by the bundle the device last matched, and hands the bytes to an
    /// <see cref="ICloudSaveProvider"/>. Runs on the main thread.
    /// </summary>
    public sealed class CloudSaveSync : ICloudSaveSync, IDisposable
    {
        private readonly LocalDataStorage _storage;
        private readonly ICloudSaveProvider _provider;
        private readonly ICloudConflictResolver _resolver;
        private readonly CloudSaveSyncConfig _config;
        private readonly CloudSyncTypes _types;
        private readonly SemaphoreSlim _runLock = new(1, 1);

        private CloudSyncStateData _state;
        private int _changeCount;
        private CancellationTokenSource _uploadDelay;
        private bool _disposed;

        /// <inheritdoc />
        public event Action<ECloudSyncResult> Synced;

        /// <inheritdoc />
        public event Action<IReadOnlyCollection<Type>> DataApplied;

        /// <summary>Creates the sync and starts following local changes.</summary>
        /// <param name="storage">The package storage (<see cref="LocalDataStorage"/>).</param>
        /// <param name="provider">Cloud transport; <see langword="null"/> disables the sync.</param>
        /// <param name="resolver">Conflict resolver; <see langword="null"/> keeps the newer copy.</param>
        /// <param name="config">Timing; <see langword="null"/> uses <see cref="CloudSaveSyncConfig.Default"/>.</param>
        [Preserve]
        public CloudSaveSync(ILocalDataStorage storage, ICloudSaveProvider provider, ICloudConflictResolver resolver = null, CloudSaveSyncConfig config = null)
        {
            if (storage == null)
                throw new ArgumentNullException(nameof(storage));

            _storage = storage as LocalDataStorage
                ?? throw new ArgumentException($"{nameof(CloudSaveSync)} works with the package {nameof(LocalDataStorage)}.", nameof(storage));
            _provider = provider;
            _resolver = resolver;
            _config = config ?? CloudSaveSyncConfig.Default();
            _types = new CloudSyncTypes(_config.SyncedTypes);
            _state = _storage.TryLoad(out CloudSyncStateData state) ? state : new CloudSyncStateData();

            if (_provider == null)
                return;

            _storage.DataSaved += OnDataChanged;
            _storage.DataDeleted += OnDataChanged;
            _storage.AllDeleted += OnAllDeleted;
            Application.focusChanged += OnFocusChanged;
        }

        /// <inheritdoc />
        public bool IsEnabled => _provider != null;

        /// <inheritdoc />
        public bool HasPendingUpload => _provider != null && _state.Dirty;

        /// <summary>Clock for save times. Replaced by tests.</summary>
        internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

        /// <summary>Whether losing application focus uploads pending changes. Turned off by tests, whose editor focus is not the game's.</summary>
        internal bool UploadOnFocusLoss { get; set; } = true;

        /// <summary>Name written into uploaded bundles. Replaced by tests.</summary>
        internal string DeviceName { get; set; } = SystemInfo.deviceName;

        /// <inheritdoc />
        public async UniTask<ECloudSyncResult> SyncAsync(CancellationToken cancellationToken = default)
        {
            if (_provider == null || _disposed)
                return ECloudSyncResult.Disabled;

            await _runLock.WaitAsync(cancellationToken);
            ECloudSyncResult result;
            try
            {
                result = await RunAsync(cancellationToken);
            }
            finally
            {
                _runLock.Release();
            }

            Synced?.Invoke(result);
            return result;
        }

        /// <summary>Stops following local changes.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            CancelScheduledUpload();
            if (_provider == null)
                return;

            _storage.DataSaved -= OnDataChanged;
            _storage.DataDeleted -= OnDataChanged;
            _storage.AllDeleted -= OnAllDeleted;
            Application.focusChanged -= OnFocusChanged;
        }

        // ---------- one sync ----------

        private async UniTask<ECloudSyncResult> RunAsync(CancellationToken cancellationToken)
        {
            int changesAtStart = _changeCount;

            (bool accountReached, string accountId) = await TryCallAsync(token => _provider.GetAccountIdAsync(token), cancellationToken);
            if (!accountReached || string.IsNullOrEmpty(accountId))
                return ECloudSyncResult.Unavailable;

            (bool downloadReached, byte[] downloaded) = await TryCallAsync(token => _provider.DownloadAsync(token), cancellationToken);
            if (!downloadReached)
                return ECloudSyncResult.Unavailable;

            CloudBundle cloud = null;
            List<CloudRecord> cloudRecords = new();
            List<CloudRecord> unknownRecords = new();
            if (downloaded != null && downloaded.Length > 0)
            {
                ECloudBundleState bundleState = CloudBundle.Read(downloaded, out cloud);
                if (bundleState == ECloudBundleState.NewerFormat)
                    return ECloudSyncResult.NeedsGameUpdate;

                if (bundleState == ECloudBundleState.Damaged || !TrySplit(cloud, cloudRecords, unknownRecords, out bool needsUpdate))
                {
                    Debug.LogWarning("[LocalDataStorage] The cloud save is damaged; it is treated as empty and will be replaced by the local data.");
                    cloud = null;
                    cloudRecords.Clear();
                    unknownRecords.Clear();
                }
                else if (needsUpdate)
                {
                    return ECloudSyncResult.NeedsGameUpdate;
                }
            }

            List<CloudRecord> localRecords = _storage.ReadCloudRecords(_types.All, _types.Resolve);
            bool accountChanged = _state.AccountId.Length > 0 && _state.AccountId != accountId;
            bool firstSync = _state.BundleId.Length == 0;
            bool cloudChanged = cloud != null && cloud.Id != _state.BundleId;

            ECloudConflictChoice? choice;
            if (accountChanged)
            {
                choice = await ResolveAsync(ECloudConflictReason.AccountChanged, cloud, cloudRecords, localRecords, cancellationToken);
            }
            else if (cloud == null)
            {
                choice = localRecords.Count > 0 || _state.Dirty ? ECloudConflictChoice.KeepLocal : null;
            }
            else if (firstSync)
            {
                if (localRecords.Count == 0)
                    choice = ECloudConflictChoice.KeepCloud;
                else if (cloudRecords.Count == 0 && unknownRecords.Count == 0)
                    choice = ECloudConflictChoice.KeepLocal;
                else
                    choice = await ResolveAsync(ECloudConflictReason.BothChanged, cloud, cloudRecords, localRecords, cancellationToken);
            }
            else if (!cloudChanged)
            {
                choice = _state.Dirty ? ECloudConflictChoice.KeepLocal : null;
            }
            else if (!_state.Dirty)
            {
                choice = ECloudConflictChoice.KeepCloud;
            }
            else
            {
                choice = await ResolveAsync(ECloudConflictReason.BothChanged, cloud, cloudRecords, localRecords, cancellationToken);
            }

            if (choice == null)
            {
                Remember(accountId, cloud?.Id ?? _state.BundleId, dirty: _changeCount != changesAtStart, _state.ChangedAtTicks);
                return ECloudSyncResult.UpToDate;
            }

            if (choice == ECloudConflictChoice.KeepCloud)
            {
                // An empty cloud kept on purpose (a resolver after an account change) clears the local copy.
                IReadOnlyCollection<Type> changed = _storage.ReplaceCloudRecords(_types.All, cloudRecords);
                Remember(accountId, cloud?.Id ?? string.Empty, dirty: false, cloud?.SavedAtUtc.Ticks ?? 0);
                if (changed.Count > 0)
                    DataApplied?.Invoke(changed);

                return ECloudSyncResult.Applied;
            }

            // Keep local: unknown entries of the same player ride along, so an older build never drops what a newer one added.
            List<byte[]> entries = new(localRecords.Count + unknownRecords.Count);
            foreach (CloudRecord record in localRecords)
                entries.Add(record.Bytes);

            if (!accountChanged)
            {
                foreach (CloudRecord record in unknownRecords)
                    entries.Add(record.Bytes);
            }

            DateTime savedAt = _state.ChangedAtTicks > 0 ? new DateTime(_state.ChangedAtTicks, DateTimeKind.Utc) : UtcNow();
            CloudBundle upload = new(Guid.NewGuid().ToString("N"), savedAt, DeviceName, accountId, entries);
            CloudSaveSummary summary = new(savedAt, DeviceName);

            byte[] bytes = upload.Write();
            (bool uploadReached, bool _) = await TryCallAsync(
                async token =>
                {
                    await _provider.UploadAsync(bytes, summary, token);
                    return true;
                },
                cancellationToken);

            if (!uploadReached)
                return ECloudSyncResult.Unavailable;

            Remember(accountId, upload.Id, dirty: _changeCount != changesAtStart, _state.ChangedAtTicks);
            return ECloudSyncResult.Uploaded;
        }

        private bool TrySplit(CloudBundle cloud, List<CloudRecord> known, List<CloudRecord> unknown, out bool needsUpdate)
        {
            needsUpdate = false;
            foreach (byte[] entry in cloud.Entries)
            {
                if (!CloudRecord.TryOpen(entry, _types.Resolve, out CloudRecord record))
                    return false;

                if (record.IsNewerFormat || (record.Type != null && record.SchemaVersion > MigrationRegistry.GetCurrentVersion(record.Type)))
                    needsUpdate = true;
                else if (record.Type == null)
                    unknown.Add(record);
                else
                    known.Add(record);
            }

            return true;
        }

        private async UniTask<ECloudConflictChoice?> ResolveAsync(
            ECloudConflictReason reason,
            CloudBundle cloud,
            List<CloudRecord> cloudRecords,
            List<CloudRecord> localRecords,
            CancellationToken cancellationToken)
        {
            DateTime? localChangedAt = _state.ChangedAtTicks > 0 ? new DateTime(_state.ChangedAtTicks, DateTimeKind.Utc) : null;
            CloudConflict conflict = new(
                reason,
                localChangedAt,
                cloud?.SavedAtUtc,
                cloud?.DeviceName,
                localRecords.Count > 0,
                cloudRecords.Count > 0,
                (type, slot) => _types.Contains(type) ? _storage.ReadJson(type, slot) : null,
                (type, slot) => ReadCloudJson(cloudRecords, type, slot));

            if (_resolver == null)
                return DefaultChoice(conflict);

            try
            {
                return await _resolver.ResolveAsync(conflict, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[LocalDataStorage] The cloud conflict resolver failed; nothing was changed: {exception}");
                return null;
            }
        }

        private string ReadCloudJson(List<CloudRecord> records, Type type, string slot)
        {
            foreach (CloudRecord record in records)
            {
                if (record.Type == type && record.Slot == slot)
                    return _storage.DecodeSealed(type, record.Bytes);
            }

            return null;
        }

        private static ECloudConflictChoice DefaultChoice(CloudConflict conflict)
        {
            if (!conflict.HasCloudData)
                return ECloudConflictChoice.KeepLocal;

            if (conflict.Reason == ECloudConflictReason.AccountChanged || !conflict.HasLocalData)
                return ECloudConflictChoice.KeepCloud;

            DateTime local = conflict.LocalChangedAtUtc ?? DateTime.MinValue;
            DateTime remote = conflict.CloudSavedAtUtc ?? DateTime.MinValue;
            return remote > local ? ECloudConflictChoice.KeepCloud : ECloudConflictChoice.KeepLocal;
        }

        private async UniTask<(bool Reached, T Value)> TryCallAsync<T>(Func<CancellationToken, UniTask<T>> call, CancellationToken cancellationToken)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_config.RequestTimeout);
            (bool Reached, T Value) result;
            try
            {
                T value = await call(timeout.Token).Timeout(_config.RequestTimeout, DelayType.Realtime);
                result = (true, value);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await UniTask.SwitchToMainThread();
                throw;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LocalDataStorage] The cloud cannot be reached: {exception.Message}");
                result = (false, default);
            }

            // Platform SDKs and timeouts may resume on a worker thread; storage and Unity APIs need the main thread.
            await UniTask.SwitchToMainThread();
            return result;
        }

        private void Remember(string accountId, string bundleId, bool dirty, long changedAtTicks)
        {
            _state.AccountId = accountId ?? string.Empty;
            _state.BundleId = bundleId ?? string.Empty;
            _state.Dirty = dirty;
            _state.ChangedAtTicks = changedAtTicks;
            SaveState();
        }

        private void SaveState()
        {
            try
            {
                _storage.Save(_state);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LocalDataStorage] Could not remember the cloud sync state: {exception.Message}");
            }
        }

        // ---------- following local changes ----------

        private void OnDataChanged(Type type)
        {
            if (_types.Contains(type))
                MarkChanged();
        }

        private void OnAllDeleted()
        {
            // DeleteAll also cleared the remembered state: write it back, so the reset reaches the cloud instead of being undone by it.
            MarkChanged();
        }

        private void MarkChanged()
        {
            _changeCount++;
            _state.Dirty = true;
            _state.ChangedAtTicks = UtcNow().Ticks;
            SaveState();
            ScheduleUpload();
        }

        private void OnFocusChanged(bool hasFocus)
        {
            if (hasFocus || !_state.Dirty || !UploadOnFocusLoss)
                return;

            CancelScheduledUpload();
            SyncInBackgroundAsync().Forget();
        }

        private void ScheduleUpload()
        {
            if (_disposed)
                return;

            CancelScheduledUpload();
            _uploadDelay = new CancellationTokenSource();
            UploadAfterDelayAsync(_uploadDelay.Token).Forget();
        }

        private void CancelScheduledUpload()
        {
            if (_uploadDelay == null)
                return;

            _uploadDelay.Cancel();
            _uploadDelay.Dispose();
            _uploadDelay = null;
        }

        private async UniTaskVoid UploadAfterDelayAsync(CancellationToken cancellationToken)
        {
            bool cancelled = await UniTask.Delay(_config.UploadDelay, DelayType.Realtime, cancellationToken: cancellationToken)
                .SuppressCancellationThrow();
            if (!cancelled && !_disposed)
                await SyncInBackgroundAsync();
        }

        private async UniTask SyncInBackgroundAsync()
        {
            try
            {
                await SyncAsync();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[LocalDataStorage] Cloud upload failed: {exception}");
            }
        }
    }
}
