using System;
using System.Collections.Generic;
using System.Reflection;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// The concrete <see cref="LocalData"/> types that travel to the cloud: those marked with <see cref="CloudSyncAttribute"/> in
    /// the loaded assemblies, plus the types the game lists in <see cref="CloudSaveSyncConfig.SyncedTypes"/>.
    /// </summary>
    internal sealed class CloudSyncTypes
    {
        private readonly Dictionary<string, Type> _byName = new(StringComparer.Ordinal);

        public CloudSyncTypes(IEnumerable<Type> extraTypes)
        {
            foreach (Type type in extraTypes ?? Array.Empty<Type>())
            {
                if (type != null && !type.IsAbstract && typeof(LocalData).IsAssignableFrom(type))
                    _byName[type.ToString()] = type;
            }

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                }

                foreach (Type type in types)
                {
                    if (type == null || type.IsAbstract || !typeof(LocalData).IsAssignableFrom(type))
                        continue;

                    if (type.IsDefined(typeof(CloudSyncAttribute), inherit: false))
                        _byName[type.ToString()] = type;
                }
            }
        }

        /// <summary>Every cloud-synced type.</summary>
        public IReadOnlyCollection<Type> All => _byName.Values;

        /// <summary>Whether the type travels to the cloud.</summary>
        public bool Contains(Type type) => type != null && _byName.ContainsKey(type.ToString()) && _byName[type.ToString()] == type;

        /// <summary>Maps an envelope type name to a cloud-synced type.</summary>
        /// <returns>The type, or <see langword="null"/> when this build has no cloud-synced type of that name.</returns>
        public Type Resolve(string typeName) =>
            typeName != null && _byName.TryGetValue(typeName, out Type type) ? type : null;
    }
}
