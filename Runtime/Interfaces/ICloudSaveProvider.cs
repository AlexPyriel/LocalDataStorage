using System.Threading;
using Cysharp.Threading.Tasks;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Transport to one cloud (Google Play Saved Games, iCloud, Steam Remote Storage, UGS Cloud Save). The game implements
    /// it over the platform SDK; <see cref="ICloudSaveSync"/> decides what to send, when, and which copy wins. The bundle is
    /// opaque: the provider stores and returns it byte for byte, under one name per account.
    /// </summary>
    public interface ICloudSaveProvider
    {
        /// <summary>Returns the id of the account the cloud copy belongs to, signing in first when the platform needs it.</summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A stable account id, or <see langword="null"/> when nobody is signed in.</returns>
        public UniTask<string> GetAccountIdAsync(CancellationToken cancellationToken);

        /// <summary>Downloads the stored bundle.</summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The bundle bytes, or <see langword="null"/> when the cloud has none. Throws when the cloud cannot be reached.</returns>
        public UniTask<byte[]> DownloadAsync(CancellationToken cancellationToken);

        /// <summary>Replaces the stored bundle. Throws when the upload did not complete.</summary>
        /// <param name="bundle">Bundle bytes to store unchanged.</param>
        /// <param name="summary">Save time and device, for platform metadata such as a Saved Games description.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Task that completes when the cloud holds the new bundle.</returns>
        public UniTask UploadAsync(byte[] bundle, CloudSaveSummary summary, CancellationToken cancellationToken);
    }
}
