using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Saves a field or list declared as a base class with the actual subclass of each value: the JSON object gets a
    /// label property (<c>{"kind":"coin", …}</c>) and loading creates the subclass the label names. Labels are the
    /// game's own words, not class names, so renaming or moving a class keeps old saves readable. Register it with
    /// <see cref="LocalDataStorageConfig.WithConverters"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// new SubtypeJsonConverter&lt;Reward&gt;("kind").Add&lt;CoinReward&gt;("coin").Add&lt;ItemReward&gt;("item")
    /// </code>
    /// </example>
    /// <typeparam name="TBase">Declared type of the fields the converter handles; usually abstract.</typeparam>
    public sealed class SubtypeJsonConverter<TBase> : JsonConverter
        where TBase : class
    {
        // Newtonsoft picks a converter by the runtime type of a value, so this converter also matches the subclasses.
        // While it writes or reads the body of one value itself, the next CanWrite / CanRead check (made for that same
        // value) answers false once, so the body goes through the normal rules and nested values still get labels.
        [ThreadStatic]
        private static bool _bodyWrite;

        [ThreadStatic]
        private static bool _bodyRead;

        private readonly Dictionary<string, Type> _typesByLabel = new(StringComparer.Ordinal);
        private readonly Dictionary<Type, string> _labelsByType = new();

        /// <summary>Creates a converter without subclasses; add them with <see cref="Add{TSubtype}"/>.</summary>
        /// <param name="labelProperty">Name of the JSON property that holds the label.</param>
        public SubtypeJsonConverter(string labelProperty = "kind")
        {
            if (string.IsNullOrEmpty(labelProperty))
                throw new ArgumentException("The label property needs a name.", nameof(labelProperty));

            LabelProperty = labelProperty;
        }

        /// <summary>Name of the JSON property that holds the label.</summary>
        public string LabelProperty { get; }

        /// <summary>Registers a subclass under its label.</summary>
        /// <param name="label">Label written to saves; never change it once a build with it has shipped.</param>
        /// <typeparam name="TSubtype">Concrete subclass of <typeparamref name="TBase"/>.</typeparam>
        /// <returns>This converter, for chaining.</returns>
        /// <exception cref="ArgumentException">The label or the subclass is registered already, or the type is <typeparamref name="TBase"/> itself.</exception>
        public SubtypeJsonConverter<TBase> Add<TSubtype>(string label)
            where TSubtype : TBase
        {
            Type type = typeof(TSubtype);
            if (string.IsNullOrEmpty(label))
                throw new ArgumentException("A subclass needs a label.", nameof(label));

            if (type == typeof(TBase))
                throw new ArgumentException($"{typeof(TBase).Name} itself cannot be a subclass: make it abstract or add a subclass.");

            if (type.IsAbstract)
                throw new ArgumentException($"{type.Name} is abstract and is never stored.");

            if (_typesByLabel.ContainsKey(label))
                throw new ArgumentException($"The label '{label}' already names {_typesByLabel[label].Name}.", nameof(label));

            if (_labelsByType.ContainsKey(type))
                throw new ArgumentException($"{type.Name} already has the label '{_labelsByType[type]}'.");

            _typesByLabel.Add(label, type);
            _labelsByType.Add(type, label);
            return this;
        }

        /// <inheritdoc />
        public override bool CanConvert(Type objectType) => typeof(TBase).IsAssignableFrom(objectType);

        /// <inheritdoc />
        public override bool CanWrite
        {
            get
            {
                if (!_bodyWrite)
                    return true;

                _bodyWrite = false;
                return false;
            }
        }

        /// <inheritdoc />
        public override bool CanRead
        {
            get
            {
                if (!_bodyRead)
                    return true;

                _bodyRead = false;
                return false;
            }
        }

        /// <inheritdoc />
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            Type type = value.GetType();
            if (!_labelsByType.TryGetValue(type, out string label))
                throw new JsonSerializationException($"{type.Name} has no label in the {typeof(TBase).Name} converter: add it with Add<{type.Name}>(label).");

            JToken token;
            _bodyWrite = true;
            try
            {
                token = JToken.FromObject(value, serializer);
            }
            finally
            {
                _bodyWrite = false;
            }

            if (token is not JObject body)
                throw new JsonSerializationException($"{type.Name} is not written as a JSON object, so it cannot carry a label.");

            JObject labelled = new() { [LabelProperty] = label };
            foreach (JProperty property in body.Properties())
            {
                if (property.Name != LabelProperty)
                    labelled.Add(property.Name, property.Value);
            }

            labelled.WriteTo(writer);
        }

        /// <inheritdoc />
        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            JObject json = JObject.Load(reader);
            string label = json[LabelProperty]?.Type == JTokenType.String ? (string)json[LabelProperty] : null;
            if (label == null || !_typesByLabel.TryGetValue(label, out Type type))
                throw new JsonSerializationException($"Unknown {typeof(TBase).Name} label '{label ?? "<none>"}' at '{reader.Path}'.");

            json.Remove(LabelProperty);
            using JsonReader body = json.CreateReader();
            _bodyRead = true;
            try
            {
                return serializer.Deserialize(body, type);
            }
            finally
            {
                _bodyRead = false;
            }
        }
    }
}
