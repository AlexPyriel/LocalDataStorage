using System.IO;
using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>A save this build cannot upgrade is refused and left byte-for-byte intact.</summary>
    public sealed class SchemaVersionTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void RoundTrip_Version8_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version8Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version8Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version9_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version9Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version9Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version10_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version10Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version10Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version13_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version13Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version13Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version32_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version32Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version32Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version91_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version91Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version91Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version123_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version123Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version123Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version265_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version265Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version265Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void RoundTrip_Version300_DoesNotRunMigrations()
        {
            _sandbox.Create().Save(new Version300Data { Value = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out Version300Data loaded));
            Assert.AreEqual(5, loaded.Value);
        }

        [Test]
        public void Load_NewerSchema_IsRefused()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 2, "{\"Level\":7}");

            Assert.IsFalse(_sandbox.Create().TryLoad(out TestProgressData _));
        }

        [Test]
        public void Save_OverNewerSchema_ThrowsAndKeepsFile([Values] bool loadFirst)
        {
            string path = TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 2, "{\"Level\":7}");
            byte[] before = File.ReadAllBytes(path);

            ILocalDataStorage storage = _sandbox.Create();
            if (loadFirst)
                storage.TryLoad(out TestProgressData _);

            Assert.Catch(() => storage.Save(new TestProgressData()));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }

        [Test]
        public void Load_MigrationGap_IsRefused()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(GappedData), 1, "{\"Value\":7}");

            Assert.IsFalse(_sandbox.Create().TryLoad(out GappedData _));
        }

        [Test]
        public void Save_OverMigrationGap_ThrowsAndKeepsFile([Values] bool loadFirst)
        {
            string path = TestPayloadFactory.Write(_sandbox.Root, typeof(GappedData), 1, "{\"Value\":7}");
            byte[] before = File.ReadAllBytes(path);

            ILocalDataStorage storage = _sandbox.Create();
            if (loadFirst)
                storage.TryLoad(out GappedData _);

            Assert.Catch(() => storage.Save(new GappedData()));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }

        [Test]
        public void Load_FailingMigration_IsRefused()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(FailingMigrationData), 1, "{\"Value\":7}");

            Assert.IsFalse(_sandbox.Create().TryLoad(out FailingMigrationData _));
        }

        [Test]
        public void Save_OverFailingMigration_ThrowsAndKeepsFile([Values] bool loadFirst)
        {
            string path = TestPayloadFactory.Write(_sandbox.Root, typeof(FailingMigrationData), 1, "{\"Value\":7}");
            byte[] before = File.ReadAllBytes(path);

            ILocalDataStorage storage = _sandbox.Create();
            if (loadFirst)
                storage.TryLoad(out FailingMigrationData _);

            Assert.Catch(() => storage.Save(new FailingMigrationData()));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }

        [Test]
        public void Delete_NewerSchema_AllowsSavingAgain()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 2, "{\"Level\":7}");
            ILocalDataStorage storage = _sandbox.Create();
            storage.TryLoad(out TestProgressData _);

            storage.Delete<TestProgressData>();
            storage.Save(new TestProgressData { Level = 1 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public void Migration_DateLikeString_IsUntouched()
        {
            const string WHEN = "2026-01-01T10:00:00.000+03:00";
            TestPayloadFactory.Write(_sandbox.Root, typeof(DatedData), 1, "{\"When\":\"" + WHEN + "\"}");

            Assert.IsTrue(_sandbox.Create().TryLoad(out DatedData loaded));
            Assert.AreEqual(WHEN, loaded.When);
        }
    }
}
