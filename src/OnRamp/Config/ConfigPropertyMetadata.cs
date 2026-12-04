// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace OnRamp.Config
{
    /// <summary>
    /// Resolves inherited property metadata overrides for a configuration type.
    /// </summary>
    internal sealed class ConfigPropertyMetadata
    {
        private readonly Dictionary<string, List<CodeGenOverridePropertyAttribute>> _overrides;

        private ConfigPropertyMetadata(Dictionary<string, List<CodeGenOverridePropertyAttribute>> overrides) => _overrides = overrides;

        internal (bool IsSpecified, object? Value) GetDefaultValue(PropertyInfo property)
        {
            var declared = property.GetCustomAttribute<DefaultValueAttribute>();
            var isSpecified = declared != null;
            var value = declared?.Value;
            if (_overrides.TryGetValue(property.Name, out var overrides))
            {
                foreach (var metadata in overrides)
                {
                    if (metadata.HasDefaultValue)
                    {
                        isSpecified = true;
                        value = metadata.DefaultValue;
                    }
                }
            }

            return (isSpecified, value);
        }

        internal static ConfigPropertyMetadata Resolve(Type configType)
        {
            var hierarchy = new Stack<Type>();
            for (Type? current = configType; current != null && typeof(ConfigBase).IsAssignableFrom(current); current = current.BaseType)
                hierarchy.Push(current);

            var overrides = new Dictionary<string, List<CodeGenOverridePropertyAttribute>>(StringComparer.Ordinal);
            while (hierarchy.Count > 0)
            {
                var type = hierarchy.Pop();
                var declaredNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var metadata in type.GetCustomAttributes<CodeGenOverridePropertyAttribute>(inherit: false))
                {
                    if (!declaredNames.Add(metadata.PropertyName))
                        throw new InvalidOperationException($"Type '{type.FullName}' has multiple CodeGenOverridePropertyAttribute declarations for property '{metadata.PropertyName}'.");

                    var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                        .Where(x => x.Name == metadata.PropertyName && x.GetIndexParameters().Length == 0)
                        .ToArray();
                    if (properties.Length != 1)
                        throw new InvalidOperationException($"Type '{type.FullName}' must have exactly one public instance property named '{metadata.PropertyName}' to override property metadata.");

                    var property = properties[0];
                    var scalar = property.GetCustomAttribute<CodeGenPropertyAttribute>();
                    var collection = property.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                    var map = property.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                    var shapeCount = (scalar == null ? 0 : 1) + (collection == null ? 0 : 1) + (map == null ? 0 : 1);
                    if (shapeCount != 1)
                        throw new InvalidOperationException($"Type '{type.FullName}' Property '{metadata.PropertyName}' must have exactly one code-generation property shape attribute to override its metadata.");

                    ValidateBoolean(metadata.IsMandatory, type, metadata.PropertyName, nameof(metadata.IsMandatory));
                    ValidateBoolean(metadata.IsImportant, type, metadata.PropertyName, nameof(metadata.IsImportant));
                    ValidateBoolean(metadata.IsUnique, type, metadata.PropertyName, nameof(metadata.IsUnique));
                    if (metadata.IsUnique != CodeGenBooleanOverride.Unchanged && scalar == null)
                        throw new InvalidOperationException($"Type '{type.FullName}' Property '{metadata.PropertyName}' can override IsUnique only for scalar properties.");
                    if (metadata.Markdown != null && scalar != null)
                        throw new InvalidOperationException($"Type '{type.FullName}' Property '{metadata.PropertyName}' can override Markdown only for collection or map properties.");
                    if (metadata.AppendOptions != null)
                    {
                        if (metadata.AppendOptions.Length == 0 || Array.Exists(metadata.AppendOptions, option => option == null))
                            throw new InvalidOperationException($"Type '{type.FullName}' Property '{metadata.PropertyName}' must specify at least one non-null appended option.");
                        _ = GetDeclaredOptions(type, property, metadata.PropertyName);

                        var effectiveProperties = configType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                            .Where(x => x.Name == metadata.PropertyName && x.GetIndexParameters().Length == 0)
                            .ToArray();
                        if (effectiveProperties.Length != 1)
                            throw new InvalidOperationException($"Type '{configType.FullName}' must have exactly one public instance property named '{metadata.PropertyName}' to append options.");
                        _ = GetDeclaredOptions(configType, effectiveProperties[0], metadata.PropertyName);
                    }

                    if (!overrides.TryGetValue(metadata.PropertyName, out var values))
                    {
                        values = new List<CodeGenOverridePropertyAttribute>();
                        overrides.Add(metadata.PropertyName, values);
                    }

                    values.Add(metadata);
                }
            }

            return new ConfigPropertyMetadata(overrides);
        }

        internal (CodeGenPropertyAttribute? Scalar, CodeGenPropertyCollectionAttribute? Collection, CodeGenPropertyMapAttribute? Map) Apply(
            PropertyInfo property,
            CodeGenPropertyAttribute? scalar,
            CodeGenPropertyCollectionAttribute? collection,
            CodeGenPropertyMapAttribute? map)
        {
            if (!_overrides.TryGetValue(property.Name, out var overrides))
                return (scalar, collection, map);

            if (scalar != null)
                scalar = Clone(scalar);
            if (collection != null)
                collection = Clone(collection);
            if (map != null)
                map = Clone(map);

            List<string>? appendedOptions = null;
            foreach (var metadata in overrides)
            {
                if (scalar != null)
                {
                    scalar.Title = metadata.Title ?? scalar.Title;
                    scalar.Description = metadata.Description ?? scalar.Description;
                    scalar.IsMandatory = ApplyBoolean(metadata.IsMandatory, scalar.IsMandatory);
                    scalar.IsImportant = ApplyBoolean(metadata.IsImportant, scalar.IsImportant);
                    scalar.IsUnique = ApplyBoolean(metadata.IsUnique, scalar.IsUnique);
                    if (metadata.AppendOptions != null)
                    {
                        appendedOptions ??= new List<string>(scalar.Options!);
                        foreach (var option in metadata.AppendOptions)
                        {
                            if (!appendedOptions.Contains(option))
                                appendedOptions.Add(option);
                        }
                    }
                }
                else if (collection != null)
                {
                    collection.Title = metadata.Title ?? collection.Title;
                    collection.Description = metadata.Description ?? collection.Description;
                    collection.Markdown = metadata.Markdown ?? collection.Markdown;
                    collection.IsMandatory = ApplyBoolean(metadata.IsMandatory, collection.IsMandatory);
                    collection.IsImportant = ApplyBoolean(metadata.IsImportant, collection.IsImportant);
                }
                else if (map != null)
                {
                    map.Title = metadata.Title ?? map.Title;
                    map.Description = metadata.Description ?? map.Description;
                    map.Markdown = metadata.Markdown ?? map.Markdown;
                    map.IsMandatory = ApplyBoolean(metadata.IsMandatory, map.IsMandatory);
                    map.IsImportant = ApplyBoolean(metadata.IsImportant, map.IsImportant);
                }
            }

            if (appendedOptions != null)
                scalar!.Options = appendedOptions.ToArray();

            return (scalar, collection, map);
        }

        private static string[] GetDeclaredOptions(Type type, PropertyInfo property, string propertyName)
        {
            var attribute = property.GetCustomAttribute<CodeGenPropertyAttribute>();
            if (property.GetMethod?.IsPublic != true || property.PropertyType != typeof(string) || attribute?.Options == null || attribute.Options.Length == 0)
                throw new InvalidOperationException($"Type '{type.FullName}' Property '{propertyName}' must be a readable string with a non-empty CodeGenPropertyAttribute.Options list to append options.");

            return attribute.Options;
        }

        private static CodeGenPropertyAttribute Clone(CodeGenPropertyAttribute value) =>
            new(value.Category)
            {
                Title = value.Title,
                Description = value.Description,
                IsMandatory = value.IsMandatory,
                IsImportant = value.IsImportant,
                IsUnique = value.IsUnique,
                Options = value.Options,
                JsonTypes = value.JsonTypes
            };

        private static CodeGenPropertyCollectionAttribute Clone(CodeGenPropertyCollectionAttribute value) =>
            new(value.Category)
            {
                Title = value.Title,
                Description = value.Description,
                Markdown = value.Markdown,
                IsMandatory = value.IsMandatory,
                IsImportant = value.IsImportant,
                ItemJsonTypes = value.ItemJsonTypes
            };

        private static CodeGenPropertyMapAttribute Clone(CodeGenPropertyMapAttribute value) =>
            new(value.Category)
            {
                Title = value.Title,
                Description = value.Description,
                Markdown = value.Markdown,
                IsMandatory = value.IsMandatory,
                IsImportant = value.IsImportant
            };

        private static bool ApplyBoolean(CodeGenBooleanOverride value, bool current) =>
            value == CodeGenBooleanOverride.Enabled ? true
            : value == CodeGenBooleanOverride.Disabled ? false
            : current;

        private static void ValidateBoolean(CodeGenBooleanOverride value, Type type, string propertyName, string metadataName)
        {
            if (!Enum.IsDefined(typeof(CodeGenBooleanOverride), value))
                throw new InvalidOperationException($"Type '{type.FullName}' Property '{propertyName}' has undefined {metadataName} override value '{(int)value}'.");
        }
    }
}
