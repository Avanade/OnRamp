// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OnRamp.Config
{
    /// <summary>
    /// Resolves option extensions across a configuration type's class hierarchy.
    /// </summary>
    internal static class ConfigPropertyOptions
    {
        internal static Dictionary<string, string[]> Resolve(Type configType)
        {
            var hierarchy = new Stack<Type>();
            for (Type? current = configType; current != null && typeof(ConfigBase).IsAssignableFrom(current); current = current.BaseType)
                hierarchy.Push(current);

            var options = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            while (hierarchy.Count > 0)
            {
                var type = hierarchy.Pop();
                foreach (var addition in type.GetCustomAttributes<CodeGenAppendOptionsAttribute>(inherit: false))
                {
                    GetDeclaredOptions(type, addition.PropertyName);
                    if (!options.TryGetValue(addition.PropertyName, out var values))
                    {
                        values = new List<string>(GetDeclaredOptions(configType, addition.PropertyName));
                        options.Add(addition.PropertyName, values);
                    }

                    foreach (var value in addition.Options)
                    {
                        if (!values.Contains(value))
                            values.Add(value);
                    }
                }
            }

            return options.ToDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.Ordinal);
        }

        private static string[] GetDeclaredOptions(Type type, string propertyName)
        {
            var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(x => x.Name == propertyName && x.GetIndexParameters().Length == 0)
                .ToArray();

            if (properties.Length != 1)
                throw new InvalidOperationException($"Type '{type.FullName}' must have exactly one public instance property named '{propertyName}' to append options.");

            var property = properties[0];
            var attribute = property.GetCustomAttribute<CodeGenPropertyAttribute>();
            if (!property.CanRead || property.PropertyType != typeof(string) || attribute?.Options == null || attribute.Options.Length == 0)
                throw new InvalidOperationException($"Type '{type.FullName}' Property '{propertyName}' must be a readable string with a non-empty CodeGenPropertyAttribute.Options list to append options.");

            return attribute.Options;
        }
    }
}
