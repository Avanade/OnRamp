// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace OnRamp.Config
{
    /// <summary>
    /// Provides the base <see cref="PrepareAsync(TRoot, TParent)"/> configuration capabilities.
    /// </summary>
    /// <typeparam name="TRoot">The root <see cref="Type"/>.</typeparam>
    /// <typeparam name="TParent">The parent <see cref="Type"/>.</typeparam>
    public abstract class ConfigBase<TRoot, TParent> : ConfigBase where TRoot : ConfigBase where TParent : ConfigBase
    {
        /// <summary>
        /// Gets the <b>Root</b> (set via <see cref="PrepareAsync(TRoot, TParent)"/> execution).
        /// </summary>
        public TRoot? Root { get => (TRoot?)RootConfig; internal set => RootConfig = value; }

        /// <summary>
        /// Gets the <b>Parent</b> (set via <see cref="PrepareAsync(TRoot, TParent)"/> execution).
        /// </summary>
        public TParent? Parent { get => (TParent?)ParentConfig; internal set => ParentConfig = value; }

        /// <summary>
        /// Gets the <see cref="Root"/> <see cref="Type"/>.
        /// </summary>
        internal override Type RootType => typeof(TRoot);

        /// <summary>
        /// Gets the <see cref="Parent"/> <see cref="Type"/>.
        /// </summary>
        internal override Type ParentType => typeof(TParent);

        /// <summary>
        /// Overrides the <see cref="Root"/> and <see cref="Parent"/> values.
        /// </summary>
        /// <param name="root">The <see cref="Root"/>.</param>
        /// <param name="parent">The <see cref="Parent"/>.</param>
        /// <remarks>This method may result in unintended circumstances and is intended for advanced usage only.</remarks>
        public void OverrideRootAndParent(TRoot root, TParent parent)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Parent = parent ?? throw new ArgumentNullException(nameof(parent));
        }

        /// <summary>
        /// Prepares the configuration properties in advance of the code-generation execution (Internal use!).
        /// </summary>
        /// <param name="root">The root <see cref="ConfigBase"/>.</param>
        /// <param name="parent">The parent <see cref="ConfigBase"/>.</param>
        internal override Task PrepareAsync(object root, object parent) => PrepareAsync((TRoot)root, (TParent)parent);

        /// <summary>
        /// Prepares the configuration properties in advance of the code-generation execution.
        /// </summary>
        /// <param name="root">The root <see cref="ConfigBase"/>.</param>
        /// <param name="parent">The parent <see cref="ConfigBase"/>.</param>
        /// <remarks>Declared defaults are applied to unset writable properties before validation. Prior to the protected <see cref="PrepareAsync()"/> invocation, all properties marked up with <see cref="CodeGenPropertyAttribute.IsMandatory"/> and/or <see cref="CodeGenPropertyAttribute.Options"/> are validated. Metadata overrides declared with <see cref="CodeGenOverridePropertyAttribute"/> apply to defaults and validation.</remarks>
        public async Task PrepareAsync(TRoot root, TParent parent)
        {
            // Share the active parent's pass so helpers can recognize children prepared by base implementations.
            var scope = (ReferenceEquals(parent, this) ? null : parent?.ActivePreparationScope) ?? new object();
            var previousScope = ActivePreparationScope;
            ActivePreparationScope = scope;
            CompletedPreparationScope = null;

            try
            {
                Root = root;
                Parent = parent;
                var propertyMetadata = ConfigPropertyMetadata.Resolve(GetType());
                ConfigCategories.Resolve(GetType());
                ApplyDefaultValues(this, propertyMetadata);
                CheckConfiguration(propertyMetadata);
                await PrepareAsync().ConfigureAwait(false);
                CompletedPreparationScope = scope;
            }
            finally
            {
                ActivePreparationScope = previousScope;
            }
        }

        /// <summary>
        /// Applieds the default value.
        /// </summary>
        private static void ApplyDefaultValues(ConfigBase config, ConfigPropertyMetadata propertyMetadata)
        {
            foreach (var pi in config.GetType().GetProperties())
            {
                if (pi.GetIndexParameters().Length != 0 || pi.SetMethod == null)
                    continue;

                var defaultValue = propertyMetadata.GetDefaultValue(pi);
                if (!defaultValue.IsSpecified || defaultValue.Value == null || pi.GetValue(config) != null)
                    continue;

                var propertyType = Nullable.GetUnderlyingType(pi.PropertyType) ?? pi.PropertyType;
                if (!propertyType.IsInstanceOfType(defaultValue.Value))
                    throw new InvalidOperationException($"Type '{config.GetType().FullName}' Property '{pi.Name}' has a default value of type '{defaultValue.Value.GetType().FullName}' that is not assignable to '{pi.PropertyType.FullName}'.");

                pi.SetValue(config, defaultValue.Value);
            }
        }

        /// <summary>
        /// Check the configuration options.
        /// </summary>
        private void CheckConfiguration(ConfigPropertyMetadata propertyMetadata)
        {
            foreach (var pi in GetType().GetProperties())
            {
                var scalar = pi.GetCustomAttribute<CodeGenPropertyAttribute>();
                var collection = pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                var map = pi.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                (scalar, collection, map) = propertyMetadata.Apply(pi, scalar, collection, map);

                if (scalar != null)
                {
                    if (scalar.IsMandatory && pi.GetValue(this) == null)
                        throw new CodeGenException(this, pi.Name, "Value is mandatory.");

                    var options = scalar.Options;
                    if (options != null && options.Length > 0 && pi.GetValue(this) is string val && !options.Contains(val))
                        throw new CodeGenException(this, pi.Name, $"Value '{val}' is invalid; valid values are: {string.Join(", ", options.Select(x => $"'{x}'"))}.");
                }

                if (collection?.IsMandatory == true && pi.GetValue(this) == null)
                    throw new CodeGenException(this, pi.Name, "Collection is mandatory.");

                if (map?.IsMandatory == true && pi.GetValue(this) == null)
                    throw new CodeGenException(this, pi.Name, "Map is mandatory.");
            }
        }

        /// <summary>
        /// Prepares an optional child configuration with the current root and owner.
        /// </summary>
        /// <typeparam name="T">The child configuration type.</typeparam>
        /// <param name="child">The child to prepare, or null.</param>
        /// <returns>The same child, or null.</returns>
        /// <remarks>A child already successfully prepared with the same root and parent in the current preparation pass is not prepared again. Direct calls to <see cref="PrepareAsync(TRoot, TParent)"/> still prepare the child, and a later preparation pass prepares it again. A child already being prepared cannot be prepared recursively or concurrently through this helper.</remarks>
        protected async Task<T?> PrepareChildAsync<T>(T? child) where T : ConfigBase
        {
            if (child == null)
                return null;

            var root = Root ?? throw new InvalidOperationException($"Type '{GetType().FullName}' must have a root before preparing a child configuration.");
            if (!child.RootType.IsInstanceOfType(root))
                throw new InvalidOperationException($"Child type '{child.GetType().FullName}' requires root type '{child.RootType.FullName}', not '{root.GetType().FullName}'.");

            if (!child.ParentType.IsInstanceOfType(this))
                throw new InvalidOperationException($"Child type '{child.GetType().FullName}' requires parent type '{child.ParentType.FullName}', not '{GetType().FullName}'.");

            if (child.ActivePreparationScope != null)
                throw new InvalidOperationException($"Child type '{child.GetType().FullName}' is already being prepared.");

            if (ActivePreparationScope != null && ReferenceEquals(child.CompletedPreparationScope, ActivePreparationScope) && ReferenceEquals(child.RootConfig, root) && ReferenceEquals(child.ParentConfig, this))
                return child;

            await child.PrepareAsync(root, this).ConfigureAwait(false);
            return child;
        }

        /// <summary>
        /// Prepares the sub-collection.
        /// </summary>
        /// <typeparam name="T">The item <see cref="Type"/>.</typeparam>
        /// <param name="coll">The sub-collection to be <see cref="ConfigBase.PrepareAsync(object, object)"/>.</param>
        /// <returns>A new collection where <paramref name="coll"/> is <c>null</c>; otherwise, the <paramref name="coll"/> instance.</returns>
        /// <remarks>This will also perform the <see cref="CodeGenPropertyAttribute.IsUnique"/> checks.</remarks>
        protected async Task<List<T>> PrepareCollectionAsync<T>(List<T>? coll) where T : ConfigBase
        {
            if (coll == null)
                return [];

            var dict = new Dictionary<PropertyInfo, HashSet<object?>>();

            foreach (var entity in coll)
            {
                var propertyMetadata = ConfigPropertyMetadata.Resolve(entity.GetType());
                ApplyDefaultValues(entity, propertyMetadata);
                var uniqueProperties = new HashSet<PropertyInfo>();
                foreach (var pi in entity.GetType().GetProperties())
                {
                    var scalar = pi.GetCustomAttribute<CodeGenPropertyAttribute>();
                    var collection = pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                    var map = pi.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                    (scalar, collection, map) = propertyMetadata.Apply(pi, scalar, collection, map);
                    if (scalar?.IsUnique == true)
                    {
                        uniqueProperties.Add(pi);
                        if (!dict.ContainsKey(pi))
                            dict.Add(pi, []);
                    }
                }

                foreach (var kvp in dict)
                {
                    if (!uniqueProperties.Contains(kvp.Key))
                        continue;

                    var val = kvp.Key.GetValue(entity);
                    if (kvp.Value.TryGetValue(val, out _))
                        throw new CodeGenException(entity, kvp.Key.Name, $"Value '{val}' is not unique.");

                    kvp.Value.Add(val);
                }

                await entity.PrepareAsync(Root!, this).ConfigureAwait(false);
            }

            return coll;
        }

        /// <summary>
        /// Prepares the values in a string-keyed map while retaining the original map instance and keys.
        /// </summary>
        /// <typeparam name="T">The value configuration type.</typeparam>
        /// <param name="map">The map to prepare.</param>
        /// <param name="propertyName">The owning map property name, used in qualified diagnostics.</param>
        /// <returns>An empty map when <paramref name="map"/> is null; otherwise, the same prepared map.</returns>
        /// <remarks>Each value receives the current root and owner as its context. The map key is available to derived configurations through <see cref="ConfigBase.MapEntryKey"/>. This also performs the <see cref="CodeGenPropertyAttribute.IsUnique"/> checks across values.</remarks>
        protected async Task<Dictionary<string, T>> PrepareMapAsync<T>(Dictionary<string, T>? map, string propertyName) where T : ConfigBase
        {
            if (string.IsNullOrEmpty(propertyName))
                throw new ArgumentException("A map property name must be specified.", nameof(propertyName));

            if (map == null)
                return [];

            var unique = new Dictionary<PropertyInfo, HashSet<object?>>();

            foreach (var (key, entity) in map)
            {
                if (entity == null)
                {
                    var escapedKey = key.Replace("\\", "\\\\").Replace("'", "\\'");
                    throw new CodeGenException(this, $"{propertyName}['{escapedKey}']", "Map value is null.");
                }

                entity.SetMapEntry(propertyName, key);
                var propertyMetadata = ConfigPropertyMetadata.Resolve(entity.GetType());
                ApplyDefaultValues(entity, propertyMetadata);
                var uniqueProperties = new HashSet<PropertyInfo>();
                foreach (var pi in entity.GetType().GetProperties())
                {
                    var scalar = pi.GetCustomAttribute<CodeGenPropertyAttribute>();
                    var collection = pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                    var mapMetadata = pi.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                    (scalar, collection, mapMetadata) = propertyMetadata.Apply(pi, scalar, collection, mapMetadata);
                    if (scalar?.IsUnique == true)
                    {
                        uniqueProperties.Add(pi);
                        if (!unique.ContainsKey(pi))
                            unique.Add(pi, []);
                    }
                }

                foreach (var kvp in unique)
                {
                    if (!uniqueProperties.Contains(kvp.Key))
                        continue;

                    var value = kvp.Key.GetValue(entity);
                    if (kvp.Value.TryGetValue(value, out _))
                        throw new CodeGenException(entity, kvp.Key.Name, $"Value '{value}' is not unique.");

                    kvp.Value.Add(value);
                }

                await entity.PrepareAsync(Root!, this).ConfigureAwait(false);
            }

            return map;
        }

        /// <summary>
        /// Performs the actual prepare logic.
        /// </summary>
        /// <remarks>This should not be invoked directly as this is invoked internally by <see cref="PrepareAsync(TRoot, TParent)"/>.</remarks>
        protected abstract Task PrepareAsync();
    }
}