using System;
using System.IO;
using System.Text;
using GDF.LocalDataStorage.Internal;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Writes a save exactly as a build with the given schema version would. The only test code that knows the on-disk format.</summary>
    internal static class TestPayloadFactory
    {
        public static string Write(string root, Type type, int schemaVersion, string json)
        {
            StorageKey key = StorageKey.For(type, string.Empty);
            byte[] body = new EncryptionService(LocalDataStorageConfig.DEFAULT_PASS_PHRASE).Encrypt(Encoding.UTF8.GetBytes(json), out byte[] iv);
            byte[] stored = PayloadEnvelope.Seal(key, schemaVersion, encrypted: true, iv, body);
            string path = Path.Combine(root, key.Name + ".sav");
            Directory.CreateDirectory(root);
            File.WriteAllBytes(path, stored);
            return path;
        }
    }
}
