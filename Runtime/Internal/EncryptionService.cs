using System;
using System.Security.Cryptography;
using System.Text;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// Encrypts payload bodies with AES-256-CBC and a fresh IV per save. The key is derived once per storage
    /// instance, because derivation costs milliseconds and a save must not.
    /// </summary>
    internal sealed class EncryptionService
    {
        private const int KEY_SIZE_BYTES = 32;
        private const int DERIVATION_ITERATIONS = 1000;

        private static readonly byte[] KEY_SALT = Encoding.UTF8.GetBytes("GDF.LocalDataStorage.Key.v1");

        private readonly Lazy<byte[]> _key;

        /// <summary>Creates the service.</summary>
        /// <param name="passPhrase">Pass phrase the key is derived from.</param>
        public EncryptionService(string passPhrase)
        {
            if (string.IsNullOrEmpty(passPhrase))
                throw new ArgumentException("Pass phrase must be non-empty.", nameof(passPhrase));

            _key = new Lazy<byte[]>(() => DeriveKey(passPhrase));
        }

        /// <summary>Encrypts a body.</summary>
        /// <param name="plainBytes">Body to encrypt.</param>
        /// <param name="iv">IV generated for this body.</param>
        /// <returns>The encrypted body.</returns>
        public byte[] Encrypt(byte[] plainBytes, out byte[] iv)
        {
            using Aes cipher = CreateCipher();
            cipher.GenerateIV();
            iv = cipher.IV;

            using ICryptoTransform encryptor = cipher.CreateEncryptor();
            return encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
        }

        /// <summary>Decrypts a body.</summary>
        /// <param name="cipherBytes">Encrypted body.</param>
        /// <param name="iv">IV stored next to the body.</param>
        /// <returns>The plain body.</returns>
        public byte[] Decrypt(byte[] cipherBytes, byte[] iv)
        {
            using Aes cipher = CreateCipher();
            cipher.IV = iv;

            using ICryptoTransform decryptor = cipher.CreateDecryptor();
            return decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
        }

        private static byte[] DeriveKey(string passPhrase)
        {
            using Rfc2898DeriveBytes derive = new(passPhrase, KEY_SALT, DERIVATION_ITERATIONS);
            return derive.GetBytes(KEY_SIZE_BYTES);
        }

        private Aes CreateCipher()
        {
            Aes cipher = Aes.Create();
            cipher.Mode = CipherMode.CBC;
            cipher.Padding = PaddingMode.PKCS7;
            cipher.Key = _key.Value;
            return cipher;
        }
    }
}
