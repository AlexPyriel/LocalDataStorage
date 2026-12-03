using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEngine;

namespace GDF.LocalDataStorage.Internal
{
    /// <summary>
    /// Picks the members of a save the way Unity serialization does: public fields and <see cref="SerializeField"/>
    /// fields, without <see cref="NonSerializedAttribute"/> or readonly ones; properties only with
    /// <see cref="JsonPropertyAttribute"/>. A Unity struct whose data sits in private fields (<c>Vector2Int</c>,
    /// <c>Rect</c>, <c>Bounds</c>, <c>LayerMask</c>) is written through those fields. Newtonsoft's own rules would drop
    /// private <see cref="SerializeField"/> fields and fail on <c>Vector3.normalized</c>.
    /// </summary>
    internal sealed class UnityFieldsContractResolver : DefaultContractResolver
    {
        private const BindingFlags INSTANCE_FIELDS =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>Shared instance; Newtonsoft caches contracts per resolver and the cache is thread-safe.</summary>
        public static readonly UnityFieldsContractResolver Instance = new();

        protected override List<MemberInfo> GetSerializableMembers(Type objectType)
        {
            List<MemberInfo> members = new();
            bool unityStructWithoutPublicFields = IsUnityStructWithoutPublicFields(objectType);

            for (Type type = objectType; type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(INSTANCE_FIELDS))
                {
                    if (IsSaved(field, unityStructWithoutPublicFields))
                        members.Add(field);
                }
            }

            foreach (PropertyInfo property in objectType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (property.IsDefined(typeof(JsonPropertyAttribute), true))
                    members.Add(property);
            }

            return members;
        }

        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            JsonProperty property = base.CreateProperty(member, memberSerialization);
            if (member is FieldInfo)
            {
                property.Readable = true;
                property.Writable = true;
            }

            return property;
        }

        private static bool IsSaved(FieldInfo field, bool unityStructWithoutPublicFields)
        {
            if (field.IsNotSerialized || field.IsDefined(typeof(JsonIgnoreAttribute), false))
                return false;

            if (field.IsDefined(typeof(JsonPropertyAttribute), false) || field.IsDefined(typeof(SerializeField), false))
                return true;

            if (field.IsInitOnly)
                return false;

            return field.IsPublic || unityStructWithoutPublicFields;
        }

        private static bool IsUnityStructWithoutPublicFields(Type type)
        {
            if (!type.IsValueType || type.Namespace == null || !type.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal))
                return false;

            return type.GetFields(BindingFlags.Instance | BindingFlags.Public).Length == 0;
        }
    }
}
