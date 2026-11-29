using Newtonsoft.Json.Linq;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [MigrationFor(typeof(Version265Data), from: 1, to: 2)]
    internal sealed class Version265DataStep : ILocalDataMigration
    {
        // Must never run: a current-version save that reaches it was misread as version 1.
        public JObject Migrate(JObject payload)
        {
            payload["Value"] = -1;
            return payload;
        }
    }
}
