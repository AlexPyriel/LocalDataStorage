using System.Collections.Generic;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Low-level key-value storage backend. Operates on raw byte blobs and does not judge them: validation,
    /// encryption, JSON serialization and migration happen in <see cref="ILocalDataStorage"/>, which also decides
    /// when the backup is used and when a damaged entry is set aside.
    /// </summary>
    public interface IStorageBackend
    {
        /// <summary>
        /// Writes raw bytes under the key. An existing entry becomes the backup, so the caller sets a damaged entry
        /// aside first. On failure the previous value stays readable.
        /// </summary>
        /// <param name="key">Opaque storage key (produced by the storage from type + slot).</param>
        /// <param name="bytes">Raw payload. Length-0 or null is treated as a delete.</param>
        public void Write(string key, byte[] bytes);

        /// <summary>Reads the current entry.</summary>
        /// <param name="key">Opaque storage key.</param>
        /// <returns>Stored bytes, or <see langword="null"/> when there is no entry.</returns>
        public byte[] Read(string key);

        /// <summary>Reads the previous entry.</summary>
        /// <param name="key">Opaque storage key.</param>
        /// <returns>Backup bytes, or <see langword="null"/> when there is no backup.</returns>
        public byte[] ReadBackup(string key);

        /// <summary>Makes the backup the current entry again while keeping the backup itself.</summary>
        /// <param name="key">Opaque storage key.</param>
        public void RestoreBackup(string key);

        /// <summary>
        /// Moves a damaged entry out of the way, keeping one copy for diagnostics. Takes the backup when there is
        /// no current entry.
        /// </summary>
        /// <param name="key">Opaque storage key.</param>
        public void SetAside(string key);

        /// <summary>Removes the entry, its backup and its set-aside copy. The current entry goes last.</summary>
        /// <param name="key">Opaque storage key.</param>
        public void Delete(string key);

        /// <summary>Returns every key that has a current or backup entry.</summary>
        /// <returns>The stored keys.</returns>
        public IEnumerable<string> EnumerateKeys();

        /// <summary>Removes every entry stored by this backend. May be destructive — only clears what this backend owns.</summary>
        public void DeleteAll();
    }
}
