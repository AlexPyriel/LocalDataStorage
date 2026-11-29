using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Keeps the <see cref="CloudSyncAttribute"/> data of <see cref="ILocalDataStorage"/> in step with one cloud. Saves stay
    /// local first: the game plays without a network, and the cloud holds a copy. Downloads run when the game calls
    /// <see cref="SyncAsync"/>; uploads follow local changes on their own, merged after a short delay, sent when the
    /// application loses focus and retried after a failed attempt. Without an <see cref="ICloudSaveProvider"/> it does nothing.
    /// </summary>
    public interface ICloudSaveSync
    {
        /// <summary>Raised after every sync attempt with its outcome.</summary>
        public event Action<ECloudSyncResult> Synced;

        /// <summary>
        /// Raised when a cloud copy replaced local data, with the types that changed. Services that already loaded those
        /// types read them again, or the game reloads its scene.
        /// </summary>
        public event Action<IReadOnlyCollection<Type>> DataApplied;

        /// <summary>Whether a cloud provider is registered.</summary>
        public bool IsEnabled { get; }

        /// <summary>Whether local changes wait to be uploaded.</summary>
        public bool HasPendingUpload { get; }

        /// <summary>
        /// Downloads the cloud copy, settles it against the local data and uploads local changes. Calls run one at a time.
        /// Call it at startup, after the platform sign-in and before services load their data.
        /// </summary>
        /// <param name="cancellationToken">Cancels the attempt.</param>
        /// <returns>The outcome. Network and sign-in failures return <see cref="ECloudSyncResult.Unavailable"/> instead of throwing.</returns>
        public UniTask<ECloudSyncResult> SyncAsync(CancellationToken cancellationToken = default);
    }
}
