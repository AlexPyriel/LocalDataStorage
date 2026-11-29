using System;
using System.Security.Cryptography;
using System.Text;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Produces a payload exactly as com.gdf.local-data-storage v1.0.0 stored it in PlayerPrefs.</summary>
    internal static class LegacyPayloadWriter
    {
        public static string Write(string json)
        {
            byte[] salt = new byte[32];
            byte[] iv = new byte[32];
            using Rfc2898DeriveBytes derive = new("LocalDataStorage", salt, 1000);
            using RijndaelManaged cipher = new() { BlockSize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
            using ICryptoTransform encryptor = cipher.CreateEncryptor(derive.GetBytes(32), iv);

            byte[] plain = Encoding.UTF8.GetBytes(json);
            byte[] body = encryptor.TransformFinalBlock(plain, 0, plain.Length);
            byte[] stored = new byte[salt.Length + iv.Length + body.Length];
            Buffer.BlockCopy(body, 0, stored, salt.Length + iv.Length, body.Length);
            return Convert.ToBase64String(stored);
        }
    }
}
