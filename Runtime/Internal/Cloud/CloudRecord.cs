using System;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// One sealed entry of a cloud bundle: the exact bytes the storage wrote locally, plus what its envelope says about them.
    /// <see cref="Type"/> is <see langword="null"/> when this build does not know the type; such entries are carried through
    /// unchanged so an older build never drops data a newer build added.
    /// </summary>
    internal readonly struct CloudRecord
    {
        public CloudRecord(byte[] bytes, Type type, string typeName, string slot, int schemaVersion, bool isNewerFormat)
        {
            Bytes = bytes;
            Type = type;
            TypeName = typeName;
            Slot = slot;
            SchemaVersion = schemaVersion;
            IsNewerFormat = isNewerFormat;
        }

        /// <summary>The sealed envelope, signed and possibly encrypted.</summary>
        public byte[] Bytes { get; }

        /// <summary>The data type, or <see langword="null"/> when this build does not know it.</summary>
        public Type Type { get; }

        /// <summary>Type name recorded in the envelope.</summary>
        public string TypeName { get; }

        /// <summary>Slot recorded in the envelope.</summary>
        public string Slot { get; }

        /// <summary>Schema version recorded in the envelope.</summary>
        public int SchemaVersion { get; }

        /// <summary>Whether the envelope uses a storage format newer than this package knows.</summary>
        public bool IsNewerFormat { get; }

        /// <summary>Opens a sealed entry.</summary>
        /// <param name="bytes">Envelope bytes.</param>
        /// <param name="resolveType">Maps an envelope type name to a known cloud-synced type, or returns <see langword="null"/>.</param>
        /// <param name="record">The opened entry.</param>
        /// <returns>Whether the bytes are an intact envelope.</returns>
        public static bool TryOpen(byte[] bytes, Func<string, Type> resolveType, out CloudRecord record)
        {
            record = default;
            if (!PayloadEnvelope.TryOpen(bytes, out PayloadEnvelope envelope))
                return false;

            Type type = envelope.IsNewerFormat ? null : resolveType(envelope.TypeName);
            record = new CloudRecord(bytes, type, envelope.TypeName, envelope.Slot, envelope.SchemaVersion, envelope.IsNewerFormat);
            return true;
        }
    }
}
