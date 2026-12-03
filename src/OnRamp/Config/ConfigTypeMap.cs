// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OnRamp.Config
{
    /// <summary>
    /// Resolves root-declared configuration type replacements.
    /// </summary>
    internal sealed class ConfigTypeMap
    {
        private readonly Dictionary<Type, Type> _replacements;

        private ConfigTypeMap(Dictionary<Type, Type> replacements) => _replacements = replacements;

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
            for (Type? type = rootType; type != null; type = type.BaseType)
            {
                foreach (var attribute in type.GetCustomAttributes<CodeGenReplaceAttribute>(inherit: false))
                {
                    if (attribute.ConfigType.IsAssignableFrom(rootType))
                        throw new InvalidOperationException($"Root configuration type '{rootType.FullName}' cannot be replaced.");

                    if (!typeof(ConfigBase).IsAssignableFrom(attribute.ConfigType))
                        throw new InvalidOperationException($"Replacement source type '{attribute.ConfigType.FullName}' must derive from ConfigBase.");

                    if (!attribute.ConfigType.IsAssignableFrom(attribute.ReplacementType) || attribute.ConfigType == attribute.ReplacementType)
                        throw new InvalidOperationException($"Replacement type '{attribute.ReplacementType.FullName}' must derive from '{attribute.ConfigType.FullName}'.");

                    if (attribute.ReplacementType.IsAbstract || attribute.ReplacementType.GetConstructor(Type.EmptyTypes) == null)
                        throw new InvalidOperationException($"Replacement type '{attribute.ReplacementType.FullName}' must be concrete and have a public parameterless constructor.");

                    if (!candidates.TryGetValue(attribute.ConfigType, out var replacements))
                    {
                        replacements = [];
                        candidates.Add(attribute.ConfigType, replacements);
                    }

                    replacements.Add(attribute.ReplacementType);
                }
            }

            var direct = new Dictionary<Type, Type>();
            foreach (var (source, replacements) in candidates)
            {
                var distinct = replacements.Distinct().ToArray();
                var mostDerived = distinct.Where(candidate => distinct.All(other => other.IsAssignableFrom(candidate))).ToArray();
                if (mostDerived.Length != 1)
                    throw new InvalidOperationException($"Configuration type '{source.FullName}' has conflicting replacement types: {string.Join(", ", distinct.Select(x => x.FullName))}.");

                direct.Add(source, mostDerived[0]);
            }

            var resolved = new Dictionary<Type, Type>();
            foreach (var source in direct.Keys)
            {
                var current = source;
                var visited = new HashSet<Type> { source };

                while (direct.TryGetValue(current, out var replacement))
                {
                    if (!visited.Add(replacement))
                        throw new InvalidOperationException($"Configuration type replacements contain a cycle at '{replacement.FullName}'.");

                    current = replacement;
                }

                resolved.Add(source, current);
            }

            return new ConfigTypeMap(resolved);
        }

        /// <summary>
        /// Gets the effective configuration type.
        /// </summary>
        internal Type Resolve(Type type) => _replacements.TryGetValue(type, out var replacement) ? replacement : type;

        /// <summary>
        /// Indicates whether the specified type has a replacement.
        /// </summary>
        internal bool HasReplacement(Type type) => _replacements.ContainsKey(type);
    }
}
