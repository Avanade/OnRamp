// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using OnRamp.Utility;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace OnRamp.Config
{
    /// <summary>
    /// Resolves and validates the effective <see cref="CodeGenCategoryAttribute"/> declarations for a configuration type.
    /// </summary>
    /// <remarks>Categories are ordered as per inherited attribute order (most-derived type first, then each base type, in declaration order). A category re-declared by a derived type (case-insensitive name) overrides the
        /// inherited declaration's metadata while keeping the inherited (base) position. Duplicate names within the same type, and properties that reference an undeclared category, are invalid.</remarks>
    internal static class ConfigCategories
    {
        private static readonly ConcurrentDictionary<Type, IReadOnlyList<CodeGenCategoryAttribute>> _cache = new();

        /// <summary>
        /// Gets the validated effective categories for the <paramref name="type"/>.
        /// </summary>
        /// <param name="type">The configuration type.</param>
        /// <returns>The effective categories in documentation order.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the category metadata is invalid.</exception>
        internal static IReadOnlyList<CodeGenCategoryAttribute> Resolve(Type type)
        {
            if (_cache.TryGetValue(type ?? throw new ArgumentNullException(nameof(type)), out var categories))
                return categories;

            categories = Create(type);
            return _cache.GetOrAdd(type, categories);
        }

        /// <summary>
        /// Creates and validates the effective categories.
        /// </summary>
        private static IReadOnlyList<CodeGenCategoryAttribute> Create(Type configType)
        {
            // Inherited attribute order: most-derived type first, then each base type, in declaration order.
            var declarations = new List<CodeGenCategoryAttribute>();
            var effective = new Dictionary<string, CodeGenCategoryAttribute>(StringComparer.OrdinalIgnoreCase);
            for (Type? type = configType; type != null && type != typeof(object); type = type.BaseType)
            {
                var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var category in type.GetCustomAttributes<CodeGenCategoryAttribute>(inherit: false))
                {
                    if (string.IsNullOrWhiteSpace(category.Category))
                        throw new InvalidOperationException($"Type '{type.FullName}' has a CodeGenCategoryAttribute without a category name.");

                    if (!declared.Add(category.Category))
                        throw new InvalidOperationException($"Type '{type.FullName}' has multiple CodeGenCategoryAttribute declarations for category '{category.Category}'.");

                    // The first (most-derived) declaration supplies the effective metadata.
                    if (!effective.ContainsKey(category.Category))
                        effective.Add(category.Category, category);

                    declarations.Add(category);
                }
            }

            // An overridden category keeps the position of its least-derived (base) declaration; i.e. the last occurrence.
            var categories = new List<CodeGenCategoryAttribute>();
            for (var i = 0; i < declarations.Count; i++)
            {
                var name = declarations[i].Category;
                if (!declarations.Skip(i + 1).Any(x => StringComparer.OrdinalIgnoreCase.Equals(x.Category, name)))
                {
                    var metadata = effective[name];
                    categories.Add(new CodeGenCategoryAttribute(name)
                    {
                        Title = metadata.Title,
                        Description = metadata.Description
                    });
                }
            }

            var propertyMetadata = ConfigPropertyMetadata.Resolve(configType);
            foreach (var pi in ReferenceGeneration.GetProperties(configType).Where(p => p.GetCustomAttribute<JsonPropertyNameAttribute>() != null))
            {
                var (scalar, collection, map) = propertyMetadata.Apply(pi, pi.GetCustomAttribute<CodeGenPropertyAttribute>(), pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>(), pi.GetCustomAttribute<CodeGenPropertyMapAttribute>());
                var name = scalar?.Category ?? collection?.Category ?? map?.Category;
                if (name == null || categories.Any(x => x.Category == name))
                    continue;

                var similar = categories.FirstOrDefault(x => StringComparer.OrdinalIgnoreCase.Equals(x.Category, name));
                throw new InvalidOperationException($"Type '{configType.FullName}' Property '{pi.Name}' references category '{name}' which is not declared using a CodeGenCategoryAttribute"
                    + (similar == null ? "." : $"; the category name must match '{similar.Category}' exactly (case-sensitive)."));
            }

            return categories.AsReadOnly();
        }
    }
}
