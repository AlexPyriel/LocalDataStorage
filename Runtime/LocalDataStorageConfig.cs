using System;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Immutable configuration passed to <see cref="Internal.LocalDataStorage"/>. Built through the
    /// fluent methods on the DI installers so hosts can declare backend, encryption and file-root
    /// policy in one place.
    /// </summary>
    public sealed class LocalDataStorageConfig
    {
        /// <summary>Pass phrase every game uses by default. A save is not secret either way: the phrase ships inside every build.</summary>
        public const string DEFAULT_PASS_PHRASE = "LocalDataStorage";

        /// <summary>Default subfolder under <c>Application.persistentDataPath</c> used by <see cref="BackendType.File"/>.</summary>
        public const string DEFAULT_FILE_SUB_PATH = "saves";

        /// <summary>Backend used for types without a <see cref="StorageAttribute"/> override.</summary>
        public BackendType DefaultBackend { get; }

        /// <summary>Whether new payloads are encrypted. Saves written either way stay readable, so the switch can be flipped.</summary>
        public bool EncryptionEnabled { get; }

        /// <summary>Pass phrase used for AES-256 derivation. Changing it in a released game makes every existing save <see cref="ELocalDataStatus.Blocked"/>.</summary>
        public string PassPhrase { get; }

        /// <summary>Subfolder (relative to <c>Application.persistentDataPath</c>) or absolute path used by the file backend.</summary>
        public string FileSubPath { get; }

        /// <summary>When set, overrides <see cref="FileSubPath"/> with an absolute directory. Primarily for tests.</summary>
        public string FileAbsoluteRoot { get; }

        /// <summary>Namespace of every PlayerPrefs key. Empty outside tests, which must never touch the project's own prefs.</summary>
        internal string PlayerPrefsPrefix { get; }

        private LocalDataStorageConfig(
            BackendType defaultBackend,
            bool encryptionEnabled,
            string passPhrase,
            string fileSubPath,
            string fileAbsoluteRoot,
            string playerPrefsPrefix)
        {
            DefaultBackend = defaultBackend;
            EncryptionEnabled = encryptionEnabled;
            PassPhrase = passPhrase ?? DEFAULT_PASS_PHRASE;
            FileSubPath = fileSubPath ?? DEFAULT_FILE_SUB_PATH;
            FileAbsoluteRoot = fileAbsoluteRoot;
            PlayerPrefsPrefix = playerPrefsPrefix ?? string.Empty;
        }

        /// <summary>Defaults: PlayerPrefs backend, encryption with <see cref="DEFAULT_PASS_PHRASE"/>.</summary>
        public static LocalDataStorageConfig Default() => new(
            defaultBackend: BackendType.PlayerPrefs,
            encryptionEnabled: true,
            passPhrase: DEFAULT_PASS_PHRASE,
            fileSubPath: DEFAULT_FILE_SUB_PATH,
            fileAbsoluteRoot: null,
            playerPrefsPrefix: null);

        /// <summary>Returns a copy with <see cref="DefaultBackend"/> set to <see cref="BackendType.PlayerPrefs"/>.</summary>
        public LocalDataStorageConfig WithPlayerPrefsBackend() =>
            new(BackendType.PlayerPrefs, EncryptionEnabled, PassPhrase, FileSubPath, FileAbsoluteRoot, PlayerPrefsPrefix);

        /// <summary>Returns a copy with <see cref="DefaultBackend"/> set to <see cref="BackendType.File"/> and the given <paramref name="subPath"/>.</summary>
        /// <param name="subPath">Subfolder under <c>Application.persistentDataPath</c>; defaults to <c>saves</c>. Pass <see langword="null"/> to keep the current value.</param>
        public LocalDataStorageConfig WithFileBackend(string subPath = null) =>
            new(BackendType.File, EncryptionEnabled, PassPhrase, subPath ?? FileSubPath, FileAbsoluteRoot, PlayerPrefsPrefix);

        /// <summary>Returns a copy with encryption enabled. Keep the default pass phrase unless no build of the game has shipped yet.</summary>
        /// <param name="passPhrase">Optional pass phrase override. Pass <see langword="null"/> to keep the current value.</param>
        public LocalDataStorageConfig WithEncryption(string passPhrase = null) =>
            new(DefaultBackend, encryptionEnabled: true, passPhrase ?? PassPhrase, FileSubPath, FileAbsoluteRoot, PlayerPrefsPrefix);

        /// <summary>Returns a copy that stores new payloads unencrypted. Existing encrypted saves stay readable.</summary>
        public LocalDataStorageConfig WithoutEncryption() =>
            new(DefaultBackend, encryptionEnabled: false, PassPhrase, FileSubPath, FileAbsoluteRoot, PlayerPrefsPrefix);

        /// <summary>Returns a copy with an absolute file root (bypasses <c>persistentDataPath</c>). Used by tests.</summary>
        public LocalDataStorageConfig WithFileAbsoluteRoot(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath))
                throw new ArgumentException("Absolute path must be non-empty.", nameof(absolutePath));

            return new(DefaultBackend, EncryptionEnabled, PassPhrase, FileSubPath, absolutePath, PlayerPrefsPrefix);
        }

        /// <summary>Moves every PlayerPrefs key, the key registry included, under a prefix. For the package tests only.</summary>
        /// <param name="prefix">Namespace unique to one test.</param>
        /// <returns>A copy of the config that uses the prefix.</returns>
        internal LocalDataStorageConfig WithPlayerPrefsPrefix(string prefix) =>
            new(DefaultBackend, EncryptionEnabled, PassPhrase, FileSubPath, FileAbsoluteRoot, prefix);
    }
}
