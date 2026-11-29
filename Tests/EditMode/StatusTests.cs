using System.IO;
using GDF.LocalDataStorage.Internal;
using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>The status separates "no save" from "a save that cannot be used".</summary>
    public sealed class StatusTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void GetStatus_NothingStored_Missing()
        {
            Assert.AreEqual(ELocalDataStatus.Missing, _sandbox.Create().GetStatus<TestProgressData>());
        }

        [Test]
        public void GetStatus_Saved_Available()
        {
            _sandbox.Create().Save(new TestProgressData { Level = 1 });

            Assert.AreEqual(ELocalDataStatus.Available, _sandbox.Create().GetStatus<TestProgressData>());
        }

        [Test]
        public void GetStatus_OnlyDamagedCopy_Damaged()
        {
            _sandbox.Create().Save(new TestProgressData { Level = 1 });
            File.WriteAllBytes(_sandbox.PrimaryFile(), new byte[8]);

            Assert.AreEqual(ELocalDataStatus.Damaged, _sandbox.Create().GetStatus<TestProgressData>());
        }

        [Test]
        public void GetStatus_NewerSchema_Blocked()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 2, "{\"Level\":7}");

            Assert.AreEqual(ELocalDataStatus.Blocked, _sandbox.Create().GetStatus<TestProgressData>());
        }

        [Test]
        public void Save_OverNewerStorageFormat_ThrowsAndKeepsFile()
        {
            StorageKey key = StorageKey.For(typeof(TestProgressData), string.Empty);
            byte[] newer = PayloadEnvelope.Seal(key, 1, false, null, new byte[] { 1, 2, 3 }, PayloadEnvelope.CURRENT_FORMAT + 1);
            Directory.CreateDirectory(_sandbox.Root);
            string path = Path.Combine(_sandbox.Root, key.Name + ".sav");
            File.WriteAllBytes(path, newer);

            Assert.Throws<LocalDataWriteBlockedException>(() => _sandbox.Create().Save(new TestProgressData()));
            CollectionAssert.AreEqual(newer, File.ReadAllBytes(path));
        }

        [Test]
        public void ToggledEncryption_StillReadsSave([Values] bool savedEncrypted)
        {
            _sandbox.Create(encrypted: savedEncrypted).Save(new TestProgressData { Level = 6 });

            Assert.IsTrue(_sandbox.Create(encrypted: !savedEncrypted).TryLoad(out TestProgressData loaded));
            Assert.AreEqual(6, loaded.Level);
        }

        [Test]
        public void Save_WithDifferentPassPhrase_ThrowsAndKeepsFile()
        {
            _sandbox.Create().Save(new TestProgressData { Level = 6 });
            byte[] before = File.ReadAllBytes(_sandbox.PrimaryFile());

            Internal.LocalDataStorage other = new(LocalDataStorageConfig.Default()
                .WithFileBackend()
                .WithFileAbsoluteRoot(_sandbox.Root)
                .WithPlayerPrefsPrefix(_sandbox.PrefsPrefix)
                .WithEncryption("another pass phrase"));

            Assert.Throws<LocalDataWriteBlockedException>(() => other.Save(new TestProgressData()));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(_sandbox.PrimaryFile()));
        }
    }
}
