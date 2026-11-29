using VContainer;
using VContainer.Unity;

namespace GDF.LocalDataStorage.Installers.VContainer
{
    /// <summary>
    /// Registers LocalDataStorage package services in a VContainer container. Fluent configuration:
    /// <c>new LocalDataStorageVContainerInstaller().WithFileBackend().Install(builder)</c>.
    /// </summary>
    public sealed class LocalDataStorageVContainerInstaller : IInstaller
    {
        private LocalDataStorageConfig _config = LocalDataStorageConfig.Default();
        private CloudSaveSyncConfig _cloudConfig = CloudSaveSyncConfig.Default();

        /// <summary>Switches the default backend to <see cref="BackendType.File"/>.</summary>
        /// <param name="subPath">Optional subfolder under <c>Application.persistentDataPath</c>; defaults to <c>saves</c>.</param>
        public LocalDataStorageVContainerInstaller WithFileBackend(string subPath = null)
        {
            _config = _config.WithFileBackend(subPath);
            return this;
        }

        /// <summary>Switches the default backend to <see cref="BackendType.PlayerPrefs"/>.</summary>
        public LocalDataStorageVContainerInstaller WithPlayerPrefsBackend()
        {
            _config = _config.WithPlayerPrefsBackend();
            return this;
        }

        /// <summary>Enables AES encryption. Changing the pass phrase in a released game makes existing saves unusable.</summary>
        /// <param name="passPhrase">Pass phrase; omit to keep the current one (default is <see cref="LocalDataStorageConfig.DEFAULT_PASS_PHRASE"/>).</param>
        public LocalDataStorageVContainerInstaller WithEncryption(string passPhrase = null)
        {
            _config = _config.WithEncryption(passPhrase);
            return this;
        }

        /// <summary>Stores new payloads unencrypted. Existing encrypted saves stay readable.</summary>
        public LocalDataStorageVContainerInstaller WithoutEncryption()
        {
            _config = _config.WithoutEncryption();
            return this;
        }

        /// <summary>Overrides the file backend root with an absolute path. Primarily for tests.</summary>
        public LocalDataStorageVContainerInstaller WithFileAbsoluteRoot(string absolutePath)
        {
            _config = _config.WithFileAbsoluteRoot(absolutePath);
            return this;
        }

        /// <summary>Replaces the config wholesale. Advanced scenarios only.</summary>
        public LocalDataStorageVContainerInstaller WithConfig(LocalDataStorageConfig config)
        {
            _config = config ?? LocalDataStorageConfig.Default();
            return this;
        }

        /// <summary>Sets the cloud upload delay and request timeout.</summary>
        /// <param name="config">Timing; <see langword="null"/> restores <see cref="CloudSaveSyncConfig.Default"/>.</param>
        public LocalDataStorageVContainerInstaller WithCloudSaveConfig(CloudSaveSyncConfig config)
        {
            _cloudConfig = config ?? CloudSaveSyncConfig.Default();
            return this;
        }

        /// <inheritdoc />
        /// <remarks>
        /// Also registers <see cref="ICloudSaveSync"/>. It syncs when the container holds an <see cref="ICloudSaveProvider"/>
        /// (and optionally an <see cref="ICloudConflictResolver"/>) registered by the game; otherwise it does nothing.
        /// </remarks>
        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_config);
            builder
                .Register<Internal.LocalDataStorage>(Lifetime.Singleton)
                .As<ILocalDataStorage>();

            CloudSaveSyncConfig cloudConfig = _cloudConfig;
            builder.Register<ICloudSaveSync>(
                resolver =>
                {
                    resolver.TryResolve(out ICloudSaveProvider provider);
                    resolver.TryResolve(out ICloudConflictResolver conflictResolver);
                    return new Internal.CloudSaveSync(resolver.Resolve<ILocalDataStorage>(), provider, conflictResolver, cloudConfig);
                },
                Lifetime.Singleton);
        }
    }
}
