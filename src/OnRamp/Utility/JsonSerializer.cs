using OnRamp.Config;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace OnRamp.Utility
{
    /// <summary>
    /// Provides customized JSON serialization.
    /// </summary>
    public static class JsonSerializer
    {
        /// <summary>
        /// Provides the default <see cref="JsonSerializerOptions"/> including <see cref="OptInJsonTypeInfoResolver"/>.
        /// </summary>
        public static JsonSerializerOptions Options { get; } = new JsonSerializerOptions(JsonSerializerOptions.Default)
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
            WriteIndented = false,
            TypeInfoResolver = new OptInJsonTypeInfoResolver()
        };

        /// <summary>
        /// Creates serializer options that apply the replacements declared by the specified root configuration type.
        /// </summary>
        /// <param name="rootConfigType">The root configuration type.</param>
        /// <returns>The configured serializer options.</returns>
        public static JsonSerializerOptions CreateOptions(Type rootConfigType)
        {
            var options = new JsonSerializerOptions(Options);
            options.Converters.Insert(0, new ConfigTypeMapConverterFactory(ConfigTypeMap.Create(rootConfigType)));
            return options;
        }

        /// <summary>
        /// Support opt-in properties only (explicit <see cref="JsonPropertyNameAttribute"/>) where the class is marked with <see cref="CodeGenClassAttribute"/>; otherwise, all properties are included as per default behavior.
        /// </summary>
        public class OptInJsonTypeInfoResolver : DefaultJsonTypeInfoResolver
        {
            /// <inheritdoc/>
            public override JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
            {
                var jti = base.GetTypeInfo(type, options);
                if (jti.Kind == JsonTypeInfoKind.Object && jti.Type.GetCustomAttributes(typeof(CodeGenClassAttribute), true)?.Length > 0)
                {
                    var props = new List<JsonPropertyInfo>(jti.Properties);
                    jti.Properties.Clear();

                    foreach (var prop in props)
                    {
                        if (prop.IsExtensionData || (prop.AttributeProvider is not null && prop.AttributeProvider.GetCustomAttributes(typeof(JsonPropertyNameAttribute), true)?.Length > 0))
                            jti.Properties.Add(prop);
                    }
                }

                return jti;
            }
        }

        private sealed class ConfigTypeMapConverterFactory(ConfigTypeMap typeMap) : JsonConverterFactory
        {
            public override bool CanConvert(Type typeToConvert) =>
                typeof(ConfigBase).IsAssignableFrom(typeToConvert) && typeMap.HasReplacement(typeToConvert);

            public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
                (JsonConverter)(Activator.CreateInstance(typeof(ConfigTypeMapConverter<>).MakeGenericType(typeToConvert), typeMap)
                    ?? throw new InvalidOperationException($"Unable to create a converter for '{typeToConvert.FullName}'."));
        }

        private sealed class ConfigTypeMapConverter<TConfig>(ConfigTypeMap typeMap) : JsonConverter<TConfig> where TConfig : ConfigBase
        {
            public override TConfig? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                (TConfig?)System.Text.Json.JsonSerializer.Deserialize(ref reader, typeMap.Resolve(typeof(TConfig)), options);

            public override void Write(Utf8JsonWriter writer, TConfig value, JsonSerializerOptions options)
            {
                if (value == null)
                {
                    writer.WriteNullValue();
                    return;
                }

                if (value.GetType() != typeof(TConfig))
                {
                    System.Text.Json.JsonSerializer.Serialize(writer, value, value.GetType(), options);
                    return;
                }

                var unmodified = new JsonSerializerOptions(options);
                for (var i = unmodified.Converters.Count - 1; i >= 0; i--)
                {
                    if (unmodified.Converters[i] is ConfigTypeMapConverterFactory)
                        unmodified.Converters.RemoveAt(i);
                }
                System.Text.Json.JsonSerializer.Serialize(writer, value, value.GetType(), unmodified);
            }
        }

        /// <summary>
        /// Deserializes the <paramref name="json"/> <see cref="Stream"/> into the specified <paramref name="type"/>.
        /// </summary>
        /// <param name="json">The UTF8 JSON <see cref="Stream"/>.</param>
        /// <param name="type">The <see cref="Type"/>.</param>
        /// <returns>The resulting deserialized value.</returns>
        public static object? Deserialize(Stream json, Type type) => System.Text.Json.JsonSerializer.Deserialize(json, type, Options);

        /// <summary>
        /// Deserializes the <paramref name="json"/> <see cref="TextReader"/> into the specified <paramref name="type"/>.
        /// </summary>
        /// <param name="json">The UTF8 JSON <see cref="TextReader"/>.</param>
        /// <param name="type">The <see cref="Type"/>.</param>
        /// <returns>The resulting deserialized value.</returns>
        public static object? Deserialize(TextReader json, Type type) => System.Text.Json.JsonSerializer.Deserialize(json.ReadToEnd(), type, Options);

        /// <summary>
        /// Deserializes the <paramref name="json"/> <see cref="string"/> into the specified <paramref name="type"/>.
        /// </summary>
        /// <param name="json">The UTF8 JSON <see cref="string"/>.</param>
        /// <param name="type">The <see cref="Type"/>.</param>
        /// <returns>The resulting deserialized value.</returns>
        public static object? Deserialize(string json, Type type) => System.Text.Json.JsonSerializer.Deserialize(json, type, Options);
    }
}