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
        /// <remarks>Prior to <see cref="PrepareAsync(TRoot, TParent)"/> invocation all properties marked up with <see cref="CodeGenPropertyAttribute.IsMandatory"/> and/or <see cref="CodeGenPropertyAttribute.Options"/> will be validated as such.</remarks>
        public async Task PrepareAsync(TRoot root, TParent parent)
        {
            Root = root;
            Parent = parent;
            CheckConfiguration();
            await PrepareAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Check the configuration options.
        /// </summary>
        private void CheckConfiguration()
        {
            var appendedOptions = ConfigPropertyOptions.Resolve(GetType());
            foreach (var pi in GetType().GetProperties())
            {
                string[]? extendedOptions = null;
                if (appendedOptions.Count > 0 && (pi.GetMethod ?? pi.SetMethod)?.IsStatic != true && pi.GetIndexParameters().Length == 0)
                    appendedOptions.TryGetValue(pi.Name, out extendedOptions);

                var propertyAttributes = extendedOptions == null
                    ? pi.GetCustomAttributes(typeof(CodeGenPropertyAttribute), true).OfType<CodeGenPropertyAttribute>()
                    : [pi.GetCustomAttribute<CodeGenPropertyAttribute>()!];

                foreach (var psa in propertyAttributes)
                {
                    if (psa.IsMandatory && pi.GetValue(this) == null)
                        throw new CodeGenException(this, pi.Name, "Value is mandatory.");

                    var options = extendedOptions ?? psa.Options;
                    if (options != null && options.Length > 0 && pi.GetValue(this) is string val && !options.Contains(val))
                        throw new CodeGenException(this, pi.Name, $"Value '{val}' is invalid; valid values are: {string.Join(", ", options.Select(x => $"'{x}'"))}.");
                }

                foreach (var pcsa in pi.GetCustomAttributes(typeof(CodeGenPropertyCollectionAttribute), true).OfType<CodeGenPropertyCollectionAttribute>())
                {
                    if (pcsa.IsMandatory && pi.GetValue(this) == null)
                        throw new CodeGenException(this, pi.Name, "Collection is mandatory.");
                }

                foreach (var pmsa in pi.GetCustomAttributes(typeof(CodeGenPropertyMapAttribute), true).OfType<CodeGenPropertyMapAttribute>())
                {
                    if (pmsa.IsMandatory && pi.GetValue(this) == null)
                        throw new CodeGenException(this, pi.Name, "Map is mandatory.");
                }
            }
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
                foreach (var pi in entity.GetType().GetProperties())
                {
                    if (pi.GetCustomAttributes(typeof(CodeGenPropertyAttribute), true).OfType<CodeGenPropertyAttribute>().Any(x => x.IsUnique) && !dict.ContainsKey(pi))
                        dict.Add(pi, []);
                }

                foreach (var kvp in dict)
                {
                    if (!kvp.Key.DeclaringType!.IsInstanceOfType(entity))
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
                foreach (var pi in entity.GetType().GetProperties())
                {
                    if (pi.GetCustomAttributes(typeof(CodeGenPropertyAttribute), true).OfType<CodeGenPropertyAttribute>().Any(x => x.IsUnique) && !unique.ContainsKey(pi))
                        unique.Add(pi, []);
                }

                foreach (var kvp in unique)
                {
                    if (!kvp.Key.DeclaringType!.IsInstanceOfType(entity))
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