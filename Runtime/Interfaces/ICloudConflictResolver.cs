using System.Threading;
using Cysharp.Threading.Tasks;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Chooses which copy survives when the device and the cloud cannot be merged: both changed since the last sync,
    /// or the signed-in account changed. Without a resolver the newer copy wins, and after an account change the cloud
    /// copy wins unless the cloud is empty. A game implements it to compare its own metric or to ask the player.
    /// </summary>
    public interface ICloudConflictResolver
    {
        /// <summary>Picks the surviving copy.</summary>
        /// <param name="conflict">Both copies, readable through <see cref="CloudConflict.TryReadLocal{TData}(out TData)"/> and <see cref="CloudConflict.TryReadCloud{TData}(out TData)"/>.</param>
        /// <param name="cancellationToken">Cancels the decision; the sync then changes nothing.</param>
        /// <returns>The copy to keep. The other one stays recoverable: a replaced local entry becomes its <c>.bak</c>.</returns>
        public UniTask<ECloudConflictChoice> ResolveAsync(CloudConflict conflict, CancellationToken cancellationToken);
    }
}
