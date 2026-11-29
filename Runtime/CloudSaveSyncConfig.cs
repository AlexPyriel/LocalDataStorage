using System;
using System.Collections.Generic;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Timing of <see cref="ICloudSaveSync"/> and the extra types it carries. Immutable: every <c>With*</c> call returns a copy.
    /// </summary>
    public sealed class CloudSaveSyncConfig
    {
        /// <summary>Default wait after the last local change before uploading, so a burst of saves sends one upload.</summary>
        public static readonly TimeSpan DEFAULT_UPLOAD_DELAY = TimeSpan.FromSeconds(10);

        /// <summary>Default limit for one provider request; a request past it counts as an unreachable cloud.</summary>
        public static readonly TimeSpan DEFAULT_REQUEST_TIMEOUT = TimeSpan.FromSeconds(10);

        private readonly Type[] _syncedTypes;

        private CloudSaveSyncConfig(TimeSpan uploadDelay, TimeSpan requestTimeout, Type[] syncedTypes)
        {
            UploadDelay = uploadDelay;
            RequestTimeout = requestTimeout;
            _syncedTypes = syncedTypes;
        }

        /// <summary>Wait after the last local change before uploading. Real time: it runs while the game is paused.</summary>
        public TimeSpan UploadDelay { get; }

        /// <summary>Limit for one provider request, so a startup sync never holds the player longer than this per request.</summary>
        public TimeSpan RequestTimeout { get; }

        /// <summary>
        /// Types synced in addition to those marked with <see cref="CloudSyncAttribute"/>: data classes owned by other
        /// packages (a wallet, tutorial progress) that the game cannot annotate.
        /// </summary>
        public IReadOnlyCollection<Type> SyncedTypes => _syncedTypes;

        /// <summary>Creates the default timing with no extra types.</summary>
        /// <returns>A config with <see cref="DEFAULT_UPLOAD_DELAY"/> and <see cref="DEFAULT_REQUEST_TIMEOUT"/>.</returns>
        public static CloudSaveSyncConfig Default() => new(DEFAULT_UPLOAD_DELAY, DEFAULT_REQUEST_TIMEOUT, Array.Empty<Type>());

        /// <summary>Returns a copy with another upload delay.</summary>
        /// <param name="uploadDelay">Zero or more; zero uploads on the next frame after a change.</param>
        /// <returns>The changed copy.</returns>
        public CloudSaveSyncConfig WithUploadDelay(TimeSpan uploadDelay)
        {
            if (uploadDelay < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(uploadDelay), "The upload delay cannot be negative.");

            return new CloudSaveSyncConfig(uploadDelay, RequestTimeout, _syncedTypes);
        }

        /// <summary>Returns a copy with another request timeout.</summary>
        /// <param name="requestTimeout">More than zero.</param>
        /// <returns>The changed copy.</returns>
        public CloudSaveSyncConfig WithRequestTimeout(TimeSpan requestTimeout)
        {
            if (requestTimeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(requestTimeout), "The request timeout must be positive.");

            return new CloudSaveSyncConfig(UploadDelay, requestTimeout, _syncedTypes);
        }

        /// <summary>Returns a copy that also syncs <typeparamref name="TData"/>, as if it carried <see cref="CloudSyncAttribute"/>.</summary>
        /// <typeparam name="TData">A concrete data type, usually one owned by another package.</typeparam>
        /// <returns>The changed copy.</returns>
        public CloudSaveSyncConfig WithSyncedType<TData>() where TData : LocalData
        {
            if (Array.IndexOf(_syncedTypes, typeof(TData)) >= 0)
                return this;

            Type[] types = new Type[_syncedTypes.Length + 1];
            _syncedTypes.CopyTo(types, 0);
            types[_syncedTypes.Length] = typeof(TData);
            return new CloudSaveSyncConfig(UploadDelay, RequestTimeout, types);
        }
    }
}
