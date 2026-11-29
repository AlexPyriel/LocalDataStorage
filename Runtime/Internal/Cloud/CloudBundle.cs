using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// The single blob a cloud provider stores: a header (bundle id, save time, device, account) and the sealed entries of
    /// every cloud-synced type. Signed as a whole, so a truncated or foreign blob is recognised and never applied.
    /// </summary>
    internal sealed class CloudBundle
    {
        public const byte CURRENT_FORMAT = 1;

        private const int MAGIC = 0x43464447; // "GDFC"
        private const int SIGNATURE_SIZE_BYTES = 32;
        private const int MIN_SIZE_BYTES = sizeof(int) + sizeof(byte) + SIGNATURE_SIZE_BYTES;

        private static readonly byte[] SIGNATURE_KEY = Encoding.UTF8.GetBytes("GDF.LocalDataStorage.CloudBundle.v1");

        public CloudBundle(string id, DateTime savedAtUtc, string deviceName, string accountId, IReadOnlyList<byte[]> entries)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            SavedAtUtc = savedAtUtc;
            DeviceName = deviceName ?? string.Empty;
            AccountId = accountId ?? string.Empty;
            Entries = entries ?? Array.Empty<byte[]>();
        }

        /// <summary>Unique id of this upload; tells "the cloud changed since our last sync" without comparing contents.</summary>
        public string Id { get; }

        /// <summary>When the uploaded data last changed on the uploading device.</summary>
        public DateTime SavedAtUtc { get; }

        /// <summary>Name of the uploading device.</summary>
        public string DeviceName { get; }

        /// <summary>Account the bundle was uploaded for.</summary>
        public string AccountId { get; }

        /// <summary>Sealed entries, each exactly as stored locally.</summary>
        public IReadOnlyList<byte[]> Entries { get; }

        public byte[] Write()
        {
            using MemoryStream stream = new();
            using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(MAGIC);
                writer.Write(CURRENT_FORMAT);
                writer.Write(Id);
                writer.Write(SavedAtUtc.Ticks);
                writer.Write(DeviceName);
                writer.Write(AccountId);
                writer.Write(Entries.Count);
                foreach (byte[] entry in Entries)
                {
                    writer.Write(entry.Length);
                    writer.Write(entry);
                }
            }

            byte[] signed = stream.ToArray();
            byte[] bundle = new byte[signed.Length + SIGNATURE_SIZE_BYTES];
            Buffer.BlockCopy(signed, 0, bundle, 0, signed.Length);

            using HMACSHA256 hmac = new(SIGNATURE_KEY);
            Buffer.BlockCopy(hmac.ComputeHash(signed), 0, bundle, signed.Length, SIGNATURE_SIZE_BYTES);
            return bundle;
        }

        public static ECloudBundleState Read(byte[] bytes, out CloudBundle bundle)
        {
            bundle = null;
            if (bytes == null || bytes.Length < MIN_SIZE_BYTES || BitConverter.ToInt32(bytes, 0) != MAGIC)
                return ECloudBundleState.Damaged;

            int signedLength = bytes.Length - SIGNATURE_SIZE_BYTES;
            using (HMACSHA256 hmac = new(SIGNATURE_KEY))
            {
                byte[] expected = hmac.ComputeHash(bytes, 0, signedLength);
                ReadOnlySpan<byte> actual = new(bytes, signedLength, SIGNATURE_SIZE_BYTES);
                if (!CryptographicOperations.FixedTimeEquals(expected, actual))
                    return ECloudBundleState.Damaged;
            }

            using MemoryStream stream = new(bytes, 0, signedLength);
            using BinaryReader reader = new(stream, Encoding.UTF8);
            reader.ReadInt32();
            byte format = reader.ReadByte();
            if (format > CURRENT_FORMAT)
                return ECloudBundleState.NewerFormat;

            try
            {
                string id = reader.ReadString();
                DateTime savedAtUtc = new(reader.ReadInt64(), DateTimeKind.Utc);
                string deviceName = reader.ReadString();
                string accountId = reader.ReadString();
                int count = reader.ReadInt32();
                if (count < 0)
                    return ECloudBundleState.Damaged;

                List<byte[]> entries = new(count);
                for (int i = 0; i < count; i++)
                {
                    int length = reader.ReadInt32();
                    if (length < 0 || length > stream.Length - stream.Position)
                        return ECloudBundleState.Damaged;

                    entries.Add(reader.ReadBytes(length));
                }

                if (stream.Position != stream.Length)
                    return ECloudBundleState.Damaged;

                bundle = new CloudBundle(id, savedAtUtc, deviceName, accountId, entries);
                return ECloudBundleState.Intact;
            }
            catch (Exception exception) when (exception is EndOfStreamException || exception is ArgumentOutOfRangeException)
            {
                return ECloudBundleState.Damaged;
            }
        }
    }
}
