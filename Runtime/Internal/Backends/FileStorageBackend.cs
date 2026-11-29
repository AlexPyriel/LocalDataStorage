using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// File-based storage backend. One file per key under
    /// <c>Application.persistentDataPath/&lt;subPath&gt;/&lt;key&gt;.sav</c>. A write goes to <c>.sav.tmp</c> and is flushed
    /// to disk, the current <c>.sav</c> becomes <c>.sav.bak</c>, then <c>.sav.tmp</c> becomes <c>.sav</c>: a crash
    /// between any two steps leaves a readable copy. A damaged entry is moved to <c>.sav.damaged</c>. On WebGL the
    /// IndexedDB-backed file system is flushed after every change.
    /// </summary>
    internal sealed class FileStorageBackend : IStorageBackend
    {
        private const string SAVE_EXTENSION = ".sav";
        private const string TEMP_EXTENSION = ".sav.tmp";
        private const string BACKUP_EXTENSION = ".sav.bak";
        private const string ASIDE_EXTENSION = ".sav.damaged";

        private readonly string _rootDirectory;

        /// <summary>
        /// Creates the backend and its folder. A missing root (the platform gave no persistent data path) or a folder
        /// that cannot be created leaves the backend unavailable for the session instead of throwing: reads and
        /// writes then throw <see cref="IOException"/>, which the storage reports as unreadable right now.
        /// </summary>
        /// <param name="rootDirectory">Save folder, or <see langword="null"/> when the platform gave none.</param>
        public FileStorageBackend(string rootDirectory)
        {
            _rootDirectory = rootDirectory;

            if (string.IsNullOrEmpty(rootDirectory))
            {
                UnavailableReason = "the platform gave no persistent data path";
                return;
            }

            try
            {
                Directory.CreateDirectory(_rootDirectory);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException)
            {
                UnavailableReason = $"the save folder '{rootDirectory}' cannot be created ({exception.Message})";
            }
        }

        /// <summary>Why file saves are unavailable this session, or <see langword="null"/> when they work.</summary>
        internal string UnavailableReason { get; }

        /// <summary>Resolves the primary save path for the given key (public for tests).</summary>
        internal string PathFor(string key) => Path.Combine(_rootDirectory, key + SAVE_EXTENSION);

        /// <summary>Resolves the backup path for the given key (public for tests).</summary>
        internal string BackupPathFor(string key) => Path.Combine(_rootDirectory, key + BACKUP_EXTENSION);

        public void Write(string key, byte[] bytes)
        {
            ThrowIfUnavailable();

            if (bytes == null || bytes.Length == 0)
            {
                Delete(key);
                return;
            }

            string finalPath = PathFor(key);
            string tempPath = TempPathFor(key);
            string backupPath = BackupPathFor(key);

            WriteThrough(tempPath, bytes);

            // Promote current to backup before overwriting.
            if (File.Exists(finalPath))
            {
                if (File.Exists(backupPath))
                    File.Delete(backupPath);

                File.Move(finalPath, backupPath);
            }

            // Atomic rename.
            File.Move(tempPath, finalPath);

            FlushWebGL();
        }

        /// <inheritdoc />
        public byte[] Read(string key)
        {
            ThrowIfUnavailable();
            return ReadIfExists(PathFor(key));
        }

        /// <inheritdoc />
        public byte[] ReadBackup(string key)
        {
            ThrowIfUnavailable();
            return ReadIfExists(BackupPathFor(key));
        }

        /// <inheritdoc />
        public void RestoreBackup(string key)
        {
            ThrowIfUnavailable();

            byte[] backup = ReadBackup(key);
            if (backup == null)
                return;

            string finalPath = PathFor(key);
            string tempPath = TempPathFor(key);

            WriteThrough(tempPath, backup);
            if (File.Exists(finalPath))
                File.Delete(finalPath);

            File.Move(tempPath, finalPath);
            FlushWebGL();
        }

        /// <inheritdoc />
        public void SetAside(string key)
        {
            ThrowIfUnavailable();

            string source = PathFor(key);
            if (!File.Exists(source))
                source = BackupPathFor(key);
            if (!File.Exists(source))
                return;

            string asidePath = AsidePathFor(key);
            if (File.Exists(asidePath))
                File.Delete(asidePath);

            File.Move(source, asidePath);
            FlushWebGL();
        }

        /// <inheritdoc />
        public void Delete(string key)
        {
            ThrowIfUnavailable();

            // The primary goes last: a delete stopped halfway must not roll the player back to the backup.
            DeleteIfExists(TempPathFor(key));
            DeleteIfExists(AsidePathFor(key));
            DeleteIfExists(BackupPathFor(key));
            DeleteIfExists(PathFor(key));

            FlushWebGL();
        }

        /// <inheritdoc />
        public IEnumerable<string> EnumerateKeys()
        {
            HashSet<string> keys = new(StringComparer.Ordinal);
            if (UnavailableReason != null || !Directory.Exists(_rootDirectory))
                return keys;

            foreach (string path in Directory.EnumerateFiles(_rootDirectory, "*", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(path);
                if (name.EndsWith(SAVE_EXTENSION, StringComparison.Ordinal))
                    keys.Add(name.Substring(0, name.Length - SAVE_EXTENSION.Length));
                else if (name.EndsWith(BACKUP_EXTENSION, StringComparison.Ordinal))
                    keys.Add(name.Substring(0, name.Length - BACKUP_EXTENSION.Length));
            }

            return keys;
        }

        /// <inheritdoc />
        public void DeleteAll()
        {
            ThrowIfUnavailable();

            if (!Directory.Exists(_rootDirectory))
                return;

            foreach (string path in Directory.EnumerateFiles(_rootDirectory, "*.sav*", SearchOption.TopDirectoryOnly))
            {
                try { File.Delete(path); }
                catch (Exception exception) { Debug.LogWarning($"[LocalDataStorage] Failed to delete '{path}': {exception.Message}"); }
            }

            FlushWebGL();
        }

        private void ThrowIfUnavailable()
        {
            if (UnavailableReason != null)
                throw new IOException($"File saves are unavailable this session: {UnavailableReason}.");
        }

        private string TempPathFor(string key) => Path.Combine(_rootDirectory, key + TEMP_EXTENSION);

        private string AsidePathFor(string key) => Path.Combine(_rootDirectory, key + ASIDE_EXTENSION);

        private static byte[] ReadIfExists(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        private static void WriteThrough(string path, byte[] bytes)
        {
            using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);

            // Without this a power loss can leave a renamed file with no content.
            stream.Flush(flushToDisk: true);
        }

        private static void FlushWebGL()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Flush IDBFS so file writes survive tab close. Unity's SyncFs calls Emscripten FS.syncfs(false, cb).
            WebGLHelper.FlushIdbfs();
#endif
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    internal static class WebGLHelper
    {
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void GdfLocalDataStorage_SyncFs();

        public static void FlushIdbfs() => GdfLocalDataStorage_SyncFs();
    }
#endif
}
