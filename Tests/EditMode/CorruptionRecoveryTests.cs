using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>A damaged save must never take the last good copy with it.</summary>
    public sealed class CorruptionRecoveryTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void Load_DamagedPrimary_ReturnsBackup([Values] EDamage damage)
        {
            SaveTwice();
            Damage(_sandbox.PrimaryFile(), damage);

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public void Save_WithoutLoadOverDamagedPrimary_KeepsGoodBackup([Values] EDamage damage)
        {
            SaveTwice();
            Damage(_sandbox.PrimaryFile(), damage);

            _sandbox.Create().Save(new TestProgressData { Level = 3 });
            File.Delete(_sandbox.PrimaryFile());

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public void Load_RestoreFails_StillReturnsBackup()
        {
            SaveTwice();
            string primary = _sandbox.PrimaryFile();
            File.Delete(primary);
            Directory.CreateDirectory(primary);

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public void Load_BothCopiesDamaged_AllowsNewSave()
        {
            SaveTwice();
            Damage(_sandbox.PrimaryFile(), EDamage.Truncated);
            Damage(_sandbox.BackupFile(), EDamage.Truncated);

            ILocalDataStorage storage = _sandbox.Create();
            Assert.IsFalse(storage.TryLoad(out TestProgressData _));
            storage.Save(new TestProgressData { Level = 5 });

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(5, loaded.Level);
        }

        [Test]
        public void Delete_AfterDamage_LeavesNoFiles([Values] bool deleteAll)
        {
            SaveTwice();
            Damage(_sandbox.PrimaryFile(), EDamage.Truncated);
            Damage(_sandbox.BackupFile(), EDamage.Truncated);

            ILocalDataStorage storage = _sandbox.Create();
            storage.TryLoad(out TestProgressData _);
            storage.Save(new TestProgressData { Level = 5 });

            if (deleteAll)
                storage.DeleteAll();
            else
                storage.Delete<TestProgressData>();

            CollectionAssert.IsEmpty(_sandbox.AllFiles());
        }

        [Test]
        public void ListSlots_OnlyBackupLeft_ListsSlot()
        {
            ILocalDataStorage storage = _sandbox.Create();
            storage.Save("slot", new TestProgressData { Level = 1 });
            storage.Save("slot", new TestProgressData { Level = 2 });
            File.Delete(_sandbox.PrimaryFile());

            CollectionAssert.Contains(_sandbox.Create().ListSlots<TestProgressData>().ToArray(), "slot");
        }

        [Test]
        public void Load_EditedPlainPayload_IsRejected()
        {
            _sandbox.Create(encrypted: false).Save(new TestProgressData { Level = 7 });
            string path = _sandbox.PrimaryFile();
            byte[] bytes = File.ReadAllBytes(path);
            int digit = Array.LastIndexOf(bytes, (byte)'7');
            bytes[digit] = (byte)'9';
            File.WriteAllBytes(path, bytes);

            Assert.IsFalse(_sandbox.Create(encrypted: false).TryLoad(out TestProgressData _));
        }

        private void SaveTwice()
        {
            ILocalDataStorage storage = _sandbox.Create();
            storage.Save(new TestProgressData { Level = 1 });
            storage.Save(new TestProgressData { Level = 2 });
        }

        private static void Damage(string path, EDamage damage)
        {
            byte[] bytes = File.ReadAllBytes(path);
            switch (damage)
            {
                case EDamage.Empty:
                    bytes = Array.Empty<byte>();
                    break;
                case EDamage.Truncated:
                    Array.Resize(ref bytes, 50);
                    break;
                case EDamage.Garbage:
                    bytes = Enumerable.Repeat((byte)7, 128).ToArray();
                    break;
                case EDamage.FlippedBit:
                    bytes[bytes.Length - 1] ^= 0x80;
                    break;
            }

            File.WriteAllBytes(path, bytes);
        }
    }
}
