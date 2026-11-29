using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Async calls keep call order, snapshot on the caller and work on both backends.</summary>
    public sealed class AsyncOperationsTests
    {
        private const int OVERLAPPING_CALLS = 100;

        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [UnityTest]
        public IEnumerator PlayerPrefs_EveryAsyncMethod_Works() =>
            UniTask.ToCoroutine(() => EveryMethod(BackendType.PlayerPrefs));

        [UnityTest]
        public IEnumerator File_EveryAsyncMethod_Works() =>
            UniTask.ToCoroutine(() => EveryMethod(BackendType.File));

        [UnityTest]
        public IEnumerator OverlappingSaves_LastCallWins() => UniTask.ToCoroutine(async () =>
        {
            ILocalDataStorage storage = _sandbox.Create();
            List<UniTask> saves = new();
            for (int i = 1; i <= OVERLAPPING_CALLS; i++)
                saves.Add(storage.SaveAsync(new TestProgressData { Level = i }));

            await UniTask.WhenAll(saves);

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(OVERLAPPING_CALLS, loaded.Level);
        });

        [UnityTest]
        public IEnumerator SaveAsync_SnapshotsWhenCalled() => UniTask.ToCoroutine(async () =>
        {
            ILocalDataStorage storage = _sandbox.Create();
            List<UniTask> saves = new();
            for (int i = 0; i < OVERLAPPING_CALLS; i++)
            {
                TestProgressData data = new() { Level = 1 };
                saves.Add(storage.SaveAsync("slot" + i, data));
                data.Level = 99;
            }

            await UniTask.WhenAll(saves);

            ILocalDataStorage reloaded = _sandbox.Create();
            for (int i = 0; i < OVERLAPPING_CALLS; i++)
            {
                Assert.IsTrue(reloaded.TryLoad("slot" + i, out TestProgressData loaded));
                Assert.AreEqual(1, loaded.Level);
            }
        });

        [UnityTest]
        public IEnumerator SaveThenDelete_Async_LeavesNothing() => UniTask.ToCoroutine(async () =>
        {
            ILocalDataStorage storage = _sandbox.Create();
            List<UniTask> calls = new();
            for (int i = 0; i < OVERLAPPING_CALLS; i++)
            {
                calls.Add(storage.SaveAsync("slot" + i, new TestProgressData { Level = i }));
                calls.Add(storage.DeleteAsync<TestProgressData>("slot" + i));
            }

            await UniTask.WhenAll(calls);

            CollectionAssert.IsEmpty(_sandbox.Create().ListSlots<TestProgressData>().ToArray());
        });

        [UnityTest]
        public IEnumerator SyncSave_AfterPendingAsyncSaves_Wins() => UniTask.ToCoroutine(async () =>
        {
            ILocalDataStorage storage = _sandbox.Create();
            List<UniTask> saves = new();
            for (int i = 1; i <= OVERLAPPING_CALLS; i++)
                saves.Add(storage.SaveAsync(new TestProgressData { Level = i }));

            storage.Save(new TestProgressData { Level = -1 });
            await UniTask.WhenAll(saves);

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(-1, loaded.Level);
        });

        [UnityTest]
        public IEnumerator Events_AsyncCalls_FireOnMainThread() => UniTask.ToCoroutine(async () =>
        {
            ILocalDataStorage storage = _sandbox.Create();
            int mainThread = Thread.CurrentThread.ManagedThreadId;
            int savedOn = 0;
            int deletedOn = 0;
            storage.DataSaved += _ => savedOn = Thread.CurrentThread.ManagedThreadId;
            storage.DataDeleted += _ => deletedOn = Thread.CurrentThread.ManagedThreadId;

            await storage.SaveAsync(new TestProgressData { Level = 1 });
            await storage.DeleteAsync<TestProgressData>();

            Assert.AreEqual(mainThread, savedOn, "DataSaved");
            Assert.AreEqual(mainThread, deletedOn, "DataDeleted");
        });

        private async UniTask EveryMethod(BackendType backend)
        {
            ILocalDataStorage storage = _sandbox.Create(backend);
            await storage.SaveAsync(new TestProgressData { Level = 3 });

            (bool found, TestProgressData data) = await _sandbox.Create(backend).TryLoadAsync<TestProgressData>();
            Assert.IsTrue(found);
            Assert.AreEqual(3, data.Level);

            await storage.DeleteAsync<TestProgressData>();
            Assert.IsFalse(_sandbox.Create(backend).TryLoad(out TestProgressData _));

            await storage.SaveAsync(new TestProgressData { Level = 4 });
            await storage.DeleteAllAsync();
            Assert.IsFalse(_sandbox.Create(backend).TryLoad(out TestProgressData _));
        }
    }
}
