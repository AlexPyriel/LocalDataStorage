using System;
using NUnit.Framework;
using UnityEngine;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>The suite must never erase the PlayerPrefs or files of the project that runs it.</summary>
    public sealed class TestIsolationTests
    {
        [Test]
        public void SandboxDeleteAll_LeavesForeignPrefsIntact()
        {
            string sentinel = "gdf-lds-sentinel." + Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(sentinel, "keep");

            try
            {
                using (TestStorageSandbox sandbox = new())
                {
                    ILocalDataStorage storage = sandbox.Create(BackendType.PlayerPrefs);
                    storage.Save(new TestProgressData { Level = 1 });
                    storage.DeleteAll();
                }

                Assert.AreEqual("keep", PlayerPrefs.GetString(sentinel));
            }
            finally
            {
                PlayerPrefs.DeleteKey(sentinel);
                PlayerPrefs.Save();
            }
        }
    }
}
