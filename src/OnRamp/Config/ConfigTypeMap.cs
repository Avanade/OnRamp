// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace OnRamp.Config
{
    /// <summary>
    /// Resolves root-declared configuration type and property-scoped replacements.
    /// </summary>
    internal sealed class ConfigTypeMap
    {
        private readonly Dictionary<Type, Type> _replacements;
        private readonly Dictionary<(Type OwnerType, string PropertyName), Dictionary<Type, Type>> _propertyReplacements;

        private ConfigTypeMap(Dictionary<Type, Type> replacements, Dictionary<(Type OwnerType, string PropertyName), Dictionary<Type, Type>> propertyReplacements)
        {
            _replacements = replacements;
            _propertyReplacements = propertyReplacements;
        }

        /// <summary>
        /// Creates the replacement map declared across the root configuration's class hierarchy.
        /// </summary>
        internal static ConfigTypeMap Create(Type rootType)
        {
            if (rootType == null)
                throw new ArgumentNullException(nameof(rootType));

            if (!typeof(IRootConfig).IsAssignableFrom(rootType))
                throw new ArgumentException($"Type '{rootType.FullName}' must implement IRootConfig.", nameof(rootType));

            var candidates = new Dictionary<Type, List<Type>>();
            var propertyCandidates = new Dictionary<(Type OwnerType, string PropertyName, Type ConfigType), List<Type>>();
            for (Type? type = rootType; type != null; type = type.BaseType)
            {
                foreach (var attribute in type.GetCustomAttributes<CodeGenReplaceAttribute>(inherit: false))
                {
                    if (!typeof(ConfigBase).IsAssignableFrom(attribute.ConfigType))
                        throw new InvalidOperationException($"Replacement source type '{attribute.ConfigType.FullName}' must derive from ConfigBase.");

                    if (!attribute.ConfigType.IsAssignableFrom(attribute.ReplacementType) || attribute.ConfigType == attribute.ReplacementType)
                        throw new InvalidOperationException($"Replacement type '{attribute.ReplacementType.FullName}' must derive from '{attribute.ConfigType.FullName}'.");

                    if (attribute.ReplacementType.IsAbstract || attribute.ReplacementType.GetConstructor(Type.EmptyTypes) == null)
                        throw new InvalidOperationException($"Replacement type '{attribute.ReplacementType.FullName}' must be concrete and have a public parameterless constructor.");

                    if (attribute.OwnerType == null && attribute.PropertyName == null)
                    {
                        if (attribute.ConfigType.IsAssignableFrom(rootType))
                            throw new InvalidOperationException($"Root configuration type '{rootType.FullName}' cannot be replaced.");

                        if (!candidates.TryGetValue(attribute.ConfigType, out var replacements))
                        {
                            replacements = [];
                            candidates.Add(attribute.ConfigType, replacements);
                        }

                        replacements.Add(attribute.ReplacementType);
                    }
                    else
                    {
                        if (attribute.OwnerType == null || string.IsNullOrWhiteSpace(attribute.PropertyName))
                            throw new InvalidOperationException("A property-scoped replacement must specify both OwnerType and PropertyName.");

                        var property = GetScopedProperty(attribute.OwnerType, attribute.PropertyName);
                        var childType = GetPropertyConfigType(property);
                        if (!childType.IsAssignableFrom(attribute.ConfigType))
                            throw new InvalidOperationException($"Type '{attribute.OwnerType.FullName}' Property '{attribute.PropertyName}' has configuration type '{childType.FullName}', which is not assignable from replacement source '{attribute.ConfigType.FullName}'.");

                        var key = (attribute.OwnerType, attribute.PropertyName!, attribute.ConfigType);
                        if (!propertyCandidates.TryGetValue(key, out var replacements))
                        {
                            replacements = [];
                            propertyCandidates.Add(key, replacements);
                        }

                        replacements.Add(attribute.ReplacementType);
                    }
                }
            }

            var direct = new Dictionary<Type, Type>();
            foreach (var (source, replacements) in candidates)
                direct.Add(source, SelectReplacement(source, replacements));

            var scoped = new Dictionary<(Type OwnerType, string PropertyName), Dictionary<Type, Type>>();
            foreach (var (key, replacements) in propertyCandidates)
            {
                var propertyKey = (key.OwnerType, key.PropertyName);
                if (!scoped.TryGetValue(propertyKey, out var propertyMap))
                {
                    propertyMap = [];
                    scoped.Add(propertyKey, propertyMap);
                }

                propertyMap.Add(key.ConfigType, SelectReplacement(key.ConfigType, replacements, key.OwnerType, key.PropertyName));
            }

            var typeMap = new ConfigTypeMap(direct, scoped);
            foreach (var source in direct.Keys)
                _ = typeMap.Resolve(source);
            foreach (var (key, propertyMap) in scoped)
                foreach (var source in propertyMap.Keys)
                    _ = typeMap.ResolveProperty(key.OwnerType, key.PropertyName, source);

            typeMap.ValidatePropertyReplacements(rootType);
            return typeMap;
        }

        /// <summary>
        /// Gets the effective configuration type.
        /// </summary>
        internal Type Resolve(Type type) => Resolve(type, null, null);

        /// <summary>
        /// Gets the effective type for one property, preferring property-scoped declarations.
        /// </summary>
        internal Type ResolveProperty(Type ownerType, string propertyName, Type type) => Resolve(type, ownerType, propertyName);

        /// <summary>
        /// Indicates whether the specified type has a replacement.
        /// </summary>
        internal bool HasReplacement(Type type) => _replacements.ContainsKey(type);

        /// <summary>
        /// Gets the names of scoped properties on the specified owner.
        /// </summary>
        internal HashSet<string> GetPropertyReplacementNames(Type ownerType) =>
            _propertyReplacements.Keys.Where(key => key.OwnerType.IsAssignableFrom(ownerType))
                .Select(key => key.PropertyName).ToHashSet(StringComparer.Ordinal);

        /// <summary>
        /// Validates scoped properties on the effective owner type, including inherited declarations.
        /// </summary>
        internal void ValidatePropertyReplacements(Type ownerType)
        {
            foreach (var (key, replacements) in _propertyReplacements)
            {
                if (!key.OwnerType.IsAssignableFrom(ownerType))
                    continue;

                var property = GetScopedProperty(ownerType, key.PropertyName);
                var childType = GetPropertyConfigType(property);
                foreach (var source in replacements.Keys)
                {
                    if (!childType.IsAssignableFrom(source))
                        throw new InvalidOperationException($"Type '{ownerType.FullName}' Property '{key.PropertyName}' has configuration type '{childType.FullName}', which is not assignable from replacement source '{source.FullName}'.");
                }
            }
        }

        private Type Resolve(Type type, Type? ownerType, string? propertyName)
        {
            var current = type;
            var visited = new HashSet<Type> { type };
            while (true)
            {
                var replacement = ownerType == null ? null : FindPropertyReplacement(ownerType, propertyName!, current);
                if (replacement == null)
                {
                    if (!_replacements.TryGetValue(current, out var globalReplacement))
                        return current;
                    replacement = globalReplacement;
                }

                if (!visited.Add(replacement))
                    throw new InvalidOperationException($"Configuration type replacements contain a cycle at '{replacement.FullName}'.");

                current = replacement;
            }
        }

        private Type? FindPropertyReplacement(Type ownerType, string propertyName, Type source)
        {
            Type? bestOwner = null;
            Type? result = null;
            foreach (var (key, replacements) in _propertyReplacements)
            {
                if (key.PropertyName != propertyName || !key.OwnerType.IsAssignableFrom(ownerType) || !replacements.TryGetValue(source, out var replacement))
                    continue;

                if (bestOwner == null || bestOwner.IsAssignableFrom(key.OwnerType))
                {
                    bestOwner = key.OwnerType;
                    result = replacement;
                }
            }

            return result;
        }

        private static Type SelectReplacement(Type source, List<Type> replacements, Type? ownerType = null, string? propertyName = null)
        {
            var distinct = replacements.Distinct().ToArray();
            var mostDerived = distinct.Where(candidate => distinct.All(other => other.IsAssignableFrom(candidate))).ToArray();
            if (mostDerived.Length != 1)
            {
                var scope = ownerType == null ? "" : $" for Type '{ownerType.FullName}' Property '{propertyName}'";
                throw new InvalidOperationException($"Configuration type '{source.FullName}' has conflicting replacement types{scope}: {string.Join(", ", distinct.Select(x => x.FullName))}.");
            }

            return mostDerived[0];
        }

        private static PropertyInfo GetScopedProperty(Type ownerType, string propertyName)
        {
            if (!typeof(ConfigBase).IsAssignableFrom(ownerType))
                throw new InvalidOperationException($"Property replacement owner type '{ownerType.FullName}' must derive from ConfigBase.");

            if (ownerType.GetCustomAttribute<JsonConverterAttribute>() != null)
                throw new InvalidOperationException($"Property replacement owner type '{ownerType.FullName}' cannot use a custom JSON converter.");

            var properties = ownerType.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(x => x.Name == propertyName && x.GetIndexParameters().Length == 0).ToArray();
            if (properties.Length != 1)
                throw new InvalidOperationException($"Type '{ownerType.FullName}' must have exactly one public instance property named '{propertyName}' for a property-scoped replacement.");

            var property = properties[0];
            if (property.GetCustomAttribute<JsonPropertyNameAttribute>() == null)
                throw new InvalidOperationException($"Type '{ownerType.FullName}' Property '{propertyName}' must have JsonPropertyNameAttribute for a property-scoped replacement.");

            if (property.GetCustomAttribute<JsonConverterAttribute>() != null)
                throw new InvalidOperationException($"Type '{ownerType.FullName}' Property '{propertyName}' cannot combine a property-scoped replacement with a custom JSON converter.");

            if (property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.Always)
                throw new InvalidOperationException($"Type '{ownerType.FullName}' Property '{propertyName}' cannot be ignored for a property-scoped replacement.");

            return property;
        }

        /// <summary>
        /// Gets the configuration type of a scalar, collection item, or map value.
        /// </summary>
        internal static Type GetPropertyConfigType(PropertyInfo property)
        {
            var scalar = property.GetCustomAttribute<CodeGenPropertyAttribute>();
            var collection = property.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
            var map = property.GetCustomAttribute<CodeGenPropertyMapAttribute>();
            var count = (scalar == null ? 0 : 1) + (collection == null ? 0 : 1) + (map == null ? 0 : 1);
            if (count != 1)
                throw new InvalidOperationException($"Type '{property.DeclaringType?.FullName}' Property '{property.Name}' must have exactly one code-generation property shape attribute for a property-scoped replacement.");

            var childType = map != null ? GetMapValueType(property) : collection != null ? GetItemType(property) : property.PropertyType;
            if (!typeof(ConfigBase).IsAssignableFrom(childType))
                throw new InvalidOperationException($"Type '{property.DeclaringType?.FullName}' Property '{property.Name}' must contain a ConfigBase type for a property-scoped replacement.");

            if (property.PropertyType.GetCustomAttribute<JsonConverterAttribute>() != null || childType.GetCustomAttribute<JsonConverterAttribute>() != null)
                throw new InvalidOperationException($"Type '{property.DeclaringType?.FullName}' Property '{property.Name}' cannot combine a property-scoped replacement with a custom JSON converter.");

            return childType;
        }

        /// <summary>
        /// Gets the value type from a supported string-keyed configuration map.
        /// </summary>
        internal static Type GetMapValueType(PropertyInfo property)
        {
            var type = property.PropertyType;
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Dictionary<,>))
                throw new InvalidOperationException($"Type '{property.DeclaringType?.Name}' Property '{property.Name}' must be a Dictionary<string, TConfig>; type '{type.Name}' is not supported as a map.");

            var arguments = type.GetGenericArguments();
            if (arguments[0] != typeof(string))
                throw new InvalidOperationException($"Type '{property.DeclaringType?.Name}' Property '{property.Name}' has unsupported map key type '{arguments[0].Name}'; map keys must be strings.");

            return arguments[1];
        }

        /// <summary>
        /// Gets the item type from an array or ICollection&lt;T&gt;.
        /// </summary>
        internal static Type GetItemType(PropertyInfo property)
        {
            var type = property.PropertyType;
            if (type.IsArray)
                return type.GetElementType() ?? throw new InvalidOperationException($"Type '{property.DeclaringType?.Name}' Property '{property.Name}' has an array with no item type.");

            if (type != typeof(string) && !type.IsPrimitive && !type.IsValueType)
            {
                var collection = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICollection<>)
                    ? type
                    : type.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(ICollection<>));
                if (collection != null)
                    return collection.GetGenericArguments()[0];
            }

            throw new InvalidOperationException($"Type '{property.DeclaringType?.Name}' Property '{property.Name}' must be an Array or ICollection<T>.");
        }
    }
}
