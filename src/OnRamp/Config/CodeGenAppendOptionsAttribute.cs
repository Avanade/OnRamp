// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;

namespace OnRamp.Config
{
    /// <summary>
    /// Appends options to an existing string configuration property on this type and its derived types.
    /// </summary>
    /// <remarks>The property must be a readable public instance string with a non-empty <see cref="CodeGenPropertyAttribute.Options"/> list. Duplicate additions are ignored.</remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class CodeGenAppendOptionsAttribute : Attribute
    {
        /// <summary>
        /// Initializes a new option extension.
        /// </summary>
        /// <param name="propertyName">The CLR name of the configuration property.</param>
        /// <param name="options">The additional valid values.</param>
        public CodeGenAppendOptionsAttribute(string propertyName, params string[] options)
        {
            if (string.IsNullOrWhiteSpace(propertyName))
                throw new ArgumentException("A property name must be specified.", nameof(propertyName));
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (options.Length == 0 || Array.Exists(options, option => option == null))
                throw new ArgumentException("At least one non-null option must be specified.", nameof(options));

            PropertyName = propertyName;
            Options = options;
        }

        /// <summary>
        /// Gets the CLR name of the configuration property.
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets the additional valid values.
        /// </summary>
        public string[] Options { get; }
    }
}
