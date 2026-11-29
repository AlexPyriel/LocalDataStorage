using System;
using System.Security.Cryptography;
using System.Text;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// Maps a type and slot to a short name that is safe on every file system. Any slot text is accepted,
    /// names differing only in case stay apart, and the readable type name is kept for debugging.
    /// </summary>
    internal readonly struct StorageKey
    {
        private const int MAX_READABLE_NAME_LENGTH = 40;
        private const int HASH_BYTES = 8;
        private const string SEPARATOR = "-";

        private StorageKey(string name, string typeName, string slot)
        {
            Name = name;
            TypeName = typeName;
            Slot = slot;
        }

        /// <summary>Physical key used by the backends.</summary>
        public string Name { get; }

        /// <summary>Type identity stored inside the payload.</summary>
        public string TypeName { get; }

        /// <summary>Original slot text stored inside the payload.</summary>
        public string Slot { get; }

        /// <summary>Builds the key of a type and slot.</summary>
        /// <param name="type">Payload type.</param>
        /// <param name="slot">Slot name; <see langword="null"/> is the default slot.</param>
        /// <returns>The storage key.</returns>
        public static StorageKey For(Type type, string slot)
        {
            string safeSlot = slot ?? string.Empty;
            return new StorageKey(PrefixOf(type) + Hash(safeSlot), type.ToString(), safeSlot);
        }

        /// <summary>Returns the part of the physical key shared by every slot of a type.</summary>
        /// <param name="type">Payload type.</param>
        /// <returns>The key prefix.</returns>
        public static string PrefixOf(Type type)
        {
            // ToString, not FullName: FullName of a generic type embeds the assembly and version of its arguments.
            return ReadableName(type.Name) + SEPARATOR + Hash(type.ToString()) + SEPARATOR;
        }

        private static string ReadableName(string name)
        {
            int length = Math.Min(name.Length, MAX_READABLE_NAME_LENGTH);
            StringBuilder builder = new(length);
            for (int i = 0; i < length; i++)
            {
                char symbol = name[i];
                bool safe = symbol is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';
                builder.Append(safe ? symbol : '_');
            }

            return builder.ToString();
        }

        private static string Hash(string value)
        {
            using SHA256 sha = SHA256.Create();
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(value));

            StringBuilder builder = new(HASH_BYTES * 2);
            for (int i = 0; i < HASH_BYTES; i++)
                builder.Append(digest[i].ToString("x2"));

            return builder.ToString();
        }
    }
}
