using System;
using Newtonsoft.Json.Linq;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [MigrationFor(typeof(FailingMigrationData), from: 1, to: 2)]
    internal sealed class FailingMigrationDataStep : ILocalDataMigration
    {
        public JObject Migrate(JObject payload) => throw new InvalidOperationException("Broken migration step.");
    }
}
