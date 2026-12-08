using OnRamp.Config;
using OnRamp.Test.Config;
using OnRamp.Scripts;
using OnRamp.Utility;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies Markdown reference pages, callbacks, and shared metadata validation.
    /// </summary>
    [TestFixture]
    public class MarkdownDocumentationGeneratorTest
    {
        /// <summary>
        /// Verifies heading slugs retain letters and digits, remove punctuation, and preserve each space.
        /// </summary>
        [TestCase("Primary", "primary")]
        [TestCase("Entity Framework", "entity-framework")]
        [TestCase("By-Convention", "by-convention")]
        [TestCase("Foo_Bar", "foo_bar")]
        [TestCase("A (B)", "a-b")]
        [TestCase("Trim Me ", "trim-me")]
        [TestCase("  Trim Me  ", "trim-me")]
        [TestCase("A  B", "a--b")]
        [TestCase("A - B", "a---b")]
        [TestCase("`A` & B!", "a--b")]
        [TestCase("TITLE", "title")]
        [TestCase("\u00c9cole \u4e2d\u6587 \u0661", "\u00e9cole-\u4e2d\u6587-\u0661")]
        [TestCase("\U00010400 \U0001D7D8", "\U00010428-\U0001D7D8")]
        [SetCulture("tr-TR")]
        public void HeadingAnchorsMatchGitHub(string heading, string expected)
        {
            var method = typeof(MarkdownDocumentationGenerator).GetMethod("ToMarkdownAnchor", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { heading }), Is.EqualTo(expected));
        }

        /// <summary>
        /// Verifies category links use heading slugs while the displayed headings remain unchanged.
        /// </summary>
        [Test]
        public void GenerateCategoryAnchors()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<CategoryAnchorConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "Anchors.md"));

            Assert.That(markdown, Does.Contain("[`Entity Framework`](#entity-framework)"));
            Assert.That(markdown, Does.Not.Contain("](#Entity Framework)"));
            Assert.That(markdown, Does.Contain("[`By-Convention`](#by-convention)"));
            Assert.That(markdown, Does.Contain("[`Primary`](#primary)"));
            Assert.That(markdown, Does.Contain("## Entity Framework").And.Contain("## By-Convention"));
        }

        /// <summary>
        /// Provides multi-word and hyphenated categories alongside an inherited single-word category.
        /// </summary>
        [CodeGenClass("Anchors", Title = "Category anchors.")]
        [CodeGenCategory("Entity Framework")]
        [CodeGenCategory("By-Convention")]
        private sealed class CategoryAnchorConfig : ReferenceRoot<CategoryAnchorConfig>
        {
            /// <summary>
            /// Gets or sets a property documented in the multi-word category.
            /// </summary>
            [JsonPropertyName("entityName")]
            [CodeGenProperty("Entity Framework", Title = "The entity name.")]
            public string EntityName { get; set; }
        }

        /// <summary>
        /// Provides CRLFs inside class and property metadata.
        /// </summary>
        [CodeGenClass("EmbeddedLineBreaks", Title = "Embedded line breaks.", Description = "Description one\r\nDescription two", Markdown = "## Details\r\nAdditional text.", ExampleMarkdown = "Example one\r\nExample two")]
        [CodeGenCategory("Primary", Title = "Primary settings.", Description = "Category description one\r\nCategory description two")]
        private sealed class EmbeddedLineBreakConfig : ReferenceRoot<EmbeddedLineBreakConfig>
        {
            /// <summary>
            /// Gets or sets a property with a CRLF description.
            /// </summary>
            [JsonPropertyName("value")]
            [CodeGenProperty("Primary", Title = "The value.", Description = "Property description one\r\nProperty description two")]
            public string Value { get; set; }
        }

        /// <summary>
        /// Provides a Setext heading that collides with a category name.
        /// </summary>
        [CodeGenClass("Setext", Title = "Setext headings.", Markdown = "Usage\n-----")]
        [CodeGenCategory("Usage")]
        [CodeGenCategory("Other")]
        private sealed class SetextHeadingConfig : ReferenceRoot<SetextHeadingConfig>
        {
            /// <summary>
            /// Gets or sets a property documented in the Usage category.
            /// </summary>
            [JsonPropertyName("value")]
            [CodeGenProperty("Usage", Title = "The value.")]
            public string Value { get; set; }
        }

        /// <summary>
        /// Verifies repeated heading slugs receive GitHub's page-order numeric suffixes, including when a suffixed slug already exists.
        /// </summary>
        [Test]
        public void HeadingAnchorsAreUniqueWithinPage()
        {
            var method = typeof(MarkdownDocumentationGenerator).GetMethod("ToUniqueMarkdownAnchor", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var used = new HashSet<string>();
            var anchors = new[] { "Foo", "foo", "Foo-1", "FOO", "Bar" }.Select(x => (string)method.Invoke(null, new object[] { x, used })).ToArray();
            Assert.That(anchors, Is.EqualTo(new[] { "foo", "foo-1", "foo-1-1", "foo-2", "bar" }));
        }

        /// <summary>
        /// Verifies category links account for duplicate categories and collisions with the fixed page headings.
        /// </summary>
        [Test]
        public void GenerateDuplicateCategoryAnchors()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<DuplicateAnchorConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "Duplicates.md"));

            Assert.That(markdown, Does.Contain("[`Property categories`](#property-categories-1)"));
            Assert.That(markdown, Does.Contain("[`Duplicates`](#duplicates-1)"));
            Assert.That(markdown, Does.Contain("[`Entity Framework`](#entity-framework)"));
            Assert.That(markdown, Does.Contain("[`Entity-Framework`](#entity-framework-1)"));
        }

        /// <summary>
        /// Provides categories whose slugs collide with each other and with the generated page headings.
        /// </summary>
        [CodeGenClass("Duplicates", Title = "Duplicates.")]
        [CodeGenCategory("Property categories")]
        [CodeGenCategory("Duplicates")]
        [CodeGenCategory("Entity Framework")]
        [CodeGenCategory("Entity-Framework")]
        private sealed class DuplicateAnchorConfig : ReferenceRoot<DuplicateAnchorConfig>
        {
            /// <summary>
            /// Gets or sets a property documented in the colliding category.
            /// </summary>
            [JsonPropertyName("entityName")]
            [CodeGenProperty("Entity Framework", Title = "The entity name.")]
            public string EntityName { get; set; }
        }

        /// <summary>
        /// Verifies ATX headings are extracted in order, ignoring fenced code, indented code, non-headings and closing sequences.
        /// </summary>
        [Test]
        public void MarkdownHeadingsExtracted()
        {
            var method = typeof(MarkdownDocumentationGenerator).GetMethod("GetMarkdownHeadings", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var markdown = "# One\r\n#NotHeading\n   ## Two ##\n    # Indented code\n```yaml\n# Fenced\n```\n~~~~\n## Fenced too\n~~~\n~~~~\n####### Seven\n###### Six #notclosing\nUsage\n-----\nMulti\nline\n===\n* * *\n- item\n---";
            var headings = ((IEnumerable<string>)method.Invoke(null, new object[] { markdown })).ToArray();
            Assert.That(headings, Is.EqualTo(new[] { "One", "Two", "Six #notclosing", "Usage", "Multi line" }));
        }

        /// <summary>
        /// Verifies Setext headings take part in duplicate anchor allocation.
        /// </summary>
        [Test]
        public void GenerateCategoryAnchorsAfterSetextHeading()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<SetextHeadingConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "Setext.md"));

            Assert.That(markdown, Does.Contain("[`Usage`](#usage-1)"));
        }

        /// <summary>
        /// Verifies category links count headings within the class markdown and example markdown, in page order, excluding fenced code.
        /// </summary>
        [Test]
        public void GenerateCategoryAnchorsAfterEmbeddedHeadings()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<EmbeddedHeadingConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "Embedded.md"));

            Assert.That(markdown, Does.Contain("[`Entity Framework`](#entity-framework-1)"));
            Assert.That(markdown, Does.Contain("[`Usage`](#usage-2)"));
            Assert.That(markdown, Does.Contain("[`Fenced`](#fenced)"));

            using var noExample = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<EmbeddedHeadingConfig>(directory: noExample.DirectoryPath, includeExample: false);
            Assert.That(File.ReadAllText(Path.Combine(noExample.DirectoryPath, "Embedded.md")), Does.Contain("[`Usage`](#usage-1)"));
        }

        /// <summary>
        /// Provides class and example markdown containing headings that collide with category names.
        /// </summary>
        [CodeGenClass("Embedded", Title = "Embedded headings.", Markdown = "## Entity Framework\nOverview.\n```\n# Fenced\n```\n### Usage", ExampleMarkdown = "#### Usage ##\n``` yaml\nx: 1\n```")]
        [CodeGenCategory("Entity Framework")]
        [CodeGenCategory("Usage")]
        [CodeGenCategory("Fenced")]
        private sealed class EmbeddedHeadingConfig : ReferenceRoot<EmbeddedHeadingConfig>
        {
            /// <summary>
            /// Gets or sets a property documented in the colliding category.
            /// </summary>
            [JsonPropertyName("entityName")]
            [CodeGenProperty("Entity Framework", Title = "The entity name.")]
            public string EntityName { get; set; }
        }

        /// <summary>
        /// Verifies output uses LF line endings and exactly one trailing newline regardless of OS, without a byte order mark.
        /// </summary>
        [Test]
        public void GenerateDeterministicLineEndings()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<CategoryAnchorConfig>(directory: directory.DirectoryPath, addBreaksBetweenSections: true);
            var bytes = File.ReadAllBytes(Path.Combine(directory.DirectoryPath, "Anchors.md"));
            var markdown = System.Text.Encoding.UTF8.GetString(bytes);

            Assert.That(bytes[0], Is.Not.EqualTo(0xEF));
            Assert.That(markdown, Does.Not.Contain("\r"));
            Assert.That(markdown, Does.EndWith("\n").And.Not.EndWith("\n\n"));
        }

        /// <summary>
        /// Verifies embedded CRLFs from metadata are normalized along with writer-generated line endings.
        /// </summary>
        [Test]
        public void GenerateNormalizesEmbeddedLineEndings()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<EmbeddedLineBreakConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "EmbeddedLineBreaks.md"));

            Assert.That(markdown, Does.Not.Contain("\r"));
            Assert.That(markdown, Does.Contain("Description one\nDescription two"));
            Assert.That(markdown, Does.Contain("Example one\nExample two"));
            Assert.That(markdown, Does.Contain("Property description one\nProperty description two"));
        }

        /// <summary>
        /// Verifies generated script documentation describes tags and gen-once search scope.
        /// </summary>
        [Test]
        public void GenerateScriptOutcomeDocumentation()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<CodeGenScript>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "Generate.md"));

            Assert.That(markdown, Does.Contain("`tags`").And.Contain("case-insensitive"));
            Assert.That(markdown, Does.Contain("**/").And.Contain("archive/*.sql").And.Contain(".."));
        }

        /// <summary>
        /// Verifies existing Markdown output against the golden files.
        /// </summary>
        [Test]
        public void Generate()
        {
            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<EntityConfig>(directory: directory.DirectoryPath, addBreaksBetweenSections: true);

            var fn = Path.Combine(directory.DirectoryPath, "Entity.md");
            Assert.That(File.Exists(fn), Is.True);
            Assert.That(File.ReadAllText(fn), Is.EqualTo(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Expected", "Entity.md"))));

            fn = Path.Combine(directory.DirectoryPath, "Property.md");
            Assert.That(File.Exists(fn), Is.True);
            Assert.That(File.ReadAllText(fn), Is.EqualTo(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Expected", "Property.md"))));
        }

        /// <summary>
        /// Verifies nested and cyclic child links, custom filenames, defaults, and callback counts.
        /// </summary>
        [Test]
        public void GenerateNestedReferencesWithCallbacks()
        {
            InTemporaryDirectory(directory =>
            {
                var files = new List<string>();
                var properties = new List<string>();
                var filenames = new List<Type>();
                var types = new[] { typeof(CodeGenReferenceConfig), typeof(SourceReferenceConfig), typeof(FileReferenceConfig), typeof(ColumnReferenceConfig), typeof(ValidationReferenceConfig) };
                var expectedProperties = types.SelectMany(t => t.GetProperties().Where(p => p.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), true).Length > 0).Select(p => $"{t.Name}.{p.Name}")).ToArray();
                Dictionary<string, string> first = null;
                for (var invocation = 0; invocation < 2; invocation++)
                {
                    files.Clear();
                    properties.Clear();
                    filenames.Clear();
                    MarkdownDocumentationGenerator.Generate<CodeGenReferenceConfig>(
                        directory: directory,
                        createFileName: (t, a) => { filenames.Add(t); return $"custom-{a.Name}.md"; },
                        propertyData: p =>
                        {
                            properties.Add($"{p.Type.Name}.{p.Property.Name}");
                            if (p.Type == typeof(CodeGenReferenceConfig) && p.Name == "source")
                            {
                                p.Name = "primarySource";
                                p.Psa.Title = "Customized source.";
                                p.Psa.Description = "Customized details.";
                            }

                            if (p.Type == typeof(ValidationReferenceConfig) && p.Name == "min")
                                p.Psa.JsonTypes = new[] { OnRamp.Config.CodeGenJsonType.Number };
                        },
                        fileCreation: files.Add);

                    Assert.That(files, Is.EquivalentTo(new[] { "custom-CodeGen.md", "custom-Source.md", "custom-File.md", "custom-Column.md", "custom-Validation.md" }));
                    Assert.That(properties, Is.EquivalentTo(expectedProperties));
                    Assert.That(filenames, Is.EquivalentTo(types));
                    var output = Directory.GetFiles(directory).ToDictionary(Path.GetFileName, File.ReadAllText);
                    Assert.That(output.Count, Is.EqualTo(5));
                    var root = output["custom-CodeGen.md"];
                    Assert.That(root, Does.Contain("**`primarySource`** | Customized source. The corresponding [`Source`](custom-Source.md) object. [Mandatory]"));
                    Assert.That(root, Does.Contain("Customized details."));
                    Assert.That(root, Does.Contain("`secondarySource` | Optional source. The corresponding [`Source`](custom-Source.md) object."));
                    Assert.That(output["custom-File.md"], Does.Contain("[`Column`](custom-Column.md) collection."));
                    Assert.That(output["custom-Column.md"], Does.Contain("[`Validation`](custom-Validation.md) object."));
                    Assert.That(output["custom-Validation.md"], Does.Contain("[`Validation`](custom-Validation.md) object."));
                    Assert.That(output["custom-Validation.md"], Does.Contain("[`CodeGen`](custom-CodeGen.md) object."));
                    Assert.That(output["custom-Validation.md"], Does.Contain("`min` | Inclusive minimum value. JSON types: `number`. Default: `1.5`."));
                    Assert.That(output["custom-Validation.md"], Does.Contain("Item JSON types: `string`, `number`, `boolean`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `\"AzureServiceBus\"`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `true`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `false`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `42`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `12.5`."));
                    Assert.That(output["custom-Source.md"], Does.Contain("Default: `null`."));
                    var label = output["custom-Source.md"].Split('\n').Single(l => l.StartsWith("`label` | "));
                    Assert.That(label.Count(c => c == '|'), Is.EqualTo(1));
                    Assert.That(label.Count(c => c == '`'), Is.EqualTo(4));
                    Assert.That(label, Does.Contain("\\r\\n"));
                    if (first != null)
                        Assert.That(output, Is.EquivalentTo(first));
                    first = output;
                }
            });
        }

        /// <summary>
        /// Verifies Markdown traversal documents properties introduced by a chained replacement.
        /// </summary>
        [Test]
        public void GenerateMarkdownForChainedReplacement()
        {
            InTemporaryDirectory(directory =>
            {
                MarkdownDocumentationGenerator.Generate<FinalEntityConfig>(directory: directory);
                var propertyPage = File.ReadAllText(Path.Combine(directory, "Property.md"));
                Assert.That(propertyPage, Does.Contain("`sqlName` | The database column name."));
                Assert.That(propertyPage, Does.Contain("**`dbType`** | The database type. [Mandatory]"));
            });
        }

        /// <summary>
        /// Verifies documentation links and pages use the effective type for each scoped property.
        /// </summary>
        [Test]
        public void GenerateMarkdownWithPropertyScopedReplacements()
        {
            InTemporaryDirectory(directory =>
            {
                MarkdownDocumentationGenerator.Generate<ScopedEntityConfig>(directory: directory);
                var entity = File.ReadAllText(Path.Combine(directory, "Entity.md"));
                Assert.That(entity, Does.Contain("[`ListProperty`](ListProperty.md)"));
                Assert.That(entity, Does.Contain("[`PrimaryProperty`](PrimaryProperty.md)"));
                Assert.That(entity, Does.Contain("[`MapProperty`](MapProperty.md)"));
                Assert.That(entity, Does.Contain("[`Property`](Property.md)"));
                Assert.That(File.ReadAllText(Path.Combine(directory, "PrimaryProperty.md")), Does.Contain("`primaryTag`"));
                Assert.That(File.ReadAllText(Path.Combine(directory, "ListProperty.md")), Does.Contain("`listTag`"));
                Assert.That(File.ReadAllText(Path.Combine(directory, "MapProperty.md")), Does.Contain("`mapTag`"));
            });
        }

        /// <summary>
        /// Verifies appended options are included in Markdown and exposed to the property callback.
        /// </summary>
        [Test]
        public void GenerateMarkdownWithAppendedOptions()
        {
            InTemporaryDirectory(directory =>
            {
                string[] options = null;
                MarkdownDocumentationGenerator.Generate<FinalEntityConfig>(directory: directory, propertyData: property =>
                {
                    if (property.Type == typeof(FinalPropertyConfig) && property.Name == "type")
                        options = property.Psa.Options;
                });

                Assert.That(options, Is.EqualTo(new[] { "string", "int", "decimal", "datetime", "guid" }));
                Assert.That(File.ReadAllText(Path.Combine(directory, "Property.md")),
                    Does.Contain("Valid options are: `string`, `int`, `decimal`, `datetime`, `guid`."));
            });
        }

        /// <summary>
        /// Verifies Markdown and property callbacks receive effective inherited metadata.
        /// </summary>
        [Test]
        public void GenerateMarkdownWithInheritedPropertyMetadataOverrides()
        {
            InTemporaryDirectory(directory =>
            {
                string description = null;
                MarkdownDocumentationGenerator.Generate<OptionalNameEntityConfig>(directory: directory, propertyData: property =>
                {
                    if (property.Type == typeof(OptionalNamePropertyConfig) && property.Name == "name")
                        description = property.Psa.Description;
                });

                Assert.That(description, Is.EqualTo("An optional property name."));
                var optional = File.ReadAllText(Path.Combine(directory, "Property.md"));
                Assert.That(optional, Does.Contain("`name` | The property name."));
                Assert.That(optional, Does.Contain("An optional property name."));
                Assert.That(optional, Does.Not.Contain("**`name`**"));
                Assert.That(optional, Does.Not.Contain("[Mandatory]"));

                var requiredDirectory = Path.Combine(directory, "required");
                Directory.CreateDirectory(requiredDirectory);
                MarkdownDocumentationGenerator.Generate<RequiredNameEntityConfig>(directory: requiredDirectory);
                var required = File.ReadAllText(Path.Combine(requiredDirectory, "Property.md"));
                Assert.That(required, Does.Contain("**`name`** | The property name."));
                Assert.That(required, Does.Contain("A required property name."));
                Assert.That(required, Does.Contain("[Mandatory]"));
            });
        }

        /// <summary>
        /// Verifies default overrides are exposed to callbacks and rendered with effective options.
        /// </summary>
        [Test]
        public void GenerateMarkdownWithInheritedDefaultOverrides()
        {
            InTemporaryDirectory(directory =>
            {
                var hasDefault = false;
                object defaultValue = null;
                MarkdownDocumentationGenerator.Generate<DefaultOverrideEntityConfig>(directory: directory, propertyData: property =>
                {
                    if (property.Type == typeof(DefaultOverridePropertyConfig) && property.Name == "type")
                    {
                        hasDefault = property.HasDefaultValue;
                        defaultValue = property.DefaultValue;
                    }
                });

                Assert.That(hasDefault, Is.True);
                Assert.That(defaultValue, Is.EqualTo("datetime"));
                Assert.That(File.ReadAllText(Path.Combine(directory, "Property.md")),
                    Does.Contain("Valid options are: `string`, `int`, `decimal`, `datetime`. Default: `\"datetime\"`."));
            });
        }

        /// <summary>
        /// Verifies invalid append declarations fail reference generation before writing files.
        /// </summary>
        [TestCase(typeof(MissingOptionsEntityConfig), "property named 'Missing'")]
        [TestCase(typeof(UnrestrictedOptionsEntityConfig), "non-empty CodeGenPropertyAttribute.Options")]
        public void InvalidOptionExtensionsFailReferenceGeneration(Type type, string message)
        {
            var schemaError = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Schema(type)));
            Assert.That(schemaError.Message, Does.Contain(message));

            InTemporaryDirectory(directory =>
            {
                var markdownError = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Markdown(type, directory)));
                Assert.That(markdownError.Message, Does.Contain(message));
                Assert.That(Directory.GetFiles(directory), Is.Empty);
            });
        }

        /// <summary>
        /// Verifies scalar metadata documentation and rejection of incompatible declarations.
        /// </summary>
        [TestCaseSource(typeof(ReferenceGenerationCases), nameof(ReferenceGenerationCases.Metadata))]
        public void GenerateScalarMetadata(Type type, string expected)
        {
            InTemporaryDirectory(directory =>
            {
                if (expected == null)
                {
                    var ex = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Markdown(type, directory)));
                    Assert.That(ex.Message, Does.Contain("Property 'Value'"));
                    Assert.That(Directory.GetFiles(directory), Is.Empty);
                    return;
                }

                ReferenceGenerationCases.Markdown(type, directory);
                Assert.That(Directory.GetFiles(directory).Select(Path.GetFileName), Is.EqualTo(new[] { "Scalar.md" }));
                var markdown = File.ReadAllText(Path.Combine(directory, "Scalar.md"));
                Assert.That(markdown, Does.Not.Contain("]("));
                if (type.Name.StartsWith("Inferred"))
                    Assert.That(markdown, Does.Not.Contain("JSON types:"));
                else
                    Assert.That(markdown, Does.Contain($"JSON types: {string.Join(", ", expected.Split(',').Select(t => $"`{t}`"))}."));
            });
        }

        /// <summary>
        /// Verifies invalid class metadata and defaults fail before any pages are generated.
        /// </summary>
        [TestCase(typeof(CollisionRoot), "CodeGenClass.Name")]
        [TestCase(typeof(MissingClassRoot), "CodeGenClassAttribute")]
        [TestCase(typeof(NonFiniteDefault), "Property 'Value' has a default")]
        [TestCase(typeof(UnserializableDefault), "Property 'Value' has a default")]
        public void GenerateRejectsInvalidReferencesAndDefaults(Type type, string message)
        {
            InTemporaryDirectory(directory =>
            {
                var ex = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Markdown(type, directory)));
                Assert.That(ex.Message, Does.Contain(message));
                Assert.That(Directory.GetFiles(directory), Is.Empty);
                if (type == typeof(NonFiniteDefault) || type == typeof(UnserializableDefault))
                    Assert.That(ex.InnerException, Is.Not.Null);
            });
        }

        /// <summary>
        /// Verifies numeric default documentation is independent of the current culture.
        /// </summary>
        [Test]
        public void GenerateDefaultsIndependentlyOfCulture()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                InTemporaryDirectory(directory =>
                {
                    ReferenceGenerationCases.Markdown(typeof(CodeGenReferenceConfig), directory);
                    Assert.That(File.ReadAllText(Path.Combine(directory, "Source.md")), Does.Contain("Default: `12.5`."));
                });
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        /// <summary>
        /// Runs a test in a unique temporary directory and removes its generated files.
        /// </summary>
        private static void InTemporaryDirectory(Action<string> action)
        {
            using var directory = new TestDirectory();
            action(directory.DirectoryPath);
        }
    }
}