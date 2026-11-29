using Newtonsoft.Json.Linq;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [MigrationFor(typeof(DatedData), from: 1, to: 2)]
    internal sealed class DatedDataStep : ILocalDataMigration
    {
        public JObject Migrate(JObject payload) => payload;
    }
}
