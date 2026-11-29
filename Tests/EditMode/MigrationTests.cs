using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [System.Serializable]
    [DataVersion(2)]
    internal sealed class MigratedData : LocalData
    {
        public int Coins;
        public int Gems;   // added in v2
    }

    [MigrationFor(typeof(MigratedData), from: 1, to: 2)]
    internal sealed class MigratedData_1_to_2 : ILocalDataMigration
    {
        public JObject Migrate(JObject payload)
        {
            payload["Gems"] = 42;
            return payload;
        }
    }

    public sealed class MigrationTests
    {
        private TestStorageSandbox _sandbox;
        private ILocalDataStorage _storage;

        [SetUp]
        public void SetUp()
        {
            _sandbox = new TestStorageSandbox();
            _storage = _sandbox.Create();
        }

        [TearDown]
        public void TearDown()
        {
            _sandbox.Dispose();
        }

        [Test]
        public void Load_WithLowerVersion_RunsMigrationChain()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(MigratedData), 1, "{\"Coins\":100}");

            Assert.IsTrue(_storage.TryLoad(out MigratedData loaded));
            Assert.AreEqual(100, loaded.Coins, "Original value should survive the migration.");
            Assert.AreEqual(42, loaded.Gems, "Migration step must inject the v2 field.");
        }
    }
}
