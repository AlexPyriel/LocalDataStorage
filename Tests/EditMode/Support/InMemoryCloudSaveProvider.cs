using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>A cloud held in memory, shared by the "devices" of one test. Can go offline, switch account or never answer.</summary>
    internal sealed class InMemoryCloudSaveProvider : ICloudSaveProvider
    {
        public string AccountId { get; set; } = "player-1";

        public byte[] Stored { get; set; }

        public bool Offline { get; set; }

        public bool NeverAnswers { get; set; }

        public int Uploads { get; private set; }

        public CloudSaveSummary LastSummary { get; private set; }

        public async UniTask<string> GetAccountIdAsync(CancellationToken cancellationToken)
        {
            await Answer(cancellationToken);
            return AccountId;
        }

        public async UniTask<byte[]> DownloadAsync(CancellationToken cancellationToken)
        {
            await Answer(cancellationToken);
            return Stored;
        }

        public async UniTask UploadAsync(byte[] bundle, CloudSaveSummary summary, CancellationToken cancellationToken)
        {
            await Answer(cancellationToken);
            Stored = bundle;
            LastSummary = summary;
            Uploads++;
        }

        private async UniTask Answer(CancellationToken cancellationToken)
        {
            if (NeverAnswers)
                await UniTask.Never(cancellationToken);

            if (Offline)
                throw new InvalidOperationException("offline");
        }
    }
}
