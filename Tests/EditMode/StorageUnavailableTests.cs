using System;
using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>
    /// The save folder cannot be created (Android without shared storage gives an empty persistent path): the game still
    /// starts, file saves are neither read nor written this session, PlayerPrefs saves keep working.
    /// </summary>
    public sealed class StorageUnavailableTests
    {
        private TestStorageSandbox _sandbox;
        private string _blocker;

        [SetUp]
        public void SetUp()
        {
            _sandbox = new TestStorageSandbox();
            // A file where the save folder should be: creating the folder fails, as on a device without storage.
            _blocker = _sandbox.Root;
            File.WriteAllBytes(_blocker, new byte[] { 1 });
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_blocker))
                File.Delete(_blocker);

            _sandbox.Dispose();
        }

        [Test]
        public void Create_SaveFolderCannotBeCreated_StorageStarts()
        {
            Assert.DoesNotThrow(() => CreateStorage(BackendType.File));
        }

        [Test]
        public void TryLoad_SaveFolderUnavailable_NothingLoadedAndStatusBlocked()
        {
            ILocalDataStorage storage = CreateStorage(BackendType.File);

            Assert.IsFalse(storage.TryLoad(out TestProgressData _));
            Assert.AreEqual(ELocalDataStatus.Blocked, storage.GetStatus<TestProgressData>());
        }

        [Test]
        public void Save_SaveFolderUnavailable_ThrowsAndWritesNothing()
        {
            ILocalDataStorage storage = CreateStorage(BackendType.File);

            Assert.Throws<LocalDataWriteBlockedException>(() => storage.Save(new TestProgressData { Level = 3 }));
            Assert.IsTrue(File.Exists(_blocker));
        }

        [Test]
        public void ListSlots_SaveFolderUnavailable_Empty()
        {
            ILocalDataStorage storage = CreateStorage(BackendType.File);

            CollectionAssert.IsEmpty(storage.ListSlots<TestProgressData>());
        }

        [Test]
        public void Save_PlayerPrefsBackendWhileSaveFolderUnavailable_RoundTrips()
        {
            ILocalDataStorage storage = CreateStorage(BackendType.PlayerPrefs);

            storage.Save(new TestProgressData { Level = 5 });

            Assert.IsTrue(storage.TryLoad(out TestProgressData loaded));
            Assert.AreEqual(5, loaded.Level);
        }

        [Test]
        public void ResolveFileRoot_EmptyPersistentPath_NoFolder()
        {
            Assert.IsNull(Internal.LocalDataStorage.ResolveFileRoot(LocalDataStorageConfig.Default(), string.Empty));
        }

        [Test]
        public void ResolveFileRoot_PersistentPath_SavesSubfolder()
        {
            string root = Internal.LocalDataStorage.ResolveFileRoot(LocalDataStorageConfig.Default(), "/data/game");

            Assert.AreEqual(Path.Combine("/data/game", LocalDataStorageConfig.DEFAULT_FILE_SUB_PATH), root);
        }

        private ILocalDataStorage CreateStorage(BackendType backend)
        {
            LogAssert.ignoreFailingMessages = true;

            LocalDataStorageConfig config = LocalDataStorageConfig.Default()
                .WithFileAbsoluteRoot(_blocker)
                .WithPlayerPrefsPrefix(_sandbox.PrefsPrefix);

            config = backend == BackendType.File ? config.WithFileBackend() : config.WithPlayerPrefsBackend();
            return new Internal.LocalDataStorage(config);
        }
    }
}
