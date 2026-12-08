using OnRamp.Test.Config;
using OnRamp.Scripts;
using OnRamp.Utility;
using NUnit.Framework;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies JSON schema generation, metadata validation, and reference compatibility.
    /// </summary>
    [TestFixture]
    public class JsonSchemaGeneratorTest
    {
        /// <summary>
        /// Verifies script references include free-form tags and the gen-once search forms.
        /// </summary>
        [Test]
        public void GenerateScriptOutcomeMetadata()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(CodeGenScript)));
            var properties = document.RootElement.GetProperty("definitions").GetProperty("Generate").GetProperty("properties");
            var tags = properties.GetProperty("tags");
            Assert.That(tags.GetProperty("items").GetProperty("type").GetString(), Is.EqualTo("string"));
            Assert.That(tags.GetProperty("description").GetString(), Does.Contain("case-insensitive"));
            Assert.That(properties.GetProperty("genOncePattern").GetProperty("description").GetString(),
                Does.Contain("**/").And.Contain("archive/*.sql").And.Contain(".."));
        }

        /// <summary>
        /// Verifies existing schema output against the golden file.
        /// </summary>
        [Test]
        public void Generate()
        {
            using var directory = new TestDirectory();
            var fn = Path.Combine(directory.DirectoryPath, "schema.json");

            JsonSchemaGenerator.Generate<EntityConfig>(fn, "Entity Configuration");

            Assert.That(File.Exists(fn), Is.True);
            Assert.That(File.ReadAllText(fn), Is.EqualTo(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Expected", "Schema.json"))));
        }

        /// <summary>
        /// Verifies output uses LF line endings and exactly one trailing newline regardless of OS, for both the file and stream overloads.
        /// </summary>
        [Test]
        public void GenerateDeterministicLineEndings()
        {
            using var directory = new TestDirectory();
            var fn = Path.Combine(directory.DirectoryPath, "schema.json");
            JsonSchemaGenerator.Generate<EntityConfig>(fn);
            var json = File.ReadAllText(fn);

            Assert.That(json, Does.Not.Contain("\r"));
            Assert.That(json, Does.EndWith("}\n").And.Not.EndWith("\n\n"));

            using var ms = new MemoryStream();
            JsonSchemaGenerator.Generate<EntityConfig>(ms);
            Assert.That(System.Text.Encoding.UTF8.GetString(ms.ToArray()), Is.EqualTo(json));
        }

        /// <summary>
        /// Verifies nested and cyclic references, scalar unions, and typed defaults.
        /// </summary>
        [Test]
        public void GenerateNestedReferencesAndDefaults()
        {
            var json = ReferenceGenerationCases.Schema(typeof(CodeGenReferenceConfig));
            Assert.That(ReferenceGenerationCases.Schema(typeof(CodeGenReferenceConfig)), Is.EqualTo(json));
            using var document = JsonDocument.Parse(json);
            var definitions = document.RootElement.GetProperty("definitions");
            Assert.That(definitions.EnumerateObject().Select(x => x.Name), Is.EqualTo(new[] { "CodeGen", "Source", "File", "Column", "Validation" }));

            var root = definitions.GetProperty("CodeGen");
            var source = root.GetProperty("properties").GetProperty("source");
            Assert.That(source.GetProperty("title").GetString(), Is.EqualTo("Interface source."));
            Assert.That(source.GetProperty("description").GetString(), Is.EqualTo("Source details."));
            Assert.That(source.TryGetProperty("$ref", out _), Is.False);
            Assert.That(source.TryGetProperty("type", out _), Is.False);
            Assert.That(source.GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Source"));
            Assert.That(root.GetProperty("required").EnumerateArray().Select(x => x.GetString()), Is.EqualTo(new[] { "source" }));
            Assert.That(definitions.GetProperty("Column").GetProperty("required")[0].GetString(), Is.EqualTo("validation"));
            Assert.That(root.GetProperty("properties").GetProperty("tags").GetProperty("items").GetProperty("type").GetString(), Is.EqualTo("string"));
            Assert.That(Types(root.GetProperty("properties").GetProperty("tags")), Is.EqualTo("array,null"));
            Assert.That(root.GetProperty("properties").GetProperty("tags").GetProperty("default").GetArrayLength(), Is.Zero);
            var secondary = root.GetProperty("properties").GetProperty("secondarySource");
            Assert.That(secondary.GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(secondary.GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Source"));
            Assert.That(secondary.TryGetProperty("$ref", out _), Is.False);
            Assert.That(definitions.GetProperty("File").GetProperty("properties").GetProperty("columns").GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Column"));

            var validation = definitions.GetProperty("Validation").GetProperty("properties");
            foreach (var name in new[] { "min", "max" })
                Assert.That(Types(validation.GetProperty(name)), Is.EqualTo("string,number"));
            Assert.That(validation.GetProperty("min").GetProperty("default").GetDouble(), Is.EqualTo(1.5));
            var options = validation.GetProperty("options");
            Assert.That(Types(options), Is.EqualTo("array,null"));
            Assert.That(Types(options.GetProperty("items")), Is.EqualTo("string,number,boolean"));
            Assert.That(options.GetProperty("default").GetArrayLength(), Is.Zero);

            var defaults = definitions.GetProperty("Source").GetProperty("properties");
            Assert.That(defaults.GetProperty("type").GetProperty("default").GetString(), Is.EqualTo("AzureServiceBus"));
            Assert.That(defaults.GetProperty("enabled").GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.True));
            Assert.That(defaults.GetProperty("disabled").GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.False));
            Assert.That(defaults.GetProperty("count").GetProperty("default").GetInt32(), Is.EqualTo(42));
            Assert.That(defaults.GetProperty("amount").GetProperty("default").GetDecimal(), Is.EqualTo(12.5m));
            Assert.That(defaults.GetProperty("empty").GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(defaults.GetProperty("label").GetProperty("default").GetString(), Is.EqualTo("A|B`C\r\nD"));
            Assert.That(defaults.GetProperty("tags").GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(defaults.GetProperty("tags").EnumerateObject().Count(x => x.Name == "default"), Is.EqualTo(1));
            Assert.That(source.TryGetProperty("default", out _), Is.False);
            AssertReferencesResolve(document.RootElement, document.RootElement);
        }

        /// <summary>
        /// Verifies schema traversal follows the final type in a chained replacement.
        /// </summary>
        [Test]
        public void GenerateSchemaForChainedReplacement()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(FinalEntityConfig)));
            var properties = document.RootElement.GetProperty("definitions").GetProperty("Property").GetProperty("properties");
            Assert.That(properties.GetProperty("sqlName").GetProperty("type").GetString(), Is.EqualTo("string"));
            Assert.That(properties.GetProperty("dbType").GetProperty("type").GetString(), Is.EqualTo("string"));
        }

        /// <summary>
        /// Verifies each property references its effective scoped or global configuration type.
        /// </summary>
        [Test]
        public void GenerateSchemaWithPropertyScopedReplacements()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(ScopedEntityConfig)));
            var definitions = document.RootElement.GetProperty("definitions");
            var properties = definitions.GetProperty("Entity").GetProperty("properties");
            Assert.That(properties.GetProperty("properties").GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/ListProperty"));
            Assert.That(properties.GetProperty("primary").GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/PrimaryProperty"));
            Assert.That(properties.GetProperty("propertyMap").GetProperty("additionalProperties").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/MapProperty"));
            Assert.That(properties.GetProperty("arrayProperties").GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/ListProperty"));
            Assert.That(properties.GetProperty("interfaceProperties").GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/ListProperty"));
            Assert.That(properties.GetProperty("untouched").GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Property"));
            Assert.That(definitions.GetProperty("PrimaryProperty").GetProperty("properties").GetProperty("nested").GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Property"));
            var listType = definitions.GetProperty("ListProperty").GetProperty("properties").GetProperty("type");
            Assert.That(listType.GetProperty("default").GetString(), Is.EqualTo("datetime"));
            Assert.That(listType.GetProperty("enum").EnumerateArray().Select(x => x.GetString()), Does.Contain("datetime"));

            using var chained = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(ScopedGlobalEntityConfig)));
            var chainedProperties = chained.RootElement.GetProperty("definitions").GetProperty("Entity").GetProperty("properties");
            Assert.That(chainedProperties.GetProperty("properties").GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/AlternateListProperty"));
            Assert.That(chainedProperties.GetProperty("primary").GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/FinalPrimaryProperty"));
            Assert.That(chainedProperties.GetProperty("propertyMap").GetProperty("additionalProperties").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/FinalMapProperty"));
            Assert.That(chainedProperties.GetProperty("untouched").GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/GlobalProperty"));

            using var nested = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(NestedScopedEntityConfig)));
            var nestedProperty = nested.RootElement.GetProperty("definitions").GetProperty("PrimaryProperty").GetProperty("properties").GetProperty("nested");
            Assert.That(nestedProperty.GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/MapProperty"));

            using var intermediate = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(ScopedIntermediateEntityConfig)));
            var intermediateProperty = intermediate.RootElement.GetProperty("definitions").GetProperty("Entity").GetProperty("properties").GetProperty("untouched");
            Assert.That(intermediateProperty.GetProperty("allOf")[0].GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/FinalGlobalProperty"));
        }

        /// <summary>
        /// Verifies schemas contain the inherited and appended options for each effective type.
        /// </summary>
        [Test]
        public void GenerateSchemaWithAppendedOptions()
        {
            Assert.That(Options(typeof(EntityConfig)), Is.EqualTo(new[] { "string", "int", "decimal" }));
            Assert.That(Options(typeof(ExtendedEntityConfig)), Is.EqualTo(new[] { "string", "int", "decimal", "datetime" }));
            Assert.That(Options(typeof(FinalEntityConfig)), Is.EqualTo(new[] { "string", "int", "decimal", "datetime", "guid" }));
            Assert.That(Options(typeof(VirtualOptionsEntityConfig)), Is.EqualTo(new[] { "string", "int", "decimal", "datetime" }));

            using var extendedDocument = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(ExtendedEntityConfig)));
            var extendedType = extendedDocument.RootElement.GetProperty("definitions").GetProperty("Property").GetProperty("properties").GetProperty("type");
            Assert.That(extendedType.GetProperty("description").GetString(), Is.EqualTo("Extended database type."));

            static string[] Options(Type rootType)
            {
                using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(rootType));
                return document.RootElement.GetProperty("definitions").GetProperty("Property").GetProperty("properties")
                    .GetProperty("type").GetProperty("enum").EnumerateArray().Select(x => x.GetString()).ToArray();
            }
        }

        /// <summary>
        /// Verifies replacement metadata overrides affect schema descriptions and required properties.
        /// </summary>
        [Test]
        public void GenerateSchemaWithInheritedPropertyMetadataOverrides()
        {
            using var optional = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(OptionalNameEntityConfig)));
            var optionalProperty = optional.RootElement.GetProperty("definitions").GetProperty("Property");
            Assert.That(optionalProperty.GetProperty("properties").GetProperty("name").GetProperty("description").GetString(), Is.EqualTo("An optional property name."));
            Assert.That(optionalProperty.TryGetProperty("required", out _), Is.False);

            using var required = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(RequiredNameEntityConfig)));
            var requiredProperty = required.RootElement.GetProperty("definitions").GetProperty("Property");
            Assert.That(requiredProperty.GetProperty("properties").GetProperty("name").GetProperty("description").GetString(), Is.EqualTo("A required property name."));
            Assert.That(requiredProperty.GetProperty("required").EnumerateArray().Select(x => x.GetString()), Is.EqualTo(new[] { "name" }));
        }

        /// <summary>
        /// Verifies default overrides affect the schema and combine with appended options.
        /// </summary>
        [Test]
        public void GenerateSchemaWithInheritedDefaultOverrides()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(DefaultOverrideEntityConfig)));
            var property = document.RootElement.GetProperty("definitions").GetProperty("Property").GetProperty("properties").GetProperty("type");
            Assert.That(property.GetProperty("default").GetString(), Is.EqualTo("datetime"));
            Assert.That(property.GetProperty("enum").EnumerateArray().Select(x => x.GetString()),
                Is.EqualTo(new[] { "string", "int", "decimal", "datetime" }));

            using var nullDefault = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(NullDefaultOverrideEntityConfig)));
            var nullDefaultProperty = nullDefault.RootElement.GetProperty("definitions").GetProperty("Property").GetProperty("properties").GetProperty("type");
            Assert.That(nullDefaultProperty.GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }

        /// <summary>
        /// Verifies schema references use a replacement's explicit class identity.
        /// </summary>
        [Test]
        public void GenerateSchemaUsesReplacementClassIdentity()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(NamedReplacementEntityConfig)));
            var definitions = document.RootElement.GetProperty("definitions");
            var property = definitions.GetProperty("Entity").GetProperty("properties").GetProperty("properties").GetProperty("items");
            Assert.That(property.GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/DatabaseProperty"));
            Assert.That(definitions.TryGetProperty("Property", out _), Is.False);
            Assert.That(definitions.GetProperty("DatabaseProperty").GetProperty("properties").TryGetProperty("dbType", out _), Is.True);
        }

        /// <summary>
        /// Verifies mandatory collections require presence without changing nullability or array constraints.
        /// </summary>
        [Test]
        public void GenerateMandatoryCollectionsRequirePresenceOnly()
        {
            var json = ReferenceGenerationCases.Schema(typeof(CollectionRequirementsConfig));
            Assert.That(ReferenceGenerationCases.Schema(typeof(CollectionRequirementsConfig)), Is.EqualTo(json));
            using var document = JsonDocument.Parse(json);
            var definition = document.RootElement.GetProperty("definitions").GetProperty("Collections");
            Assert.That(definition.GetProperty("required").EnumerateArray().Select(x => x.GetString()),
                Is.EqualTo(new[] { "requiredObjects", "requiredScalars", "requiredStrings" }));

            var properties = definition.GetProperty("properties");
            foreach (var property in properties.EnumerateObject())
            {
                Assert.That(Types(property.Value), Is.EqualTo("array,null"), property.Name);
                Assert.That(property.Value.GetProperty("default").ValueKind, Is.EqualTo(JsonValueKind.Array), property.Name);
                Assert.That(property.Value.GetProperty("default").GetArrayLength(), Is.Zero, property.Name);
                Assert.That(property.Value.TryGetProperty("minItems", out _), Is.False, property.Name);
            }

            foreach (var name in new[] { "requiredObjects", "optionalObjects" })
                Assert.That(properties.GetProperty(name).GetProperty("items").GetProperty("$ref").GetString(), Is.EqualTo("#/definitions/Source"));
            foreach (var name in new[] { "requiredScalars", "optionalScalars" })
                Assert.That(Types(properties.GetProperty(name).GetProperty("items")), Is.EqualTo("string,number,boolean"));
            foreach (var name in new[] { "requiredStrings", "optionalStrings" })
                Assert.That(Types(properties.GetProperty(name).GetProperty("items")), Is.EqualTo("string"));

            Assert.That(document.RootElement.GetProperty("definitions").GetProperty("Source").TryGetProperty("required", out _), Is.False);
            AssertReferencesResolve(document.RootElement, document.RootElement);
        }

        /// <summary>
        /// Verifies that escaped configuration names produce resolvable references.
        /// </summary>
        [Test]
        public void GenerateEscapedReferences()
        {
            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(EscapedNameRoot)));
            var value = document.RootElement.GetProperty("definitions").GetProperty("Root/~ #").GetProperty("properties").GetProperty("value");
            Assert.That(value.GetProperty("title").GetString(), Is.EqualTo("Recursive root."));
            Assert.That(value.GetProperty("description").GetString(), Is.EqualTo("Reference annotations."));
            Assert.That(value.TryGetProperty("$ref", out _), Is.False);
            AssertReferencesResolve(document.RootElement, document.RootElement);
        }

        /// <summary>
        /// Verifies explicit scalar compatibility and existing inferred mappings.
        /// </summary>
        [TestCaseSource(typeof(ReferenceGenerationCases), nameof(ReferenceGenerationCases.Metadata))]
        public void GenerateScalarMetadata(Type type, string expected)
        {
            if (expected == null)
            {
                var ex = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Schema(type)));
                Assert.That(ex.Message, Does.Contain("Property 'Value'"));
                return;
            }

            using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(type));
            var definitions = document.RootElement.GetProperty("definitions");
            Assert.That(definitions.EnumerateObject().Count(), Is.EqualTo(1));
            var value = definitions.GetProperty("Scalar").GetProperty("properties").GetProperty("value");
            if (value.TryGetProperty("items", out var items))
            {
                Assert.That(Types(value), Is.EqualTo("array,null"));
                Assert.That(value.GetProperty("default").GetArrayLength(), Is.Zero);
                value = items;
            }
            Assert.That(Types(value), Is.EqualTo(expected));
        }

        /// <summary>
        /// Verifies contextual errors for invalid class metadata and unserializable defaults.
        /// </summary>
        [TestCase(typeof(CollisionRoot), "CodeGenClass.Name")]
        [TestCase(typeof(MissingClassRoot), "CodeGenClassAttribute")]
        [TestCase(typeof(NonFiniteDefault), "Property 'Value' has a default")]
        [TestCase(typeof(UnserializableDefault), "Property 'Value' has a default")]
        public void GenerateRejectsInvalidReferencesAndDefaults(Type type, string message)
        {
            var ex = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Schema(type)));
            Assert.That(ex.Message, Does.Contain(message));
            if (type == typeof(NonFiniteDefault) || type == typeof(UnserializableDefault))
                Assert.That(ex.InnerException, Is.Not.Null);
        }

        /// <summary>
        /// Verifies that numeric defaults are serialized independently of the current culture.
        /// </summary>
        [Test]
        public void GenerateDefaultsIndependentlyOfCulture()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                using var document = JsonDocument.Parse(ReferenceGenerationCases.Schema(typeof(CodeGenReferenceConfig)));
                Assert.That(document.RootElement.GetProperty("definitions").GetProperty("Source").GetProperty("properties").GetProperty("amount").GetProperty("default").GetDecimal(), Is.EqualTo(12.5m));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        /// <summary>
        /// Reads a schema type or union as a comma-separated string.
        /// </summary>
        private static string Types(JsonElement element)
        {
            var types = element.GetProperty("type");
            return types.ValueKind == JsonValueKind.Array ? string.Join(",", types.EnumerateArray().Select(x => x.GetString())) : types.GetString();
        }

        /// <summary>
        /// Recursively asserts that every schema reference resolves within the document.
        /// </summary>
        private static void AssertReferencesResolve(JsonElement element, JsonElement root)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name == "$ref")
                    {
                        var reference = Uri.UnescapeDataString(property.Value.GetString());
                        Assert.That(reference, Does.StartWith("#/"));
                        var target = root;
                        foreach (var segment in reference.Substring(2).Split('/'))
                            Assert.That(target.TryGetProperty(segment.Replace("~1", "/").Replace("~0", "~"), out target), Is.True, reference);
                    }
                    else
                        AssertReferencesResolve(property.Value, root);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
                foreach (var item in element.EnumerateArray())
                    AssertReferencesResolve(item, root);
        }
    }
}