using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// On-disk record: <c>magic, format, flags, schema, type, slot, iv, body, signature</c>.
    /// The signature detects damage; it is not protection against editing, because its key ships with the package.
    /// </summary>
    /// <remarks>
    /// Every future format must keep the magic first and the signature over all preceding bytes last. That is
    /// what lets an old build tell a save of a newer build (keep it) from a damaged one (recover from backup).
    /// </remarks>
    internal sealed class PayloadEnvelope
    {
        /// <summary>Format written by this package version.</summary>
        public const byte CURRENT_FORMAT = 1;

        /// <summary>Length of the IV field; zero-filled for a plain body.</summary>
        public const int IV_SIZE_BYTES = 16;

        private const int MAGIC = 0x53464447; // "GDFS"
        private const int SIGNATURE_SIZE_BYTES = 32;
        private const int MIN_SIZE_BYTES = sizeof(int) + sizeof(byte) + SIGNATURE_SIZE_BYTES;
        private const byte FLAG_ENCRYPTED = 1;

        private static readonly byte[] SIGNATURE_KEY = Encoding.UTF8.GetBytes("GDF.LocalDataStorage.Integrity.v1");

        private PayloadEnvelope(byte format, bool encrypted, int schemaVersion, string typeName, string slot, byte[] iv, byte[] body)
        {
            Format = format;
            Encrypted = encrypted;
            SchemaVersion = schemaVersion;
            TypeName = typeName;
            Slot = slot;
            Iv = iv;
            Body = body;
        }

        /// <summary>Format of the record.</summary>
        public byte Format { get; }

        /// <summary>Whether the record was written by a newer package; only <see cref="Format"/> is meaningful then.</summary>
        public bool IsNewerFormat => Format > CURRENT_FORMAT;

        /// <summary>Whether the body is encrypted.</summary>
        public bool Encrypted { get; }

        /// <summary>Schema version of the data class that wrote the body.</summary>
        public int SchemaVersion { get; }

        /// <summary>Type identity of the stored data.</summary>
        public string TypeName { get; }

        /// <summary>Original slot name.</summary>
        public string Slot { get; }

        /// <summary>Initialization vector of the encrypted body.</summary>
        public byte[] Iv { get; }

        /// <summary>UTF-8 JSON, encrypted when <see cref="Encrypted"/> is set.</summary>
        public byte[] Body { get; }

        /// <summary>Builds a signed record.</summary>
        /// <param name="key">Owner of the record.</param>
        /// <param name="schemaVersion">Schema version of the data class.</param>
        /// <param name="encrypted">Whether <paramref name="body"/> is encrypted.</param>
        /// <param name="iv">IV of the body; ignored for a plain body.</param>
        /// <param name="body">Stored body.</param>
        /// <param name="format">Record format; tests pass a higher value to imitate a newer package.</param>
        /// <returns>The bytes to store.</returns>
        public static byte[] Seal(StorageKey key, int schemaVersion, bool encrypted, byte[] iv, byte[] body, byte format = CURRENT_FORMAT)
        {
            using MemoryStream stream = new();
            using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(MAGIC);
                writer.Write(format);
                writer.Write(encrypted ? FLAG_ENCRYPTED : (byte)0);
                writer.Write(schemaVersion);
                writer.Write(key.TypeName);
                writer.Write(key.Slot);
                writer.Write(encrypted ? iv : new byte[IV_SIZE_BYTES]);
                writer.Write(body.Length);
                writer.Write(body);
            }

            byte[] signed = stream.ToArray();
            byte[] record = new byte[signed.Length + SIGNATURE_SIZE_BYTES];
            Buffer.BlockCopy(signed, 0, record, 0, signed.Length);

            using HMACSHA256 hmac = new(SIGNATURE_KEY);
            Buffer.BlockCopy(hmac.ComputeHash(signed), 0, record, signed.Length, SIGNATURE_SIZE_BYTES);
            return record;
        }

        /// <summary>Verifies and parses a record.</summary>
        /// <param name="record">Stored bytes.</param>
        /// <param name="envelope">Parsed record when the signature is valid.</param>
        /// <returns><see langword="false"/> when the bytes are damaged or are not a record of this package.</returns>
        public static bool TryOpen(byte[] record, out PayloadEnvelope envelope)
        {
            envelope = null;
            if (record == null || record.Length < MIN_SIZE_BYTES || BitConverter.ToInt32(record, 0) != MAGIC)
                return false;

            int signedLength = record.Length - SIGNATURE_SIZE_BYTES;
            using (HMACSHA256 hmac = new(SIGNATURE_KEY))
            {
                byte[] expected = hmac.ComputeHash(record, 0, signedLength);
                ReadOnlySpan<byte> actual = new(record, signedLength, SIGNATURE_SIZE_BYTES);
                if (!CryptographicOperations.FixedTimeEquals(expected, actual))
                    return false;
            }

            using MemoryStream stream = new(record, 0, signedLength);
            using BinaryReader reader = new(stream, Encoding.UTF8);
            reader.ReadInt32();
            byte format = reader.ReadByte();
            if (format > CURRENT_FORMAT)
            {
                // The layout of a newer format is unknown; it is only known to be intact.
                envelope = new PayloadEnvelope(format, false, 0, string.Empty, string.Empty, null, null);
                return true;
            }

            try
            {
                bool encrypted = (reader.ReadByte() & FLAG_ENCRYPTED) != 0;
                int schemaVersion = reader.ReadInt32();
                string typeName = reader.ReadString();
                string slot = reader.ReadString();
                byte[] iv = reader.ReadBytes(IV_SIZE_BYTES);
                int bodyLength = reader.ReadInt32();
                if (bodyLength != stream.Length - stream.Position)
                    return false;

                envelope = new PayloadEnvelope(format, encrypted, schemaVersion, typeName, slot, iv, reader.ReadBytes(bodyLength));
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
        }
    }
}
