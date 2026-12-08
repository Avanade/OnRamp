// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using OnRamp.Config;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;

namespace OnRamp.Utility
{
    /// <summary>
    /// Represents a <c>Markdown</c> documentation file <see cref="Generate">generator</see>.
    /// </summary>
    /// <remarks>Uses the <i>code-generation</i> attributes (<see cref="CodeGenClassAttribute"/>, <see cref="CodeGenCategoryAttribute"/>, <see cref="CodeGenPropertyAttribute"/>, <see cref="CodeGenPropertyCollectionAttribute"/>, <see cref="CodeGenPropertyMapAttribute"/> and <see cref="CodeGenOverridePropertyAttribute"/>) and <see cref="System.ComponentModel.DefaultValueAttribute"/> as the documentation content source. Follows configuration objects, collections and maps once per type, including cycles, without constructing or preparing configurations.</remarks>
    public static class MarkdownDocumentationGenerator
    {
        /// <summary>
        /// Generates <c>Markdown</c> for each <see cref="Type"/> (recursively) from the specified root <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The root <see cref="Type"/> to derive the schema from.</typeparam>
        /// <param name="createFileName">The function to create the file name; defaults to '<c>Xxx.md</c>' where 'Xxx' is the <see cref="CodeGenClassAttribute.Name"/>.</param>
        /// <param name="directory">The directory in which to create the markdown files; defaults to <see cref="Environment.CurrentDirectory"/>.</param>
        /// <param name="includeExample">Indicates whether to include the <see cref="CodeGenClassAttribute.Markdown"/> in the file.</param>
        /// <param name="addBreaksBetweenSections">Indicates whether to include additional breaks (<c>&lt;br/&gt;</c>) between sections.</param>
        /// <param name="tableTitleTextSplitHtml">The HTML that will be used to split the title and text content within the table output.</param>
        /// <param name="propertyData">The action invoked for every documented property on each generated page to optionally manipulate the <see cref="MarkdownDocumentationGeneratorPropertyData"/> before writing.</param>
        /// <param name="fileCreation">The action invoked once per generated page to optionally perform other work, such as logging, on file create.</param>
        public static void Generate<T>(Func<Type, CodeGenClassAttribute, string>? createFileName = null, string? directory = null, bool includeExample = true, bool addBreaksBetweenSections = false, string? tableTitleTextSplitHtml = "<br/>&dagger; ", Action<MarkdownDocumentationGeneratorPropertyData>? propertyData = null, Action<string>? fileCreation = null) where T : ConfigBase, IRootConfig
        {
            var typeMap = ConfigTypeMap.Create(typeof(T));
            ReferenceGeneration.FindTypes(typeof(T), typeMap);
            var fileNames = new Dictionary<Type, string>();
            WriteObject(typeof(T), typeMap, GetFileName, directory ?? Environment.CurrentDirectory, includeExample, addBreaksBetweenSections, tableTitleTextSplitHtml, propertyData, fileCreation, new HashSet<Type>());

            string GetFileName(Type type, CodeGenClassAttribute csa)
            {
                if (!fileNames.TryGetValue(type, out var name))
                {
                    name = createFileName == null ? $"{csa.Name}.md" : createFileName(type, csa);
                    if (name == null)
                        throw new InvalidOperationException("The createFileName function must not return a null.");

                    fileNames.Add(type, name);
                }

                return name;
            }
        }

        /// <summary>
        /// Converts heading text to a GitHub-compatible anchor without collapsing spaces or hyphens.
        /// </summary>
        internal static string ToMarkdownAnchor(string heading)
        {
            var text = heading.Trim().ToLowerInvariant();
            var anchor = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsLetterOrDigit(text, i))
                {
                    anchor.Append(text[i]);
                    if (char.IsHighSurrogate(text[i]))
                        anchor.Append(text[++i]);
                }
                else if (text[i] is ' ' or '-' or '_')
                    anchor.Append(text[i] == ' ' ? '-' : text[i]);
            }

