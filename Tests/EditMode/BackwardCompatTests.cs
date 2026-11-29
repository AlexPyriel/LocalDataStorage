using NUnit.Framework;
using UnityEngine;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>
    /// Saves written before the v4 format are intentionally not read. They must not crash the game,
    /// be mistaken for current data, or block saving.
    /// </summary>
    public sealed class BackwardCompatTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void Load_V1EncryptedPayload_IsNotReadAndDoesNotBlockSaving()
        {
            string key = typeof(TestProgressData).ToString();
            string json = JsonUtility.ToJson(new TestProgressData { Level = 9, Coins = 999 });
            PlayerPrefs.SetString(_sandbox.PrefsPrefix + key, LegacyPayloadWriter.Write(json));

            try
            {
                ILocalDataStorage storage = _sandbox.Create(BackendType.PlayerPrefs);
                Assert.IsFalse(storage.TryLoad(out TestProgressData _));

                storage.Save(new TestProgressData { Level = 1 });
                Assert.IsTrue(_sandbox.Create(BackendType.PlayerPrefs).TryLoad(out TestProgressData loaded));
                Assert.AreEqual(1, loaded.Level);
            }
            finally
            {
                PlayerPrefs.DeleteKey(_sandbox.PrefsPrefix + key);
                PlayerPrefs.Save();
            }
        }
    }
}
