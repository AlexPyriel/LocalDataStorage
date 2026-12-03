using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>
    /// Saves are Newtonsoft JSON of the members Unity would serialize, plus dictionaries, fields kept for a newer build
    /// and subclasses through a labelled converter. A payload that does not fit its class is blocked, never overwritten.
    /// </summary>
    public sealed class SerializationTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void FieldRules_KeepWhatUnitySerializes()
        {
            ILocalDataStorage storage = _sandbox.Create();
            FieldRulesData saved = new()
            {
                Public = 1,
                Private = 9,
                Skipped = 5,
                Tags = new List<string> { "a", "b" },
                Position = new Vector3(1f, 2f, 3f),
                Cell = new Vector2Int(4, 5),
                Area = new Rect(1f, 2f, 3f, 4f),
                Box = new Bounds(new Vector3(1f, 1f, 1f), new Vector3(2f, 4f, 6f)),
                Tint = new Color(0.25f, 0.5f, 0.75f, 1f),
                Weapon = new TestId("sword"),
                Bag = new List<TestId> { new("lamp"), new("rope") },
                When = "2026-12-03T10:00:00Z",
                Extra = 4,
            };
            saved.Counts["coin"] = 3;
            saved.ByDamage[EDamage.Garbage] = 2;

            storage.Save(saved);

            Assert.IsTrue(_sandbox.Create().TryLoad(out FieldRulesData loaded));
            Assert.AreEqual(1, loaded.Public);
            Assert.AreEqual(9, loaded.Private);
            Assert.AreEqual(0, loaded.Skipped);
            CollectionAssert.AreEqual(new[] { "a", "b" }, loaded.Tags);
            Assert.AreEqual(3, loaded.Counts["coin"]);
            Assert.AreEqual(2, loaded.ByDamage[EDamage.Garbage]);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), loaded.Position);
            Assert.AreEqual(new Vector2Int(4, 5), loaded.Cell);
            Assert.AreEqual(new Rect(1f, 2f, 3f, 4f), loaded.Area);
            Assert.AreEqual(new Bounds(new Vector3(1f, 1f, 1f), new Vector3(2f, 4f, 6f)), loaded.Box);
            Assert.AreEqual(new Color(0.25f, 0.5f, 0.75f, 1f), loaded.Tint);
            Assert.AreEqual("sword", loaded.Weapon.Value);
            Assert.AreEqual("rope", loaded.Bag[1].Value);
            Assert.AreEqual("2026-12-03T10:00:00Z", loaded.When);
            Assert.AreEqual(4, loaded.Extra);
        }

        [Test]
        public void FieldRules_WriteFieldsAndMarkedPropertiesOnly()
        {
            _sandbox.Create(encrypted: false).Save(new FieldRulesData { Private = 9, Weapon = new TestId("sword") });

            string stored = File.ReadAllText(_sandbox.PrimaryFile());

            StringAssert.Contains("\"_private\":9", stored);
            StringAssert.Contains("\"Weapon\":{\"_value\":\"sword\"}", stored);
            StringAssert.Contains("\"extra\":0", stored);
            StringAssert.DoesNotContain("Skipped", stored);
            StringAssert.DoesNotContain("Doubled", stored);
            StringAssert.DoesNotContain("normalized", stored);
        }

        [Test]
        public void ListCreatedByInitializer_IsReplaced_NotAppended()
        {
            ILocalDataStorage storage = _sandbox.Create();
            storage.Save(new FieldRulesData { Tags = new List<string>() });

            Assert.IsTrue(storage.TryLoad(out FieldRulesData loaded));
            CollectionAssert.IsEmpty(loaded.Tags);
        }

        [Test]
        public void FieldsOfANewerBuild_AreKeptOnSave()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(ForwardData), 1, "{\"Known\":1,\"Future\":\"2026-12-03T10:00:00Z\"}");
            ILocalDataStorage storage = _sandbox.Create(encrypted: false);

            Assert.IsTrue(storage.TryLoad(out ForwardData loaded));
            loaded.Known = 2;
            storage.Save(loaded);

            string stored = File.ReadAllText(_sandbox.PrimaryFile());
            StringAssert.Contains("\"Known\":2", stored);
            StringAssert.Contains("\"Future\":\"2026-12-03T10:00:00Z\"", stored);
        }

        [Test]
        public void Subclasses_RoundTripThroughTheirLabels()
        {
            ILocalDataStorage storage = _sandbox.Create(encrypted: false, converters: Rewards());
            storage.Save(new RewardsData
            {
                Main = new ItemReward { Item = "lamp" },
                Rewards = new List<Reward> { new CoinReward { Amount = 5 }, new ItemReward { Item = "rope" } },
            });

            Assert.IsTrue(_sandbox.Create(converters: Rewards()).TryLoad(out RewardsData loaded));
            Assert.AreEqual("lamp", ((ItemReward)loaded.Main).Item);
            Assert.AreEqual(5, ((CoinReward)loaded.Rewards[0]).Amount);
            Assert.AreEqual("rope", ((ItemReward)loaded.Rewards[1]).Item);
            StringAssert.Contains("{\"kind\":\"coin\",\"Amount\":5}", File.ReadAllText(_sandbox.PrimaryFile()));
        }

        [Test]
        public void UnregisteredSubclass_FailsTheSave_AndKeepsTheStoredCopy()
        {
            ILocalDataStorage storage = _sandbox.Create(converters: new SubtypeJsonConverter<Reward>().Add<CoinReward>("coin"));
            storage.Save(new RewardsData { Main = new CoinReward { Amount = 1 } });

            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => storage.Save(new RewardsData { Main = new ItemReward() }));

            Assert.IsTrue(storage.TryLoad(out RewardsData loaded));
            Assert.AreEqual(1, ((CoinReward)loaded.Main).Amount);
        }

        [Test]
        public void UnknownLabel_BlocksThePayload_UntilItIsDeleted()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(RewardsData), 1, "{\"Main\":{\"kind\":\"gem\"}}");
            ILocalDataStorage storage = _sandbox.Create(converters: Rewards());

            Assert.IsFalse(storage.TryLoad(out RewardsData _));
            Assert.AreEqual(ELocalDataStatus.Blocked, storage.GetStatus<RewardsData>());
            Assert.Throws<LocalDataWriteBlockedException>(() => storage.Save(new RewardsData()));

            storage.Delete<RewardsData>();
            storage.Save(new RewardsData { Main = new CoinReward { Amount = 2 } });
            Assert.IsTrue(storage.TryLoad(out RewardsData loaded));
            Assert.AreEqual(2, ((CoinReward)loaded.Main).Amount);
        }

        [UnityTest]
        public IEnumerator UnknownLabel_BlocksAsyncSave() => UniTask.ToCoroutine(async () =>
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(RewardsData), 1, "{\"Main\":{\"kind\":\"gem\"}}");
            ILocalDataStorage storage = _sandbox.Create(converters: Rewards());
            (bool found, RewardsData _) = await storage.TryLoadAsync<RewardsData>();
            bool refused = false;

            try
            {
                await storage.SaveAsync(new RewardsData());
            }
            catch (LocalDataWriteBlockedException)
            {
                refused = true;
            }

            Assert.IsFalse(found);
            Assert.IsTrue(refused);
        });

        [Test]
        public void PayloadThatDoesNotFitItsClass_IsBlocked_BeforeAnyLoad()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 1, "{\"Level\":\"many\"}");
            ILocalDataStorage storage = _sandbox.Create();

            Assert.AreEqual(ELocalDataStatus.Blocked, storage.GetStatus<TestProgressData>());
            Assert.Throws<LocalDataWriteBlockedException>(() => storage.Save(new TestProgressData { Level = 1 }));
            Assert.IsFalse(storage.TryLoad(out TestProgressData _));
        }

        [Test]
        public void DeleteAll_ClearsTheBlock()
        {
            TestPayloadFactory.Write(_sandbox.Root, typeof(TestProgressData), 1, "{\"Level\":\"many\"}");
            ILocalDataStorage storage = _sandbox.Create();
            Assert.IsFalse(storage.TryLoad(out TestProgressData _));

            storage.DeleteAll();
            storage.Save(new TestProgressData { Level = 3 });

            Assert.AreEqual(ELocalDataStatus.Available, storage.GetStatus<TestProgressData>());
        }

        [Test]
        public void SubtypeConverter_RejectsAmbiguousRegistrations()
        {
            SubtypeJsonConverter<Reward> converter = new SubtypeJsonConverter<Reward>().Add<CoinReward>("coin");

            Assert.Throws<ArgumentException>(() => converter.Add<ItemReward>("coin"));
            Assert.Throws<ArgumentException>(() => converter.Add<CoinReward>("gold"));
            Assert.Throws<ArgumentException>(() => converter.Add<ItemReward>(string.Empty));
            Assert.Throws<ArgumentException>(() => new SubtypeJsonConverter<Reward>(string.Empty));
            Assert.IsTrue(converter.CanConvert(typeof(Reward)));
            Assert.IsTrue(converter.CanConvert(typeof(CoinReward)));
            Assert.IsFalse(converter.CanConvert(typeof(TestId)));
        }

        [Test]
        public void SubtypeConverter_RejectsTheBaseTypeItself()
        {
            Assert.Throws<ArgumentException>(() => new SubtypeJsonConverter<TestId>().Add<TestId>("id"));
        }

        [Test]
        public void Config_WithConverters_AppendsAndRejectsNull()
        {
            SubtypeJsonConverter<Reward> first = Rewards();
            SubtypeJsonConverter<Reward> second = Rewards();

            LocalDataStorageConfig config = LocalDataStorageConfig.Default().WithConverters(first).WithConverters(second);

            CollectionAssert.AreEqual(new object[] { first, second }, config.Converters);
            CollectionAssert.IsEmpty(LocalDataStorageConfig.Default().Converters);
            Assert.Throws<ArgumentNullException>(() => LocalDataStorageConfig.Default().WithConverters(first, null));
        }

        private static SubtypeJsonConverter<Reward> Rewards() =>
            new SubtypeJsonConverter<Reward>("kind").Add<CoinReward>("coin").Add<ItemReward>("item");
    }
}