            return anchor.ToString();
        }

        /// <summary>
        /// Gets the GitHub-compatible anchor for the next <paramref name="heading"/> on a page, appending <c>-1</c>, <c>-2</c>, etc. when the slug has already been used by an earlier heading.
        /// </summary>
        /// <param name="heading">The heading text.</param>
        /// <param name="used">The anchors already used by earlier headings on the same page; updated with the returned anchor.</param>
        /// <returns>The unique anchor.</returns>
        internal static string ToUniqueMarkdownAnchor(string heading, HashSet<string> used)
        {
            var slug = ToMarkdownAnchor(heading);
            var anchor = slug;
            for (var i = 1; !used.Add(anchor); i++)
                anchor = $"{slug}-{i}";

            return anchor;
        }

        /// <summary>
        /// Gets the ATX and Setext heading text within the <paramref name="markdown"/>, in order, ignoring fenced and indented code blocks.
        /// </summary>
        /// <param name="markdown">The markdown text.</param>
        /// <returns>The heading text, with any closing <c>#</c> sequence removed.</returns>
        internal static IEnumerable<string> GetMarkdownHeadings(string? markdown)
        {
            if (string.IsNullOrEmpty(markdown))
                yield break;

            string? fence = null;
            var paragraph = new List<string>();
            foreach (var raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var indent = raw.Length - raw.TrimStart(' ').Length;
                if (indent > 3)
                {
                    paragraph.Clear();
                    continue;
                }

                var line = raw.Trim();
                if (fence != null)
                {
                    if (line.StartsWith(fence) && line.TrimStart(fence[0]).Length == 0)
                        fence = null;

                    paragraph.Clear();
                    continue;
                }

                if (line.StartsWith("```") || line.StartsWith("~~~"))
                {
                    fence = new string(line[0], line.Length - line.TrimStart(line[0]).Length);
                    paragraph.Clear();
                    continue;
                }

                var level = line.Length - line.TrimStart('#').Length;
                if (level >= 1 && level <= 6 && (line.Length == level || line[level] == ' ' || line[level] == '\t'))
                {
                    var text = line[level..].Trim();
                    var closing = text.TrimEnd('#');
                    if (closing.Length == 0 || closing.EndsWith(' ') || closing.EndsWith('\t'))
                        text = closing.Trim();

                    yield return text;
                    paragraph.Clear();
                    continue;
                }

                if (line.Length > 0 && (line.All(c => c == '-') || line.All(c => c == '=')))
                {
                    if (paragraph.Count > 0)
                        yield return string.Join(" ", paragraph);

                    paragraph.Clear();
                    continue;
                }

                if (line.Length == 0)
                    paragraph.Clear();
                else if (line.All(c => c == '*' || c == '_' || c == '-' || c == ' ' || c == '\t') || IsMarkdownBlockStart(line))
                    paragraph.Clear();
                else
                    paragraph.Add(line);
            }
        }

        /// <summary>
        /// Determines whether a line starts a Markdown block that cannot be part of a Setext heading.
        /// </summary>
        private static bool IsMarkdownBlockStart(string line)
        {
            if (line.StartsWith('>') || line.Length > 1 && (line[0] == '-' || line[0] == '+' || line[0] == '*') && char.IsWhiteSpace(line[1]))
                return true;

            var index = 0;
            while (index < line.Length && char.IsDigit(line[index]))
                index++;

            return index > 0 && index + 1 < line.Length && (line[index] == '.' || line[index] == ')') && char.IsWhiteSpace(line[index + 1]);
        }

        /// <summary>
        /// Writes the markdown for the object.
        /// </summary>
        private static void WriteObject(Type type, ConfigTypeMap typeMap, Func<Type, CodeGenClassAttribute, string> createFileName, string directory, bool includeExample, bool addBreaksBetweenSections, string? tableTitleTextSplitHtml, Action<MarkdownDocumentationGeneratorPropertyData>? propertyData, Action<string>? fileCreation, HashSet<Type> visited)
        {
            if (!visited.Add(type))
                return;

            var csa = ReferenceGeneration.GetClass(type);
            // Get file name and create.
            var fn = createFileName(type, csa) ?? throw new InvalidOperationException("The createFileName function must not return a null.");
            fileCreation?.Invoke(fn);
            var path = new FileInfo(Path.Combine(directory, fn)).FullName;
            using var tw = new StringWriter { NewLine = "\n" };

            // Get all the properties prior to write.
            var pdlist = new List<MarkdownDocumentationGeneratorPropertyData>();
            var properties = new Dictionary<MarkdownDocumentationGeneratorPropertyData, ReferenceGeneration.Property>();
            var propertyMetadata = ConfigPropertyMetadata.Resolve(type);
            foreach (var pi in ReferenceGeneration.GetProperties(type))
            {
                var jpa = pi.GetCustomAttribute<JsonPropertyNameAttribute>();
                if (jpa == null)
                    continue;

                var pd = new MarkdownDocumentationGeneratorPropertyData
                {
                    Type = type,
                    Class = csa,
                    Name = jpa.Name ?? StringConverter.ToCamelCase(pi.Name),
                    Property = pi,
                    Psa = pi.GetCustomAttribute<CodeGenPropertyAttribute>()
                };
                pd.Pcsa = pi.GetCustomAttribute<CodeGenPropertyCollectionAttribute>();
                pd.Pmsa = pi.GetCustomAttribute<CodeGenPropertyMapAttribute>();
                (pd.Psa, pd.Pcsa, pd.Pmsa) = propertyMetadata.Apply(pi, pd.Psa, pd.Pcsa, pd.Pmsa);
                var defaultValue = propertyMetadata.GetDefaultValue(pi);
                pd.HasDefaultValue = defaultValue.IsSpecified;
                pd.DefaultValue = defaultValue.Value;

                if (pd.Psa == null)
                {
                    pd.Category = pd.Pcsa?.Category ?? pd.Pmsa?.Category
                        ?? throw new InvalidOperationException($"Type '{type.Name}' Property '{pi.Name}' does not have a required property shape attribute.");
                }
                else
                    pd.Category = pd.Psa.Category;

                propertyData?.Invoke(pd);

                pdlist.Add(pd);
                properties.Add(pd, ReferenceGeneration.GetProperty(type, pd.Property!, pd.Psa, pd.Pcsa, pd.Pmsa, typeMap, (pd.HasDefaultValue, pd.DefaultValue)));
            }

            var title = csa.Title;
            if (title != null && title.EndsWith('.'))
                title = title[..^1];

            tw.WriteLine($"# {title}");
            tw.WriteLine();
            tw.WriteLine(csa.Description);
            if (!string.IsNullOrEmpty(csa.Markdown))
            {
                tw.WriteLine();
                tw.WriteLine(csa.Markdown);
            }

            tw.WriteLine();
            if (addBreaksBetweenSections)
            {
                tw.WriteLine("<br/>");
                tw.WriteLine();
            }

            if (includeExample && !string.IsNullOrEmpty(csa.ExampleMarkdown))
            {
                tw.WriteLine("## Example");
                tw.WriteLine();
                tw.WriteLine(csa.ExampleMarkdown);
                tw.WriteLine();
                if (addBreaksBetweenSections)
                {
                    tw.WriteLine("<br/>");
                    tw.WriteLine();
                }
            }

            var cats = ConfigCategories.Resolve(type).ToList();

            if (cats.Count > 1)
            {
                // Anchors are allocated in page order across all headings (including those within the class markdown), matching GitHub's duplicate-heading numbering.
                var usedAnchors = new HashSet<string>(StringComparer.Ordinal);
                ToUniqueMarkdownAnchor(title ?? string.Empty, usedAnchors);
                foreach (var heading in GetMarkdownHeadings(csa.Markdown))
                    ToUniqueMarkdownAnchor(heading, usedAnchors);

                if (includeExample && !string.IsNullOrEmpty(csa.ExampleMarkdown))
                {
                    ToUniqueMarkdownAnchor("Example", usedAnchors);
                    foreach (var heading in GetMarkdownHeadings(csa.ExampleMarkdown))
                        ToUniqueMarkdownAnchor(heading, usedAnchors);
                }

                ToUniqueMarkdownAnchor("Property categories", usedAnchors);
                var anchors = cats.Select(cat => ToUniqueMarkdownAnchor(cat.Category, usedAnchors)).ToList();

                tw.WriteLine("## Property categories");
                tw.WriteLine($"The `{csa.Name}` object supports a number of properties that control the generated code output. These properties are separated into a series of logical categories.");
                tw.WriteLine();
                tw.WriteLine("Category | Description");
                tw.WriteLine("-|-");

                for (var i = 0; i < cats.Count; i++)
                {
                    tw.WriteLine($"[`{cats[i].Category}`](#{anchors[i]}) | {cats[i].Title}");
                }

                tw.WriteLine();
                tw.WriteLine("The properties with a bold name are those that are more typically used (considered more important).");
                tw.WriteLine();
                if (addBreaksBetweenSections)
                {
                    tw.WriteLine("<br/>");
                    tw.WriteLine();
                }
            }
            else
            {
                tw.WriteLine("## Properties");
                tw.WriteLine($"The `{csa.Name}` object supports a number of properties that control the generated code output. The following properties with a bold name are those that are more typically used (considered more important).");
                tw.WriteLine();
            }

            foreach (var cat in cats)
            {
                if (cats.Count() > 1)
                {
                    tw.WriteLine($"## {cat.Category}");
                    tw.Write(cat.Title);
                    if (cat.Description != null)
                        tw.Write($" {cat.Description}");

                    tw.WriteLine();
                    tw.WriteLine();
                }

                tw.WriteLine("Property | Description");
                tw.WriteLine("-|-");

                foreach (var p in pdlist.Where(x => x.Category == cat.Category))
                {
                    var reference = properties[p];
                    string? childText = null;
                    if (reference.ChildType != null)
                    {
                        var childClass = ReferenceGeneration.GetClass(reference.ChildType);
                        var childFile = createFileName(reference.ChildType, childClass);
                        childText = reference.Shape switch
                        {
                            ReferenceGeneration.Shape.Map => $"A string-keyed map of [`{childClass.Name}`]({childFile}) objects.",
                            ReferenceGeneration.Shape.Sequence => $"The corresponding [`{childClass.Name}`]({childFile}) collection.",
                            _ => $"The corresponding [`{childClass.Name}`]({childFile}) object."
                        };
                    }

                    var declared = p.Psa?.JsonTypes ?? p.Pcsa?.ItemJsonTypes;
                    var scalarText = declared == null ? null : $"{(p.Psa == null ? "Item JSON types" : "JSON types")}: {string.Join(", ", reference.JsonTypes!.Select(x => $"`{x}`"))}.";
                    if (p.Psa != null)
                    {
                        var propertyTitle = p.Psa.Title;
                        if (childText != null)
                            propertyTitle = propertyTitle == null ? childText : $"{propertyTitle} {childText}";

                        WriteTableItem(tw, p.Name, propertyTitle, p.Psa.Description, null, p.Psa.IsMandatory, p.Psa.IsImportant, tableTitleTextSplitHtml, p.Psa.Options, scalarText, reference.DefaultJson);
                    }
                    else if (reference.Shape == ReferenceGeneration.Shape.Sequence)
                        WriteTableItem(tw, p.Name, childText ?? p.Pcsa!.Title, p.Pcsa!.Description, p.Pcsa.Markdown, p.Pcsa.IsMandatory, p.Pcsa.IsImportant, tableTitleTextSplitHtml, scalarTypes: scalarText, defaultJson: reference.DefaultJson);
                    else
                    {
                        var propertyTitle = p.Pmsa!.Title;
                        if (childText != null)
                            propertyTitle = propertyTitle == null ? childText : $"{propertyTitle} {childText}";

                        WriteTableItem(tw, p.Name, propertyTitle, p.Pmsa.Description, p.Pmsa.Markdown, p.Pmsa.IsMandatory, p.Pmsa.IsImportant, tableTitleTextSplitHtml, defaultJson: reference.DefaultJson);
                    }
                }

                tw.WriteLine();

                if (addBreaksBetweenSections && cats.Last() != cat)
                {
                    tw.WriteLine("<br/>");
                    tw.WriteLine();
                }
            }

            // Deterministic output: LF line endings and exactly one trailing newline, UTF-8 without BOM (as per File.CreateText).
            var content = tw.ToString().Replace("\r\n", "\n").Replace('\r', '\n');
            File.WriteAllText(path, content.TrimEnd('\n') + "\n", new UTF8Encoding(false));

            foreach (var p in pdlist)
            {
                var childType = properties[p].ChildType;
                if (childType != null)
                    WriteObject(childType, typeMap, createFileName, directory, includeExample, addBreaksBetweenSections, tableTitleTextSplitHtml, propertyData, fileCreation, visited);
            }
        }

        /// <summary>
        /// Write the table line.
        /// </summary>
        private static void WriteTableItem(TextWriter tw, string? name, string? title, string? description = null, string? markdown = null, bool isMandatory = false, bool isImportant = false, string? tableTitleTextSplitHtml = null, string[]? options = null, string? scalarTypes = null, string? defaultJson = null)
        {
            if (isMandatory || isImportant)
                tw.Write("**");

            tw.Write($"`{name}`");

            if (isMandatory || isImportant)
                tw.Write("**");

            tw.Write($" | {title}");

            if (options != null)
            {
                tw.Write(" Valid options are: ");
                var isFirst = true;
                foreach (var o in options)
                {
                    if (isFirst)
                        isFirst = false;
                    else
                        tw.Write(", ");

                    tw.Write($"`{o}`");
                }

                tw.Write(".");
            }

            if (isMandatory)
                tw.Write(" [Mandatory]");

            if (scalarTypes != null)
                tw.Write($" {scalarTypes}");

            if (defaultJson != null)
                tw.Write($" Default: `{defaultJson.Replace("|", "&#124;").Replace("`", "&#96;")}`.");
            
            if (description != null)
                tw.Write($"{tableTitleTextSplitHtml ?? " "}{description}");

            if (markdown != null)
                tw.Write($"<br/><br/>{markdown}");

            tw.WriteLine();
        }
    }

    /// <summary>
    /// Provides the property data used for the markdown schema generation.
    /// </summary>
    public class MarkdownDocumentationGeneratorPropertyData
    {
        /// <summary>
        /// Gets or sets the parent <see cref="Type"/>
        /// </summary>
        public Type? Type { get; set; }

        /// <summary>
        /// Gets or sets the parent <see cref="CodeGenClassAttribute"/>.
        /// </summary>
        public CodeGenClassAttribute? Class { get; set; }

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Gets or sets the <see cref="PropertyInfo"/>.
        /// </summary>
        public PropertyInfo? Property { get; set; }

        /// <summary>
        /// Gets or sets the category name.
        /// </summary>
        public string? Category { get; set; }

        /// <summary>
        /// Gets or sets the <see cref="CodeGenPropertyAttribute"/>.
        /// </summary>
        public CodeGenPropertyAttribute? Psa { get; set; }

        /// <summary>
        /// Gets or sets the <see cref="CodeGenPropertyCollectionAttribute"/>.
        /// </summary>
        public CodeGenPropertyCollectionAttribute? Pcsa { get; set; }

        /// <summary>
        /// Gets or sets the map property metadata.
        /// </summary>
        public CodeGenPropertyMapAttribute? Pmsa { get; set; }

        /// <summary>
        /// Indicates whether the effective metadata declares a default value.
        /// </summary>
        public bool HasDefaultValue { get; set; }

        /// <summary>
        /// Gets or sets the effective default value, including null when explicitly declared.
        /// </summary>
        public object? DefaultValue { get; set; }
    }
}