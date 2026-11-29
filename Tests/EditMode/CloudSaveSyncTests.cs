using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Cysharp.Threading.Tasks;
using GDF.LocalDataStorage.Internal;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Cloud saves: who wins, what travels, what happens offline, after an account change and with a newer build.</summary>
    public sealed class CloudSaveSyncTests
    {
        private static readonly DateTime START = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly List<IDisposable> _disposables = new();
        private InMemoryCloudSaveProvider _cloud;

        [SetUp]
        public void SetUp() => _cloud = new InMemoryCloudSaveProvider();

        [TearDown]
        public void TearDown()
        {
            foreach (IDisposable disposable in _disposables)
                disposable.Dispose();

            _disposables.Clear();
        }

        [UnityTest]
        public IEnumerator NoProvider_SyncIsDisabled() => UniTask.ToCoroutine(async () =>
        {
            TestStorageSandbox sandbox = Track(new TestStorageSandbox());
            CloudSaveSync sync = Track(new CloudSaveSync(sandbox.Create(), provider: null));

            Assert.IsFalse(sync.IsEnabled);
            Assert.AreEqual(ECloudSyncResult.Disabled, await sync.SyncAsync());
        });

        [UnityTest]
        public IEnumerator FirstDevice_UploadsAndSecondDeviceReceives() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(5);

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual("phone", _cloud.LastSummary.DeviceName);

            CloudDevice tablet = Device("tablet");
            Assert.AreEqual(ECloudSyncResult.Applied, await tablet.Sync.SyncAsync());
            Assert.AreEqual(5, tablet.LoadLevel());
        });

        [UnityTest]
        public IEnumerator NothingChanged_UpToDate() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();

            Assert.AreEqual(ECloudSyncResult.UpToDate, await phone.Sync.SyncAsync());
            Assert.AreEqual(1, _cloud.Uploads);
            Assert.IsFalse(phone.Sync.HasPendingUpload);
        });

        [UnityTest]
        public IEnumerator CloudChanged_LocalClean_AppliesAndKeepsOldCopyAsBackup() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            CloudDevice tablet = Device("tablet");
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            tablet.SaveLevel(7);
            await tablet.Sync.SyncAsync();

            IReadOnlyCollection<Type> applied = null;
            phone.Sync.DataApplied += types => applied = types;
            Assert.AreEqual(ECloudSyncResult.Applied, await phone.Sync.SyncAsync());

            Assert.AreEqual(7, phone.LoadLevel());
            CollectionAssert.Contains(applied, typeof(CloudProgressData));
            Assert.AreEqual(1, Directory.GetFiles(phone.Root, "*.sav.bak").Length);
        });

        [UnityTest]
        public IEnumerator BothChanged_NewerCopyWins() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            CloudDevice tablet = Device("tablet");
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            phone.Advance(TimeSpan.FromMinutes(1));
            phone.SaveLevel(2);
            tablet.Advance(TimeSpan.FromMinutes(5));
            tablet.SaveLevel(9);
            await tablet.Sync.SyncAsync();

            Assert.AreEqual(ECloudSyncResult.Applied, await phone.Sync.SyncAsync());
            Assert.AreEqual(9, phone.LoadLevel());
        });

        [UnityTest]
        public IEnumerator BothChanged_LocalNewer_UploadsLocal() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            CloudDevice tablet = Device("tablet");
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            tablet.Advance(TimeSpan.FromMinutes(1));
            tablet.SaveLevel(3);
            await tablet.Sync.SyncAsync();
            phone.Advance(TimeSpan.FromMinutes(5));
            phone.SaveLevel(8);

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual(ECloudSyncResult.Applied, await tablet.Sync.SyncAsync());
            Assert.AreEqual(8, tablet.LoadLevel());
        });

        [UnityTest]
        public IEnumerator Resolver_SeesBothCopiesAndItsChoiceWins() => UniTask.ToCoroutine(async () =>
        {
            ScriptedConflictResolver resolver = new(ECloudConflictChoice.KeepLocal);
            CloudDevice phone = Device("phone", resolver);
            CloudDevice tablet = Device("tablet");
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            phone.SaveLevel(4);
            tablet.Advance(TimeSpan.FromHours(1));
            tablet.SaveLevel(12);
            await tablet.Sync.SyncAsync();

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual(1, resolver.Calls);
            Assert.AreEqual(ECloudConflictReason.BothChanged, resolver.LastReason);
            Assert.AreEqual(4, resolver.LocalLevel);
            Assert.AreEqual(12, resolver.CloudLevel);
            Assert.AreEqual(4, phone.LoadLevel());
        });

        [UnityTest]
        public IEnumerator Offline_ChangeStaysPendingAndUploadsLater() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(3);
            _cloud.Offline = true;

            Assert.AreEqual(ECloudSyncResult.Unavailable, await phone.Sync.SyncAsync());
            Assert.IsTrue(phone.Sync.HasPendingUpload);

            phone.Restart();
            Assert.IsTrue(phone.Sync.HasPendingUpload, "The pending upload survives a restart.");

            _cloud.Offline = false;
            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.IsFalse(phone.Sync.HasPendingUpload);
        });

        [UnityTest]
        public IEnumerator NotSignedIn_Unavailable() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(3);
            _cloud.AccountId = null;

            Assert.AreEqual(ECloudSyncResult.Unavailable, await phone.Sync.SyncAsync());
            Assert.AreEqual(0, _cloud.Uploads);
        });

        [UnityTest]
        public IEnumerator SlowCloud_TimesOutAsUnavailable() => UniTask.ToCoroutine(async () =>
        {
            CloudSaveSyncConfig fast = CloudSaveSyncConfig.Default().WithUploadDelay(TimeSpan.FromHours(1)).WithRequestTimeout(TimeSpan.FromMilliseconds(100));
            CloudDevice phone = Track(new CloudDevice("phone", _cloud, START, config: fast));
            _cloud.NeverAnswers = true;

            Assert.AreEqual(ECloudSyncResult.Unavailable, await phone.Sync.SyncAsync());
        });

        [UnityTest]
        public IEnumerator AccountChanged_CloudHasAnotherPlayer_TakesCloudAndKeepsLocalAsBackup() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(20);
            await phone.Sync.SyncAsync();

            InMemoryCloudSaveProvider otherCloud = new() { AccountId = "player-2" };
            CloudDevice other = Track(new CloudDevice("other", otherCloud, START));
            other.SaveLevel(2);
            await other.Sync.SyncAsync();

            _cloud.AccountId = "player-2";
            _cloud.Stored = otherCloud.Stored;

            Assert.AreEqual(ECloudSyncResult.Applied, await phone.Sync.SyncAsync());
            Assert.AreEqual(2, phone.LoadLevel());
            Assert.AreEqual(1, Directory.GetFiles(phone.Root, "*.sav.bak").Length);
        });

        [UnityTest]
        public IEnumerator AccountChanged_EmptyCloud_UploadsLocal() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.SaveLevel(20);
            await phone.Sync.SyncAsync();

            _cloud.AccountId = "player-2";
            _cloud.Stored = null;

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual(20, phone.LoadLevel());
        });

        [UnityTest]
        public IEnumerator AccountChanged_GoesToResolver() => UniTask.ToCoroutine(async () =>
        {
            ScriptedConflictResolver resolver = new(ECloudConflictChoice.KeepLocal);
            CloudDevice phone = Device("phone", resolver);
            phone.SaveLevel(20);
            await phone.Sync.SyncAsync();
            _cloud.AccountId = "player-2";

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual(ECloudConflictReason.AccountChanged, resolver.LastReason);
        });

        [UnityTest]
        public IEnumerator ResetProgress_ReachesTheCloud() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            CloudDevice tablet = Device("tablet");
            phone.SaveLevel(6);
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            phone.Storage.DeleteAll();
            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());

            Assert.AreEqual(ECloudSyncResult.Applied, await tablet.Sync.SyncAsync());
            Assert.AreEqual(-1, tablet.LoadLevel());

            phone.Restart();
            Assert.AreEqual(ECloudSyncResult.UpToDate, await phone.Sync.SyncAsync());
            Assert.AreEqual(-1, phone.LoadLevel(), "The cloud does not bring the reset progress back.");
        });

        [UnityTest]
        public IEnumerator DataWithoutCloudSync_StaysOnTheDevice() => UniTask.ToCoroutine(async () =>
        {
            CloudDevice phone = Device("phone");
            phone.Storage.Save(new TestSettingsData());
            phone.SaveLevel(1);
            await phone.Sync.SyncAsync();

            Assert.AreEqual(ECloudBundleState.Intact, CloudBundle.Read(_cloud.Stored, out CloudBundle bundle));
            Assert.AreEqual(1, bundle.Entries.Count);
        });

        [UnityTest]
        public IEnumerator TypeListedInConfig_TravelsWithoutTheAttribute() => UniTask.ToCoroutine(async () =>
        {
            CloudSaveSyncConfig config = CloudSaveSyncConfig.Default()
                .WithUploadDelay(TimeSpan.FromHours(1))
                .WithSyncedType<TestSettingsData>();
            CloudDevice phone = Track(new CloudDevice("phone", _cloud, START, config: config));
            CloudDevice tablet = Track(new CloudDevice("tablet", _cloud, START, config: config));

            phone.Storage.Save(new TestSettingsData { Volume = 0.25f });
            await phone.Sync.SyncAsync();
            await tablet.Sync.SyncAsync();

            Assert.IsTrue(tablet.Storage.TryLoad(out TestSettingsData settings));
            Assert.AreEqual(0.25f, settings.Volume);
        });

        [UnityTest]
        public IEnumerator NewerSchemaInCloud_NeitherAppliedNorOverwritten() => UniTask.ToCoroutine(async () =>
        {
            byte[] newer = Bundle("player-1", Seal(typeof(CloudProgressData), 99, "{\"Level\":50}"));
            _cloud.Stored = newer;
            CloudDevice phone = Device("phone");
            phone.SaveLevel(1);

            Assert.AreEqual(ECloudSyncResult.NeedsGameUpdate, await phone.Sync.SyncAsync());
            Assert.AreEqual(1, phone.LoadLevel());
            Assert.AreSame(newer, _cloud.Stored);
        });

        [UnityTest]
        public IEnumerator UnknownTypeInCloud_IsCarriedThrough() => UniTask.ToCoroutine(async () =>
        {
            byte[] foreign = Seal(typeof(TestSettingsData), 1, "{}");
            CloudDevice tablet = Device("tablet");
            _cloud.Stored = Bundle("player-1", foreign);
            await tablet.Sync.SyncAsync();

            tablet.SaveLevel(2);
            Assert.AreEqual(ECloudSyncResult.Uploaded, await tablet.Sync.SyncAsync());

            CloudBundle.Read(_cloud.Stored, out CloudBundle bundle);
            Assert.AreEqual(2, bundle.Entries.Count);
            bool carried = false;
            foreach (byte[] entry in bundle.Entries)
                carried |= entry.AsSpan().SequenceEqual(foreign);

            Assert.IsTrue(carried);
        });

        [UnityTest]
        public IEnumerator DamagedCloud_IsReplacedByLocal() => UniTask.ToCoroutine(async () =>
        {
            _cloud.Stored = Encoding.UTF8.GetBytes("not a bundle");
            CloudDevice phone = Device("phone");
            phone.SaveLevel(4);

            Assert.AreEqual(ECloudSyncResult.Uploaded, await phone.Sync.SyncAsync());
            Assert.AreEqual(ECloudBundleState.Intact, CloudBundle.Read(_cloud.Stored, out _));
        });

        [UnityTest]
        public IEnumerator LocalChange_UploadsAfterTheDelay() => UniTask.ToCoroutine(async () =>
        {
            CloudSaveSyncConfig immediate = CloudSaveSyncConfig.Default().WithUploadDelay(TimeSpan.Zero);
            CloudDevice phone = Track(new CloudDevice("phone", _cloud, START, config: immediate));

            int attempts = 0;
            phone.Sync.Synced += _ => attempts++;

            phone.SaveLevel(1);
            phone.SaveLevel(2);
            phone.SaveLevel(3);

            for (int frame = 0; frame < 120 && attempts == 0; frame++)
                await UniTask.Yield();

            Assert.AreEqual(1, attempts, "A burst of saves sends one upload.");
            Assert.AreEqual(1, _cloud.Uploads);
            Assert.IsFalse(phone.Sync.HasPendingUpload);

            CloudDevice tablet = Device("tablet");
            await tablet.Sync.SyncAsync();
            Assert.AreEqual(3, tablet.LoadLevel(), "The upload carries the last of the burst.");
        });

        [Test]
        public void Bundle_RejectsTamperedBytes()
        {
            byte[] bytes = Bundle("player-1", Seal(typeof(CloudProgressData), 1, "{\"Level\":1}"));
            bytes[bytes.Length / 2] ^= 0xFF;

            Assert.AreEqual(ECloudBundleState.Damaged, CloudBundle.Read(bytes, out _));
        }

        private CloudDevice Device(string name, ICloudConflictResolver resolver = null) =>
            Track(new CloudDevice(name, _cloud, START, resolver));

        private T Track<T>(T disposable) where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }

        private static byte[] Seal(Type type, int schemaVersion, string json) =>
            PayloadEnvelope.Seal(StorageKey.For(type, string.Empty), schemaVersion, encrypted: false, iv: null, Encoding.UTF8.GetBytes(json));

        private static byte[] Bundle(string accountId, params byte[][] entries) =>
            new CloudBundle(Guid.NewGuid().ToString("N"), START, "elsewhere", accountId, entries).Write();
    }
}
