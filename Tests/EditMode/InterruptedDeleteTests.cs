using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>A delete that stops halfway must not bring the deleted save back from its backup.</summary>
    public sealed class InterruptedDeleteTests
    {
        private TestStorageSandbox _sandbox;

        [SetUp]
        public void SetUp() => _sandbox = new TestStorageSandbox();

        [TearDown]
        public void TearDown() => _sandbox.Dispose();

        [Test]
        public void Delete_BackupCannotBeRemoved_KeepsPrimary()
        {
            // Only macOS can make a file undeletable inside a writable folder without elevated rights.
            Assume.That(Application.platform, Is.EqualTo(RuntimePlatform.OSXEditor));

            ILocalDataStorage storage = _sandbox.Create();
            storage.Save(new TestProgressData { Level = 1 });
            storage.Save(new TestProgressData { Level = 2 });
            string backup = _sandbox.BackupFile();

            SetImmutable(backup, true);
            try
            {
                Assert.Catch(() => storage.Delete<TestProgressData>());

                Assert.IsTrue(_sandbox.Create().TryLoad(out TestProgressData loaded));
                Assert.AreEqual(2, loaded.Level, "An interrupted delete rolled the player back to the backup.");
            }
            finally
            {
                // Copying the backup copies the flag too, so clear it on everything in the sandbox.
                foreach (string path in _sandbox.AllFiles())
                    SetImmutable(path, false);
            }
        }

        private static void SetImmutable(string path, bool immutable)
        {
            if (!File.Exists(path))
                return;

            ProcessStartInfo info = new("/usr/bin/chflags", $"{(immutable ? "uchg" : "nouchg")} \"{path}\"")
            {
                UseShellExecute = false,
            };

            using (Process process = Process.Start(info))
            {
                process.WaitForExit();
            }
        }
    }
}
