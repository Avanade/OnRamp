// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;

namespace OnRamp.Config
{
    /// <summary>
    /// Specifies how a boolean property metadata value is overridden.
    /// </summary>
    public enum CodeGenBooleanOverride
    {
        /// <summary>
        /// Retains the value from the property metadata.
        /// </summary>
        Unchanged,

        /// <summary>
        /// Sets the value to <see langword="true"/>.
        /// </summary>
        Enabled,

        /// <summary>
        /// Sets the value to <see langword="false"/>.
        /// </summary>
        Disabled
    }

    /// <summary>
    /// Overrides documentation and validation metadata for an existing configuration property.
    /// </summary>
    /// <remarks>Declarations are applied from base to derived configuration types. Null text values and <see cref="CodeGenBooleanOverride.Unchanged"/> retain the inherited metadata. Appended options follow inherited options and duplicate values are ignored. A supplied <see cref="DefaultValue"/> replaces the property's default, including when set to <see langword="null"/>.</remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class CodeGenOverridePropertyAttribute : Attribute
    {
        private object? _defaultValue;

        /// <summary>
        /// Initializes a metadata override for a configuration property.
        /// </summary>
        /// <param name="propertyName">The CLR name of the configuration property.</param>
        public CodeGenOverridePropertyAttribute(string propertyName)
        {
            if (string.IsNullOrWhiteSpace(propertyName))
                throw new ArgumentException("A property name must be specified.", nameof(propertyName));

            PropertyName = propertyName;
        }

        /// <summary>
        /// Gets the CLR name of the configuration property.
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets or sets the replacement title.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>
        /// Gets or sets the replacement description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Gets or sets the replacement Markdown content.
        /// </summary>
        public string? Markdown { get; set; }

        /// <summary>
        /// Gets or sets whether the property is mandatory.
        /// </summary>
        public CodeGenBooleanOverride IsMandatory { get; set; }

        /// <summary>
        /// Gets or sets whether the property is important.
        /// </summary>
        public CodeGenBooleanOverride IsImportant { get; set; }

        /// <summary>
        /// Gets or sets whether the property value must be unique in its collection or map.
        /// </summary>
        public CodeGenBooleanOverride IsUnique { get; set; }

        /// <summary>
        /// Gets or sets additional valid values for an existing scalar property's options.
        /// </summary>
        public string[]? AppendOptions { get; set; }

        /// <summary>
        /// Gets or sets the replacement default value, including an explicit null default.
        /// </summary>
        public object? DefaultValue
        {
            get => _defaultValue;
            set
            {
                _defaultValue = value;
                HasDefaultValue = true;
            }
        }

        internal bool HasDefaultValue { get; private set; }
    }
}
