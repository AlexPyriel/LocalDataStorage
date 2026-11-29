using System;
using System.Collections.Generic;
using UnityEngine;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// <see cref="IStorageBackend"/> that stores base64-encoded blobs in <see cref="PlayerPrefs"/>. Keeps no backup,
    /// so a damaged entry cannot be recovered: use the file backend for progress.
    /// </summary>
    internal sealed class PlayerPrefsStorageBackend : IStorageBackend
    {
        private const string KEY_REGISTRY_PREFS_KEY = "LocalDataStorage.__keys";
        private const string ASIDE_SUFFIX = ".damaged";

        private readonly string _prefix;
        private readonly string _registryKey;

        /// <summary>Creates the backend over a namespaced part of PlayerPrefs.</summary>
        /// <param name="prefix">Prepended to every physical key, the registry included.</param>
        public PlayerPrefsStorageBackend(string prefix = "")
        {
            _prefix = prefix ?? string.Empty;
            _registryKey = _prefix + KEY_REGISTRY_PREFS_KEY;
        }

        public void Write(string key, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                Delete(key);
                return;
            }

            PlayerPrefs.SetString(_prefix + key, Convert.ToBase64String(bytes));
            PlayerPrefs.Save();
            RegisterKey(key);
        }

        public byte[] Read(string key)
        {
            string serialized = PlayerPrefs.GetString(_prefix + key);
            if (string.IsNullOrEmpty(serialized))
                return PlayerPrefs.HasKey(_prefix + key) ? Array.Empty<byte>() : null;

            try
            {
                return Convert.FromBase64String(serialized);
            }
            catch (FormatException)
            {
                // Present but unusable: the storage must see damage, not absence.
                return Array.Empty<byte>();
            }
        }

        /// <inheritdoc />
        public byte[] ReadBackup(string key) => null;

        /// <inheritdoc />
        public void RestoreBackup(string key)
        {
            // PlayerPrefs keeps no backup.
        }

        /// <inheritdoc />
        public void SetAside(string key)
        {
            string physicalKey = _prefix + key;
            if (!PlayerPrefs.HasKey(physicalKey))
                return;

            PlayerPrefs.SetString(physicalKey + ASIDE_SUFFIX, PlayerPrefs.GetString(physicalKey));
            PlayerPrefs.DeleteKey(physicalKey);
            PlayerPrefs.Save();
            RegisterKey(key);
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(_prefix + key + ASIDE_SUFFIX);
            PlayerPrefs.DeleteKey(_prefix + key);
            PlayerPrefs.Save();
            UnregisterKey(key);
        }

        public IEnumerable<string> EnumerateKeys()
        {
            return GetRegisteredKeys();
        }

        public void DeleteAll()
        {
            foreach (string key in GetRegisteredKeys())
            {
                PlayerPrefs.DeleteKey(_prefix + key + ASIDE_SUFFIX);
                PlayerPrefs.DeleteKey(_prefix + key);
            }

            PlayerPrefs.DeleteKey(_registryKey);
            PlayerPrefs.Save();
        }

        private void RegisterKey(string key)
        {
            HashSet<string> keys = GetRegisteredKeys();
            if (keys.Add(key))
                SaveRegisteredKeys(keys);
        }

        private void UnregisterKey(string key)
        {
            HashSet<string> keys = GetRegisteredKeys();
            if (keys.Remove(key))
                SaveRegisteredKeys(keys);
        }

        private HashSet<string> GetRegisteredKeys()
        {
            string serialized = PlayerPrefs.GetString(_registryKey);
            if (string.IsNullOrEmpty(serialized))
                return new HashSet<string>();

            KeyRegistryData registry = JsonUtility.FromJson<KeyRegistryData>(serialized);
            if (registry?.Keys == null || registry.Keys.Length == 0)
                return new HashSet<string>();

            return new HashSet<string>(registry.Keys);
        }

        private void SaveRegisteredKeys(HashSet<string> keys)
        {
            if (keys.Count == 0)
            {
                PlayerPrefs.DeleteKey(_registryKey);
                PlayerPrefs.Save();
                return;
            }

            string[] sorted = new string[keys.Count];
            keys.CopyTo(sorted);
            Array.Sort(sorted, StringComparer.Ordinal);
            PlayerPrefs.SetString(_registryKey, JsonUtility.ToJson(new KeyRegistryData { Keys = sorted }));
            PlayerPrefs.Save();
        }

        [Serializable]
        private sealed class KeyRegistryData
        {
            public string[] Keys;
        }
    }
}
