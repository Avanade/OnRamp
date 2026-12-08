// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using OnRamp.Config;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OnRamp.Utility
{
    /// <summary>
    /// Represents a <c>JsonSchema</c> <see cref="Generate{T}(Stream, string?)">generator</see>.
    /// </summary>
    /// <remarks>See <see href="https://json-schema.org/"/> and <see href="https://www.schemastore.org/json/"/>. Traverses configuration objects, collections and maps once per type, including cycles. Child references use draft-04-compatible <c>allOf</c> wrappers. Explicit scalar declarations, <see cref="System.ComponentModel.DefaultValueAttribute"/>, and <see cref="CodeGenOverridePropertyAttribute"/> affect generated references only; no configuration instances are constructed or prepared.</remarks>
    public static class JsonSchemaGenerator
    {
        /// <summary>
        /// Generates a <c>JsonSchema</c> from the <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The root <see cref="Type"/> to derive the schema from.</typeparam>
        /// <param name="path">The file to be opened for writing.</param>
        /// <param name="title">The title override.</param>
        public static void Generate<T>(string path, string? title = null) where T : ConfigBase, IRootConfig
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));

            var typeMap = ConfigTypeMap.Create(typeof(T));
            var types = ReferenceGeneration.FindTypes(typeof(T), typeMap);
            using var fs = File.Create(path);
            Generate<T>(fs, title, types, typeMap);
        }

        /// <summary>
        /// Generates a <c>JsonSchema</c> from the <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The root <see cref="Type"/> to derive the schema from.</typeparam>
        /// <param name="stream">The <see cref="Stream"/>.</param>
        /// <param name="title">The title override.</param>
        public static void Generate<T>(Stream stream, string? title = null) where T : ConfigBase, IRootConfig
        {
            var typeMap = ConfigTypeMap.Create(typeof(T));
            Generate<T>(stream, title, ReferenceGeneration.FindTypes(typeof(T), typeMap), typeMap);
        }

        /// <summary>
        /// Generates a JSON schema for the specified root configuration type and writes it to the stream.
        /// </summary>
        /// <remarks>The output uses UTF-8 encoding, LF line endings, and exactly one trailing
        /// newline.</remarks>
        private static void Generate<T>(Stream stream, string? title, List<Type> types, ConfigTypeMap typeMap) where T : ConfigBase, IRootConfig
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));

            using var ms = new MemoryStream();
            using (var jtw = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                WriteSchema<T>(jtw, title, types, typeMap);

            // Deterministic output: LF line endings and exactly one trailing newline. Utf8JsonWriter (System.Text.Json 8) indents using Environment.NewLine and
            // always escapes control characters within strings, so any raw carriage return can only be a line ending and is safely removed.
            var bytes = ms.ToArray();
            var length = bytes.Length;
            for (var i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r')
                    length--;
            }

            var output = new byte[length + 1];
            var j = 0;
            foreach (var b in bytes)
            {
                if (b != (byte)'\r')
                    output[j++] = b;
            }

            output[j] = (byte)'\n';
            stream.Write(output, 0, output.Length);
        }

        /// <summary>
        /// Writes the schema content.
        /// </summary>
        private static void WriteSchema<T>(Utf8JsonWriter jtw, string? title, List<Type> types, ConfigTypeMap typeMap) where T : ConfigBase, IRootConfig
        {
            var type = typeof(T);

            jtw.WriteStartObject();
            jtw.WritePropertyName("title");
            jtw.WriteStringValue(title ?? StringConverter.ToSentenceCase(type.Name));
            jtw.WritePropertyName("$schema");
            jtw.WriteStringValue("https://json-schema.org/draft-04/schema#");
            jtw.WritePropertyName("definitions");

            jtw.WriteStartObject();
            types.ForEach(t => WriteDefinition(t, jtw, typeMap));
            jtw.WriteEndObject();

            jtw.WritePropertyName("allOf");
            jtw.WriteStartArray();
            jtw.WriteStartObject();
            jtw.WritePropertyName("$ref");
            jtw.WriteStringValue(ReferenceGeneration.GetReference(type));
            jtw.WriteEndObject();
            jtw.WriteEndArray();

            jtw.WriteEndObject();
        }

        /// <summary>
        /// Writes the object definition.
        /// </summary>
        private static void WriteDefinition(Type type, Utf8JsonWriter jtw, ConfigTypeMap typeMap)
        {
            var csa = ReferenceGeneration.GetClass(type);
            jtw.WritePropertyName(csa.Name);
            jtw.WriteStartObject();
            jtw.WritePropertyName("type");
            jtw.WriteStringValue("object");
            jtw.WritePropertyName("title");
            jtw.WriteStringValue(CleanString(csa.Title) ?? StringConverter.ToSentenceCase(csa.Name)!);
            if (csa.Description != null)
            {
                jtw.WritePropertyName("description");
                jtw.WriteStringValue(CleanString(csa.Description));
            }

            jtw.WritePropertyName("properties");
            jtw.WriteStartObject();

            var rqd = new List<string>();
            var propertyMetadata = ConfigPropertyMetadata.Resolve(type);

            foreach (var pi in ReferenceGeneration.GetProperties(type))
            {
                var jpa = pi.GetCustomAttribute<JsonPropertyNameAttribute>();
                if (jpa == null)
                    continue;

                var name = jpa.Name ?? StringConverter.ToCamelCase(pi.Name)!;
                jtw.WritePropertyName(name);
                jtw.WriteStartObject();

                var psa = pi.GetCustomAttribute<CodeGenPropertyAttribute>();
                var pcsa = pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                var pmsa = pi.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                (psa, pcsa, pmsa) = propertyMetadata.Apply(pi, psa, pcsa, pmsa);
                var property = ReferenceGeneration.GetProperty(type, pi, psa, pcsa, pmsa, typeMap, propertyMetadata.GetDefaultValue(pi));
                if (psa?.IsMandatory == true || pcsa?.IsMandatory == true || pmsa?.IsMandatory == true)
                    rqd.Add(name);

                if (psa != null)
                {
                    if (property.ChildType == null)
                        WriteJsonTypes(jtw, property.JsonTypes!);
                    jtw.WritePropertyName("title");
                    jtw.WriteStringValue(CleanString(psa.Title) ?? StringConverter.ToSentenceCase(name)!);
                    if (psa.Description != null)
                    {
                        jtw.WritePropertyName("description");
                        jtw.WriteStringValue(CleanString(psa.Description));
                    }

                    if (property.ChildType != null)
                    {
                        jtw.WritePropertyName("allOf");
                        jtw.WriteStartArray();
                        WriteReference(jtw, property.ChildType);
                        jtw.WriteEndArray();
                    }

                    var options = psa.Options;
                    if (options != null)
                    {
                        jtw.WritePropertyName("enum");
                        jtw.WriteStartArray();

                        foreach (var opt in options)
                            jtw.WriteStringValue(opt);

                        jtw.WriteEndArray();
                    }
                }
                else if (property.Shape == ReferenceGeneration.Shape.Sequence)
                {
                    jtw.WritePropertyName("type");
                    jtw.WriteStartArray();
                    jtw.WriteStringValue("array");
                    jtw.WriteStringValue("null");
                    jtw.WriteEndArray();
                    if (property.DefaultJson == null)
                    {
                        jtw.WritePropertyName("default");
                        jtw.WriteStartArray();
                        jtw.WriteEndArray();
                    }
                    jtw.WritePropertyName("title");
                    jtw.WriteStringValue(CleanString(pcsa!.Title) ?? StringConverter.ToSentenceCase(name)!);
                    if (pcsa.Description != null)
                    {
                        jtw.WritePropertyName("description");
                        jtw.WriteStringValue(CleanString(pcsa.Description));
                    }

                    jtw.WritePropertyName("items");

                    if (property.ChildType == null)
                    {
                        jtw.WriteStartObject();
                        WriteJsonTypes(jtw, property.JsonTypes!);
                        jtw.WriteEndObject();
                    }
                    else
                        WriteReference(jtw, property.ChildType);
                }
                else
                {
                    jtw.WritePropertyName("type");
                    jtw.WriteStartArray();
                    jtw.WriteStringValue("object");
                    jtw.WriteStringValue("null");
                    jtw.WriteEndArray();
                    jtw.WritePropertyName("title");
                    jtw.WriteStringValue(CleanString(pmsa!.Title) ?? StringConverter.ToSentenceCase(name)!);
                    if (pmsa.Description != null)
                    {
                        jtw.WritePropertyName("description");
                        jtw.WriteStringValue(CleanString(pmsa.Description));
                    }

                    jtw.WritePropertyName("additionalProperties");
                    WriteReference(jtw, property.ChildType!);
                }

                if (property.DefaultJson != null)
                {
                    jtw.WritePropertyName("default");
                    jtw.WriteRawValue(property.DefaultJson);
                }

                jtw.WriteEndObject();
            }

            jtw.WriteEndObject();

            if (rqd.Count > 0)
            {
                jtw.WritePropertyName("required");
                jtw.WriteStartArray();

                foreach (var name in rqd)
                    jtw.WriteStringValue(name);

                jtw.WriteEndArray();
            }

            jtw.WriteEndObject();
        }

        /// <summary>
        /// Writes a scalar type or union.
        /// </summary>
        private static void WriteJsonTypes(Utf8JsonWriter jtw, string[] types)
        {
            jtw.WritePropertyName("type");
            if (types.Length == 1)
                jtw.WriteStringValue(types[0]);
            else
            {
                jtw.WriteStartArray();
                foreach (var type in types)
                    jtw.WriteStringValue(type);
                jtw.WriteEndArray();
            }
        }

        /// <summary>
        /// Writes a configuration reference.
        /// </summary>
        private static void WriteReference(Utf8JsonWriter jtw, Type type)
        {
            jtw.WriteStartObject();
            jtw.WriteString("$ref", ReferenceGeneration.GetReference(type));
            jtw.WriteEndObject();
        }

        /// <summary>
        /// Cleans the string.
        /// </summary>
        private static string? CleanString(string? text) => text;
    }
}