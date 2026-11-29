using System.Threading;
using Cysharp.Threading.Tasks;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Answers every conflict with a fixed choice and remembers what it was shown.</summary>
    internal sealed class ScriptedConflictResolver : ICloudConflictResolver
    {
        private readonly ECloudConflictChoice _choice;

        public ScriptedConflictResolver(ECloudConflictChoice choice) => _choice = choice;

        public int Calls { get; private set; }

        public ECloudConflictReason LastReason { get; private set; }

        public int LocalLevel { get; private set; } = -1;

        public int CloudLevel { get; private set; } = -1;

        public UniTask<ECloudConflictChoice> ResolveAsync(CloudConflict conflict, CancellationToken cancellationToken)
        {
            Calls++;
            LastReason = conflict.Reason;
            LocalLevel = conflict.TryReadLocal(out CloudProgressData local) ? local.Level : -1;
            CloudLevel = conflict.TryReadCloud(out CloudProgressData cloud) ? cloud.Level : -1;
            return UniTask.FromResult(_choice);
        }
    }
}
