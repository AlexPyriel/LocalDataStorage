using System;
using UnityEngine;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// The two copies an <see cref="ICloudConflictResolver"/> chooses between. Either side can be read as game data, so a
    /// game can compare its own metric (level, play time) or show both to the player.
    /// </summary>
    public sealed class CloudConflict
    {
        private readonly Func<Type, string, string> _readLocal;
        private readonly Func<Type, string, string> _readCloud;

        internal CloudConflict(
            ECloudConflictReason reason,
            DateTime? localChangedAtUtc,
            DateTime? cloudSavedAtUtc,
            string cloudDeviceName,
            bool hasLocalData,
            bool hasCloudData,
            Func<Type, string, string> readLocal,
            Func<Type, string, string> readCloud)
        {
            Reason = reason;
            LocalChangedAtUtc = localChangedAtUtc;
            CloudSavedAtUtc = cloudSavedAtUtc;
            CloudDeviceName = cloudDeviceName ?? string.Empty;
            HasLocalData = hasLocalData;
            HasCloudData = hasCloudData;
            _readLocal = readLocal;
            _readCloud = readCloud;
        }

        /// <summary>Why the copies could not be settled automatically.</summary>
        public ECloudConflictReason Reason { get; }

        /// <summary>When the local data last changed, by this device's clock; <see langword="null"/> when unknown.</summary>
        public DateTime? LocalChangedAtUtc { get; }

        /// <summary>When the cloud copy last changed, by the uploading device's clock; <see langword="null"/> when the cloud is empty.</summary>
        public DateTime? CloudSavedAtUtc { get; }

        /// <summary>Name of the device that uploaded the cloud copy, or an empty string.</summary>
        public string CloudDeviceName { get; }

        /// <summary>Whether this device holds any cloud-synced data.</summary>
        public bool HasLocalData { get; }

        /// <summary>Whether the cloud holds any data.</summary>
        public bool HasCloudData { get; }

        /// <summary>Reads the local copy of a type from its default slot.</summary>
        /// <typeparam name="TData">A <see cref="CloudSyncAttribute"/> type.</typeparam>
        /// <param name="data">The local copy, or <see langword="null"/>.</param>
        /// <returns>Whether the local copy exists and could be read.</returns>
        public bool TryReadLocal<TData>(out TData data) where TData : LocalData => TryReadLocal(string.Empty, out data);

        /// <summary>Reads the local copy of a type from a slot.</summary>
        /// <typeparam name="TData">A <see cref="CloudSyncAttribute"/> type.</typeparam>
        /// <param name="slot">Slot name; empty for the default slot.</param>
        /// <param name="data">The local copy, or <see langword="null"/>.</param>
        /// <returns>Whether the local copy exists and could be read.</returns>
        public bool TryReadLocal<TData>(string slot, out TData data) where TData : LocalData =>
            TryRead(_readLocal, slot, out data);

        /// <summary>Reads the cloud copy of a type from its default slot.</summary>
        /// <typeparam name="TData">A <see cref="CloudSyncAttribute"/> type.</typeparam>
        /// <param name="data">The cloud copy, or <see langword="null"/>.</param>
        /// <returns>Whether the cloud copy exists and could be read.</returns>
        public bool TryReadCloud<TData>(out TData data) where TData : LocalData => TryReadCloud(string.Empty, out data);

        /// <summary>Reads the cloud copy of a type from a slot.</summary>
        /// <typeparam name="TData">A <see cref="CloudSyncAttribute"/> type.</typeparam>
        /// <param name="slot">Slot name; empty for the default slot.</param>
        /// <param name="data">The cloud copy, or <see langword="null"/>.</param>
        /// <returns>Whether the cloud copy exists and could be read.</returns>
        public bool TryReadCloud<TData>(string slot, out TData data) where TData : LocalData =>
            TryRead(_readCloud, slot, out data);

        private static bool TryRead<TData>(Func<Type, string, string> read, string slot, out TData data) where TData : LocalData
        {
            data = null;
            string json = read?.Invoke(typeof(TData), slot ?? string.Empty);
            if (json == null)
                return false;

            try
            {
                data = (TData)JsonUtility.FromJson(json, typeof(TData));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LocalDataStorage] Could not read {typeof(TData).Name} for a cloud conflict: {exception.Message}");
            }

            return data != null;
        }
    }
}
