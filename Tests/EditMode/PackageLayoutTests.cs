using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine.Scripting;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Files and annotations the package needs on platforms an EditMode run cannot exercise.</summary>
    public sealed class PackageLayoutTests
    {
        private static string PackageRoot =>
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ILocalDataStorage).Assembly).resolvedPath;

        [Test]
        public void R3Adapter_CompilesOnlyWhenR3IsInstalled()
        {
            JObject asmdef = JObject.Parse(File.ReadAllText(Path.Combine(PackageRoot, "R3", "GDF.LocalDataStorage.R3.asmdef")));

            CollectionAssert.IsNotEmpty((JArray)asmdef["defineConstraints"]);
            CollectionAssert.IsNotEmpty((JArray)asmdef["versionDefines"]);
        }

        [Test]
        public void WebGL_FlushFunction_ShipsWithPackage()
        {
            string[] libraries = Directory.GetFiles(PackageRoot, "*.jslib", SearchOption.AllDirectories);

            Assert.IsTrue(libraries.Any(path => File.ReadAllText(path).Contains("GdfLocalDataStorage_SyncFs")));
        }

        [Test]
        public void Migrations_AreAnnotatedForLinker()
        {
            Assert.IsNotEmpty(typeof(ILocalDataMigration).GetCustomAttributes(typeof(RequireImplementorsAttribute), false));
        }

        [Test]
        public void StorageConstructor_IsPreserved()
        {
            ConstructorInfo constructor = typeof(Internal.LocalDataStorage).GetConstructor(new[] { typeof(LocalDataStorageConfig) });

            Assert.IsNotEmpty(constructor.GetCustomAttributes(typeof(PreserveAttribute), false));
        }
    }
}
