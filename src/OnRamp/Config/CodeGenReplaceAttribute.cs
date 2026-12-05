// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;

namespace OnRamp.Config
{
    /// <summary>
    /// Replaces a configuration type with a derived configuration type for a root configuration.
    /// </summary>
    /// <remarks>Set both <see cref="OwnerType"/> and <see cref="PropertyName"/> to restrict the replacement to a property of that owner type and its derived types.</remarks>
    /// <param name="configType">The configuration type to replace.</param>
    /// <param name="replacementType">The derived configuration type to use instead.</param>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class CodeGenReplaceAttribute(Type configType, Type replacementType) : Attribute
    {
        /// <summary>
        /// Gets the configuration type to replace.
        /// </summary>
        public Type ConfigType { get; } = configType ?? throw new ArgumentNullException(nameof(configType));

        /// <summary>
        /// Gets the derived configuration type to use instead.
        /// </summary>
        public Type ReplacementType { get; } = replacementType ?? throw new ArgumentNullException(nameof(replacementType));

        /// <summary>
        /// Gets or sets the configuration type that owns the property to which this replacement applies.
        /// </summary>
        public Type? OwnerType { get; set; }

        /// <summary>
        /// Gets or sets the CLR name of the property to which this replacement applies.
        /// </summary>
        public string? PropertyName { get; set; }
    }
}
