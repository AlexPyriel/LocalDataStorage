using System;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// What this device remembers about its last sync: which account and which cloud bundle it matched, and whether local
    /// cloud-synced data changed since. Kept in PlayerPrefs, apart from the synced data itself.
    /// </summary>
    [Serializable]
    [Storage(BackendType.PlayerPrefs)]
    internal sealed class CloudSyncStateData : LocalData
    {
        /// <summary>Account of the last successful sync; empty before the first one.</summary>
        public string AccountId = string.Empty;

        /// <summary>Id of the cloud bundle the device matched at the last sync; empty before the first one.</summary>
        public string BundleId = string.Empty;

        /// <summary>Whether cloud-synced data changed locally since the last sync.</summary>
        public bool Dirty;

        /// <summary>UTC ticks of the last local change to cloud-synced data; 0 when unknown.</summary>
        public long ChangedAtTicks;
    }
}
