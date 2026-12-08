// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace OnRamp.Utility
{
    /// <summary>
    /// <see cref="Stream"/> locator/manager.
    /// </summary>
    public static class StreamLocator
    {
        /// <summary>
        /// Gets the list of standard YAML and JSON extensions. 
        /// </summary>
        public static readonly string[] YamlJsonExtensions = ["yaml", "yml", "json", "jsn"];

        /// <summary>
        /// Gets the list of standard <i>Handlebars</i> extensions.
        /// </summary>
        public static readonly string[] HandlebarsExtensions = ["hb", "hbs"];

        /// <summary>
        /// Gets the <b>Resource</b> content from the file system and then <c>Resources</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns>The resource <see cref="StreamReader"/> where found and filename; otherwise, <c>null</c>.</returns>
        public static (StreamReader? StreamReader, string FileName) GetResourcesStreamReader(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => GetStreamReader(fileName, "Resources", assemblies, extensions);

        /// <summary>
        /// Gets the <b>Script</b> content from the file system and then <c>Scripts</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns>The resource <see cref="StreamReader"/> where found and filename; otherwise, <c>null</c>.</returns>
        public static (StreamReader? StreamReader, string FileName) GetScriptStreamReader(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => GetStreamReader(fileName, "Scripts", assemblies, extensions);

        /// <summary>
        /// Gets the <b>Template</b> content from the file system and then <c>Templates</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns>The resource <see cref="StreamReader"/> where found and filename; otherwise, <c>null</c>.</returns>
        public static (StreamReader? StreamReader, string FileName) GetTemplateStreamReader(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => GetStreamReader(fileName, "Templates", assemblies, extensions);

        /// <summary>
        /// Gets the specified content from the file system and then <paramref name="contentType"/> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="contentType">The optional content type name.</param>
        /// <param name="assemblies">The assemblies to use to probe for the assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns>The resource <see cref="StreamReader"/> where found and file name; otherwise, <c>null</c>.</returns>
        public static (StreamReader? StreamReader, string FileName) GetStreamReader(string fileName, string? contentType = null, Assembly[]? assemblies = null, string[]? extensions = null)
        {
            var result = GetStreamReaderWithSource(fileName, contentType, assemblies, extensions, null);
            return (result.StreamReader, result.FileName);
        }

        /// <summary>
        /// Gets a script and its resolved source, optionally continuing after a previous source.
        /// </summary>
        internal static (StreamReader? StreamReader, string FileName, StreamSource? Source) GetScriptStreamReaderWithSource(string fileName, Assembly[] assemblies, StreamSource? afterSource = null, string? fileSystemBaseDirectory = null) =>
            GetStreamReaderWithSource(fileName, "Scripts", assemblies, YamlJsonExtensions, afterSource, fileSystemBaseDirectory);

        /// <summary>
        /// Identifies a file or embedded resource and its position in the probe order.
        /// </summary>
        internal sealed class StreamSource
        {
            private readonly string? _filePath;
            private readonly Assembly? _assembly;
            private readonly string? _resourceName;

            /// <summary>
            /// Initializes a file source using its full path.
            /// </summary>
            internal StreamSource(int probeIndex, string filePath)
            {
                ProbeIndex = probeIndex;
                _filePath = filePath;
            }

            /// <summary>
            /// Initializes an embedded resource source.
            /// </summary>
            internal StreamSource(int probeIndex, Assembly assembly, string resourceName)
            {
                ProbeIndex = probeIndex;
                _assembly = assembly;
                _resourceName = resourceName;
            }

            /// <summary>
            /// Gets the source's position in the probe order.
            /// </summary>
            internal int ProbeIndex { get; }

            /// <summary>
            /// Gets the file path for a filesystem source; otherwise, <see langword="null"/>.
            /// </summary>
            internal string? FilePath => _filePath;

            /// <summary>
            /// Determines whether two sources identify the same file or assembly resource.
            /// </summary>
            internal bool HasSameIdentity(StreamSource other)
            {
                if (_filePath != null)
                    return other._filePath != null && string.Equals(_filePath, other._filePath,
                        Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

                return ReferenceEquals(_assembly, other._assembly) && string.Equals(_resourceName, other._resourceName, StringComparison.Ordinal);
            }
        }

        /// <summary>
        /// Gets content and its source while retaining the existing extension probe order.
        /// </summary>
        private static (StreamReader? StreamReader, string FileName, StreamSource? Source) GetStreamReaderWithSource(string fileName, string? contentType, Assembly[]? assemblies, string[]? extensions, StreamSource? afterSource, string? fileSystemBaseDirectory = null)
        {
            var result = GetStreamReaderInternal(fileName, contentType, assemblies, afterSource, fileSystemBaseDirectory);
            if (result.StreamReader != null || extensions == null)
                return (result.StreamReader, fileName, result.Source);

            foreach (var ext in extensions)
            {
                var fn = $"{fileName}.{ext}";
                result = GetStreamReaderInternal(fn, contentType, assemblies, afterSource, fileSystemBaseDirectory);
                if (result.StreamReader != null)
                    return (result.StreamReader, fn, result.Source);
            }

            return (null, fileName, null);
        }

        /// <summary>
        /// Gets the specified content from the file system and then <paramref name="contentType"/> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        private static (StreamReader? StreamReader, StreamSource? Source) GetStreamReaderInternal(string fileName, string? contentType, Assembly[]? assemblies, StreamSource? afterSource, string? fileSystemBaseDirectory = null)
        {
            if (string.IsNullOrEmpty(fileName))
                throw new ArgumentNullException(nameof(fileName));

            var fi = new FileInfo(fileName);
            if (afterSource == null && fi.Exists)
                return (new StreamReader(fi.FullName), new StreamSource(0, fi.FullName));

            if (!string.IsNullOrEmpty(contentType))
            {
                fi = new FileInfo(Path.Combine(fileSystemBaseDirectory ?? fi.DirectoryName!, contentType, fi.Name));
                if ((afterSource == null || afterSource.ProbeIndex < 1) && fi.Exists)
                {
                    var source = new StreamSource(1, fi.FullName);
                    if (afterSource == null || !source.HasSameIdentity(afterSource))
                        return (new StreamReader(fi.FullName), source);
                }

                if (assemblies != null)
                {
                    var frn = ConvertFileNameToResourceName(fileName);
                    var ew = string.IsNullOrEmpty(contentType) ? ".{frn}" : $".{contentType}.{frn}";
                    var probeIndex = 2;
                    var probeAssemblies = assemblies.Distinct().ToList();
                    if (!probeAssemblies.Contains(typeof(StreamLocator).Assembly))
                        probeAssemblies.Add(typeof(StreamLocator).Assembly);

                    foreach (var ass in probeAssemblies)
                    {
                        var currentIndex = probeIndex++;
                        if (afterSource != null && currentIndex <= afterSource.ProbeIndex)
                            continue;

                        var rn = ass.GetManifestResourceNames().Where(x => x.EndsWith(ew, StringComparison.InvariantCultureIgnoreCase)).FirstOrDefault();
                        if (rn != null)
                        {
                            var ri = ass.GetManifestResourceInfo(rn);
                            if (ri != null)
                            {
                                var source = new StreamSource(currentIndex, ass, rn);
                                if (afterSource == null || !source.HasSameIdentity(afterSource))
                                    return (new StreamReader(ass.GetManifestResourceStream(rn)!), source);
                            }
                        }
                    }
                }
            }

            return (null, null);
        }

        /// <summary>
        /// Indicates whether the specified <b>Resource</b> content exists within the file system and then <c>Resources</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns><c>true</c> indicates that the <see cref="Stream"/> exists; otherwise, <c>false</c>. Also returns the file name.</returns>
        public static (bool Exists, string FileName) HasResourceStream(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => HasStream(fileName, "Resources", assemblies, extensions);

        /// <summary>
        /// Indicates whether the specified <b>Script</b> content exists within the file system and then <c>Scripts</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns><c>true</c> indicates that the <see cref="Stream"/> exists; otherwise, <c>false</c>. Also returns the file name.</returns>
        public static (bool Exists, string FileName) HasScriptStream(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => HasStream(fileName, "Scripts", assemblies, extensions);

        /// <summary>
        /// Indicates whether the specified <b>Template</b> content exists within the file system and then <c>Templates</c> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="assemblies">Assemblies to use to probe for assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns><c>true</c> indicates that the <see cref="Stream"/> exists; otherwise, <c>false</c>. Also returns the file name.</returns>
        public static (bool Exists, string FileName) HasTemplateStream(string fileName, Assembly[]? assemblies = null, string[]? extensions = null) => HasStream(fileName, "Templates", assemblies, extensions);

        /// <summary>
        /// Indicates whether the specified resource content exists within the file system or the <paramref name="contentType"/> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="contentType">The optional content type name.</param>
        /// <param name="assemblies">The assemblies to use to probe for the assembly resource (in defined sequence).</param>
        /// <param name="extensions">The file extensions to also probe for.</param>
        /// <returns><c>true</c> indicates that the <see cref="Stream"/> exists; otherwise, <c>false</c>. Also returns the file name.</returns>
        public static (bool Exists, string FileName) HasStream(string fileName, string? contentType = null, Assembly[]? assemblies = null, string[]? extensions = null)
        {
            var exists = HasStreamInternal(fileName, contentType, assemblies);
            if (exists || extensions == null)
                return (exists, fileName);

            foreach (var ext in extensions)
            {
                var fn = $"{fileName}.{ext}";
                exists = HasStreamInternal(fn, contentType, assemblies);
                if (exists)
                    return (exists, fn);
            }

            return (exists, fileName);
        }

        /// <summary>
        /// Indicates whether the specified resource content exists within the file system or the <paramref name="contentType"/> folder within the <paramref name="assemblies"/> until found.
        /// </summary>
        private static bool HasStreamInternal(string fileName, string? contentType, Assembly[]? assemblies)
        {
            if (string.IsNullOrEmpty(fileName))
                throw new ArgumentNullException(nameof(fileName));

            var fi = new FileInfo(fileName);
            if (fi.Exists)
                return true;

            if (!string.IsNullOrEmpty(contentType))
            {
                fi = new FileInfo(Path.Combine(fi.DirectoryName, contentType, fi.Name));
                if (fi.Exists)
                    return true;

                if (assemblies != null)
                {
                    var frn = ConvertFileNameToResourceName(fileName);
                    var ew = $".{contentType}.{frn}";
                    foreach (var ass in new List<Assembly>(assemblies) { typeof(StreamLocator).Assembly })
                    {
                        var rn = ass.GetManifestResourceNames().Where(x => x.EndsWith(ew, StringComparison.InvariantCultureIgnoreCase)).FirstOrDefault();
                        if (rn != null)
                            return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Replaces path characters to dot as per resource file notation.
        /// </summary>
        private static string ConvertFileNameToResourceName(string filename) => filename.Replace('/', '.').Replace('\\', '.');

        /// <summary>
        /// Gets (determines) the <see cref="StreamContentType"/> from the <paramref name="fileName"/> extension.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <returns>The corresponding <see cref="StreamContentType"/>.</returns>
        public static StreamContentType GetContentType(string fileName) => new FileInfo(fileName).Extension.ToLowerInvariant() switch
        {
            ".yaml" => StreamContentType.Yaml,
            ".yml" => StreamContentType.Yaml,
            ".json" => StreamContentType.Json,
            ".jsn" => StreamContentType.Json,
            _ => StreamContentType.Unknown
        };
    }
}