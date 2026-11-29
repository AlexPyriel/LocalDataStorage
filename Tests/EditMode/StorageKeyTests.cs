using System.IO;
using System.Linq;
using NUnit.Framework;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Every slot name and type maps to its own safe file.</summary>
    public sealed class StorageKeyTests
    {
        private static readonly string[] SLOTS =
        {
            "a/b", "../x", "a:b", "a\\b", "con?*<>|", new string('\u0436', 150),
        };

        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void Slot_AnyName_RoundTripsInsideRoot([ValueSource(nameof(SLOTS))] string slot)
        {
            _sandbox.Create().Save(slot, new TestProgressData { Level = 4 });

            string name = Path.GetFileName(_sandbox.PrimaryFile());
            Assert.Less(name.IndexOfAny(new[] { ':', '/', '\\', '?', '*', '<', '>', '|', '"' }), 0, name);

            ILocalDataStorage reloaded = _sandbox.Create();
            Assert.IsTrue(reloaded.TryLoad(slot, out TestProgressData loaded));
            Assert.AreEqual(4, loaded.Level);
            CollectionAssert.AreEqual(new[] { slot }, reloaded.ListSlots<TestProgressData>().ToArray());
        }

        [Test]
        public void Slots_DifferingOnlyInCase_AreIndependent()
        {
            ILocalDataStorage storage = _sandbox.Create();
            storage.Save("Slot", new TestProgressData { Level = 1 });
            storage.Save("slot", new TestProgressData { Level = 2 });

            Assert.IsTrue(_sandbox.Create().TryLoad("Slot", out TestProgressData loaded));
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public void GenericType_FileName_IgnoresAssemblyIdentity()
        {
            _sandbox.Create().Save(new GenericData<GenericItem> { Value = new GenericItem { Id = 3 } });

            StringAssert.DoesNotContain("Version=", Path.GetFileName(_sandbox.PrimaryFile()));
            Assert.IsTrue(_sandbox.Create().TryLoad(out GenericData<GenericItem> loaded));
            Assert.AreEqual(3, loaded.Value.Id);
        }

        [Test]
        public void Save_ThroughBaseTypedVariable_UsesRuntimeType()
        {
            LocalData data = new TestProgressData { Level = 3 };
            _sandbox.Create().Save(data);

            Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
            Assert.AreEqual(3, loaded.Level);
        }
    }
}
