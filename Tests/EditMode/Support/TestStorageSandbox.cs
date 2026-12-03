using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine.TestTools;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>
    /// Gives one test its own save folder and PlayerPrefs namespace. No test may build a storage without it:
    /// <c>DeleteAll</c> clears both backends and would otherwise erase the saves of the host project.
    /// </summary>
    internal sealed class TestStorageSandbox : IDisposable
    {
        public TestStorageSandbox()
        {
            string id = Guid.NewGuid().ToString("N");
            Root = Path.Combine(Path.GetTempPath(), "gdf-lds-" + id);
            PrefsPrefix = "gdf-lds-test." + id + ".";
        }

        public string Root { get; }

        public string PrefsPrefix { get; }

        public ILocalDataStorage Create(BackendType backend = BackendType.File, bool encrypted = true, params JsonConverter[] converters)
        {
            // Broken payloads are logged as errors by design. Set here, not in SetUp: every test body has its own log scope.
            LogAssert.ignoreFailingMessages = true;

            LocalDataStorageConfig config = LocalDataStorageConfig.Default()
                .WithFileAbsoluteRoot(Root)
                .WithPlayerPrefsPrefix(PrefsPrefix);

            config = backend == BackendType.File ? config.WithFileBackend() : config.WithPlayerPrefsBackend();
            if (!encrypted)
                config = config.WithoutEncryption();

            if (converters.Length > 0)
                config = config.WithConverters(converters);

            return new Internal.LocalDataStorage(config);
        }

        public string PrimaryFile() => Directory.GetFiles(Root, "*.sav", SearchOption.TopDirectoryOnly).Single();

        public string BackupFile() => Directory.GetFiles(Root, "*.sav.bak", SearchOption.TopDirectoryOnly).Single();

        public string[] AllFiles() =>
            Directory.Exists(Root) ? Directory.GetFiles(Root, "*", SearchOption.AllDirectories) : Array.Empty<string>();

        public void Dispose()
        {
            new Internal.PlayerPrefsStorageBackend(PrefsPrefix).DeleteAll();

            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
