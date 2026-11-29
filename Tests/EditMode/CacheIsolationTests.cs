using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Callers can never change what counts as stored without calling Save.</summary>
    public sealed class CacheIsolationTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void TryLoad_EditedResult_DoesNotLeakIntoNextLoad()
        {
            ILocalDataStorage storage = _sandbox.Create();
            storage.Save(new TestProgressData { Level = 1 });

            storage.TryLoad(out TestProgressData first);
            first.Level = 99;

            storage.TryLoad(out TestProgressData second);
            Assert.AreEqual(1, second.Level);
        }

        [Test]
        public void Save_InstanceEditedAfterwards_DoesNotLeakIntoLoad()
        {
            ILocalDataStorage storage = _sandbox.Create();
            TestProgressData data = new() { Level = 1 };
            storage.Save(data);
            data.Level = 99;

            storage.TryLoad(out TestProgressData loaded);
            Assert.AreEqual(1, loaded.Level);
        }
    }
}
