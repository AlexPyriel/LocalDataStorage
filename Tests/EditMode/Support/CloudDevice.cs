using System;
using GDF.LocalDataStorage.Internal;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>One simulated device: its own sandboxed storage and a cloud sync over the shared provider, with a test clock.</summary>
    internal sealed class CloudDevice : IDisposable
    {
        private readonly TestStorageSandbox _sandbox = new();
        private DateTime _now;

        public CloudDevice(string name, ICloudSaveProvider provider, DateTime start, ICloudConflictResolver resolver = null, CloudSaveSyncConfig config = null)
        {
            _now = start;
            Provider = provider;
            Resolver = resolver;
            Config = config ?? CloudSaveSyncConfig.Default().WithUploadDelay(TimeSpan.FromHours(1)).WithRequestTimeout(TimeSpan.FromSeconds(5));
            Name = name;
            Restart();
        }

        public string Name { get; }

        public ICloudSaveProvider Provider { get; }

        public ICloudConflictResolver Resolver { get; }

        public CloudSaveSyncConfig Config { get; }

        public ILocalDataStorage Storage { get; private set; }

        public CloudSaveSync Sync { get; private set; }

        public string Root => _sandbox.Root;

        /// <summary>Moves the device clock forward.</summary>
        public void Advance(TimeSpan time) => _now += time;

        /// <summary>Saves progress at the current device time.</summary>
        public void SaveLevel(int level) => Storage.Save(new CloudProgressData { Level = level });

        /// <summary>Reads the stored progress, or -1 when there is none.</summary>
        public int LoadLevel() => Storage.TryLoad(out CloudProgressData data) ? data.Level : -1;

        /// <summary>Simulates closing and reopening the game: a new storage and sync over the same files.</summary>
        public void Restart()
        {
            Sync?.Dispose();
            Storage = _sandbox.Create();
            Sync = new CloudSaveSync(Storage, Provider, Resolver, Config)
            {
                UtcNow = () => _now,
                DeviceName = Name,
                UploadOnFocusLoss = false,
            };
        }

        public void Dispose()
        {
            Sync?.Dispose();
            _sandbox.Dispose();
        }
    }
}
