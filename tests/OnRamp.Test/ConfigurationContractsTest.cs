using NUnit.Framework;
using OnRamp.Config;
using OnRamp.Test.Config;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies configuration default factories, type relationships, preparation, and property access.
    /// </summary>
    [TestFixture]
    public class ConfigurationContractsTest
    {
        /// <summary>
        /// Verifies every default factory is evaluated lazily and exactly once when required.
        /// </summary>
        [Test]
        public void DefaultFactoriesAreLazyAcrossAllSupportedTypes()
        {
            var calls = 0;
            Assert.That(ConfigBase.DefaultWhereNull("present", () => { calls++; return "fallback"; }), Is.EqualTo("present"));
            Assert.That(ConfigBase.DefaultWhereNull((int?)0, () => { calls++; return 7; }), Is.Zero);
            Assert.That(ConfigBase.DefaultWhereNull((decimal?)0m, () => { calls++; return 1.5m; }), Is.Zero);
            Assert.That(ConfigBase.DefaultWhereNull((bool?)false, () => { calls++; return true; }), Is.False);
            Assert.That(calls, Is.Zero);
            Assert.That(ConfigBase.DefaultWhereNull((string)null, () => { calls++; return "fallback"; }), Is.EqualTo("fallback"));
            Assert.That(ConfigBase.DefaultWhereNull((int?)null, () => { calls++; return 7; }), Is.EqualTo(7));
            Assert.That(ConfigBase.DefaultWhereNull((decimal?)null, () => { calls++; return 1.5m; }), Is.EqualTo(1.5m));
            Assert.That(ConfigBase.DefaultWhereNull((bool?)null, () => { calls++; return true; }), Is.True);
            Assert.That(calls, Is.EqualTo(4));
        }

        /// <summary>
        /// Verifies missing factories are rejected only when a fallback is needed.
        /// </summary>
        [Test]
        public void NullDefaultFactoriesFailOnlyWhenNeeded()
        {
            Assert.That(ConfigBase.DefaultWhereNull("present", null), Is.EqualTo("present"));
            Assert.That(ConfigBase.DefaultWhereNull((int?)1, null), Is.EqualTo(1));
            Assert.That(ConfigBase.DefaultWhereNull((decimal?)1m, null), Is.EqualTo(1m));
            Assert.That(ConfigBase.DefaultWhereNull((bool?)false, null), Is.False);
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.DefaultWhereNull((string)null, null))).ParamName, Is.EqualTo("defaultValue"));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.DefaultWhereNull((int?)null, null))).ParamName, Is.EqualTo("defaultValue"));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.DefaultWhereNull((decimal?)null, null))).ParamName, Is.EqualTo("defaultValue"));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.DefaultWhereNull((bool?)null, null))).ParamName, Is.EqualTo("defaultValue"));
        }

        /// <summary>
        /// Verifies integer and decimal comparison helpers distinguish null, equal, and unequal values.
        /// </summary>
        [TestCase(null, 2, true)]
        [TestCase(2, 2, true)]
        [TestCase(1, 2, false)]
        public void NumericComparisonsHandleNullAndEquality(int? value, int other, bool nullOrEqual)
        {
            Assert.That(ConfigBase.CompareNullOrValue(value, other), Is.EqualTo(nullOrEqual));
            Assert.That(ConfigBase.CompareNullOrValue((decimal?)value, other), Is.EqualTo(nullOrEqual));
        }

        /// <summary>
        /// Verifies open and closed generic base types are recognized without accepting unrelated types.
        /// </summary>
        [TestCase(typeof(ConfigBase), typeof(EntityConfig), true)]
        [TestCase(typeof(ConfigRootBase<>), typeof(EntityConfig), true)]
        [TestCase(typeof(ConfigBase<,>), typeof(PropertyConfig), true)]
        [TestCase(typeof(EntityConfig), typeof(EntityConfig), true)]
        [TestCase(typeof(ConfigRootBase<>), typeof(PropertyConfig), false)]
        [TestCase(typeof(ConfigBase), typeof(string), false)]
        public void SubclassDetectionHandlesGenericHierarchy(Type baseType, Type type, bool expected) =>
            Assert.That(ConfigBase.IsSubclassOfBaseType(baseType, type), Is.EqualTo(expected));

        /// <summary>
        /// Verifies missing type arguments are rejected with contextual parameter names.
        /// </summary>
        [Test]
        public void SubclassDetectionRejectsNullTypes()
        {
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.IsSubclassOfBaseType(null, typeof(EntityConfig)))).ParamName, Is.EqualTo("baseType"));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => ConfigBase.IsSubclassOfBaseType(typeof(ConfigBase), null))).ParamName, Is.EqualTo("type"));
        }

        /// <summary>
        /// Verifies preparation assigns root and parent links and applies child defaults without duplicating items.
        /// </summary>
        [Test]
        public async Task PreparationConnectsHierarchyAndIsRepeatable()
        {
            var property = new PropertyConfig { Name = "Age" };
            var root = new EntityConfig { Name = "Person", Properties = new List<PropertyConfig> { property } };
            await root.PrepareAsync(root, root);
            await root.PrepareAsync(root, root);
            Assert.That(root.Root, Is.SameAs(root));
            Assert.That(root.Parent, Is.SameAs(root));
            Assert.That(root.Properties.Count, Is.EqualTo(1));
            Assert.That(root.Properties[0], Is.SameAs(property));
            Assert.That(property.Root, Is.SameAs(root));
            Assert.That(property.Parent, Is.SameAs(root));
            Assert.That(property.Type, Is.EqualTo("string"));
            Assert.That(property.BuildFullyQualifiedName("Type"), Is.EqualTo("Property(Name='Age').Type"));
        }

        /// <summary>
        /// Verifies absent child collections become empty during explicit preparation.
        /// </summary>
        [Test]
        public async Task PreparationInitializesNullCollections()
        {
            var root = new EntityConfig { Name = "Person" };
            await root.PrepareAsync(root, root);
            Assert.That(root.Properties, Is.Not.Null.And.Empty);
        }

        /// <summary>
        /// Verifies added children are prepared once per pass alongside base-prepared children.
        /// </summary>
        [Test]
        public async Task ChildPreparationHelperReusesBasePreparationAndPreparesNewChildren()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[{\"name\":\"Listed\"}],\"primary\":{\"name\":\"Existing\"},\"additional\":{\"name\":\"Added\"},\"propertyMap\":{\"one\":{\"name\":\"Mapped\"}},\"branch\":{\"leaf\":{\"label\":\"Nested\"}}}";
            var root = JsonSerializer.Deserialize<ChildPreparingEntityConfig>(json, OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ChildPreparingEntityConfig)))!;
            var listed = (ChildPreparationTrackingPropertyConfig)root.Properties![0];
            var existing = (ChildPreparationTrackingPropertyConfig)root.Primary!;
            var added = (ChildPreparationTrackingPropertyConfig)root.Additional!;
            var mapped = (ChildPreparationTrackingPropertyConfig)root.PropertyMap!["one"];
            var branch = root.Branch!;
            var leaf = branch.Leaf!;

            await root.PrepareAsync(root, root);

            foreach (var child in new[] { listed, existing, added, mapped })
            {
                Assert.That(child.PrepareCalls, Is.EqualTo(1));
                Assert.That(child.Root, Is.SameAs(root));
                Assert.That(child.Parent, Is.SameAs(root));
                Assert.That(child.Type, Is.EqualTo("string"));
            }
            Assert.That(root.Additional, Is.SameAs(added));
            Assert.That(branch.Root, Is.SameAs(root));
            Assert.That(branch.Parent, Is.SameAs(root));
            Assert.That(leaf.Root, Is.SameAs(root));
            Assert.That(leaf.Parent, Is.SameAs(branch));
            Assert.That(leaf.PrepareCalls, Is.EqualTo(1));

            await root.PrepareAsync(root, root);
            foreach (var child in new[] { listed, existing, added, mapped })
                Assert.That(child.PrepareCalls, Is.EqualTo(2));
            Assert.That(leaf.PrepareCalls, Is.EqualTo(2));

            added.Type = "invalid";
            var error = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(error.Message, Does.Contain("Value 'invalid' is invalid"));
        }

        /// <summary>
        /// Verifies nulls, missing context, and incompatible child contexts are handled explicitly.
        /// </summary>
        [Test]
        public async Task ChildPreparationHelperChecksContextAndPreservesNull()
        {
            var root = new ChildPreparingEntityConfig { Name = "Person" };
            Assert.That(await root.PrepareOneAsync<PropertyConfig>(null), Is.Null);
            var missingRoot = Assert.ThrowsAsync<InvalidOperationException>(asyncCode: () => root.PrepareOneAsync(new PropertyConfig { Name = "Child" }));
            Assert.That(missingRoot.Message, Does.Contain("must have a root"));

            await root.PrepareAsync(root, root);
            Assert.That(root.Additional, Is.Null);
            var wrongRoot = Assert.ThrowsAsync<InvalidOperationException>(asyncCode: () => root.PrepareOneAsync(new ChildWithDifferentRootConfig()));
            Assert.That(wrongRoot.Message, Does.Contain("requires root type"));
            var wrongParent = Assert.ThrowsAsync<InvalidOperationException>(asyncCode: () => root.PrepareOneAsync(new ChildWithDifferentParentConfig()));
            Assert.That(wrongParent.Message, Does.Contain("requires parent type"));

            var child = new ChildPreparationTrackingPropertyConfig { Name = "Child" };
            Assert.That(await root.PrepareOneAsync(child), Is.SameAs(child));
            Assert.That(child.Root, Is.SameAs(root));
            Assert.That(child.Parent, Is.SameAs(root));
            await root.PrepareOneAsync(child);
            Assert.That(child.PrepareCalls, Is.EqualTo(2));
        }

        /// <summary>
        /// Verifies a failed explicit re-preparation does not leave a child marked as successfully prepared.
        /// </summary>
        [Test]
        public async Task ChildPreparationHelperRetriesAfterFailedPreparation()
        {
            var root = new RetryChildRootConfig { Name = "Person", Child = new FailSecondChildConfig { Name = "Child" } };
            await root.PrepareAsync(root, root);
            Assert.That(root.Child.Attempts, Is.EqualTo(3));
        }

        /// <summary>
        /// Verifies changing the parent context requires another preparation in the same pass.
        /// </summary>
        [Test]
        public async Task ChildPreparationHelperRepreparesWhenContextChanges()
        {
            var root = new ReparentChildRootConfig { Name = "Person", Child = new ChildPreparationTrackingPropertyConfig { Name = "Child" } };
            await root.PrepareAsync(root, root);
            Assert.That(root.Child.PrepareCalls, Is.EqualTo(2));
            Assert.That(root.Child.Parent, Is.SameAs(root));
        }

        /// <summary>
        /// Verifies recursive child preparation fails instead of recursing indefinitely.
        /// </summary>
        [Test]
        public void ChildPreparationHelperRejectsCycles()
        {
            var root = new ChildPreparationCycleRoot();
            root.Child = root;
            var error = Assert.ThrowsAsync<InvalidOperationException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(error.Message, Does.Contain("already being prepared"));
        }

        /// <summary>
        /// Verifies invalid configuration fails validation before child defaulting occurs.
        /// </summary>
        [TestCase(null, "Value is mandatory.")]
        [TestCase("Age", "Value 'unknown' is invalid")]
        public void PreparationRejectsInvalidChildrenBeforeDefaulting(string name, string message)
        {
            var root = new EntityConfig { Name = "Person" };
            var property = new PropertyConfig { Name = name, Type = "unknown" };
            root.Properties = new List<PropertyConfig> { property };
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain(message));
            Assert.That(property.Type, Is.EqualTo("unknown"));
        }

        /// <summary>
        /// Verifies duplicate child keys identify the offending property.
        /// </summary>
        [Test]
        public void PreparationRejectsDuplicateChildKeys()
        {
            var root = new EntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig> { new PropertyConfig { Name = "Age" }, new PropertyConfig { Name = "Age" } }
            };
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("Property(Name='Age').Name").And.Contain("not unique"));
        }

        /// <summary>
        /// Verifies root and parent overrides require non-null references.
        /// </summary>
        [Test]
        public void HierarchyOverrideRejectsNullReferences()
        {
            var root = new EntityConfig();
            var property = new PropertyConfig();
            property.OverrideRootAndParent(root, root);
            Assert.That(property.Root, Is.SameAs(root));
            Assert.That(property.Parent, Is.SameAs(root));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => property.OverrideRootAndParent(null, root))).ParamName, Is.EqualTo("root"));
            Assert.That(Assert.Throws<ArgumentNullException>((System.Action)(() => property.OverrideRootAndParent(root, null))).ParamName, Is.EqualTo("parent"));
        }

        /// <summary>
        /// Verifies missing, explicit-null, and invalidly typed extension data are distinct.
        /// </summary>
        [Test]
        public void ExtraPropertiesPreserveNullAndRejectInvalidTypes()
        {
            var root = new EntityConfig();
            Assert.That(root.GetExtraProperty("missing", 7), Is.EqualTo(7));
            Assert.That(root.TryGetExtraProperty<int>("missing", out var missing), Is.False);
            Assert.That(missing, Is.Zero);
            using var json = JsonDocument.Parse("{\"empty\":null,\"count\":42,\"wrong\":\"text\"}");
            root.ExtraProperties = new Dictionary<string, JsonElement>();
            foreach (var property in json.RootElement.EnumerateObject())
                root.ExtraProperties.Add(property.Name, property.Value.Clone());
            Assert.That(root.TryGetExtraProperty<string>("empty", out var empty), Is.True);
            Assert.That(empty, Is.Null);
            Assert.That(root.GetExtraProperty("empty", "fallback"), Is.Null);
            Assert.That(root.GetExtraProperty<int>("count"), Is.EqualTo(42));
            Assert.Throws<JsonException>((System.Action)(() => root.GetExtraProperty<int>("wrong")));
        }

        /// <summary>
        /// Verifies chained root-declared replacements are used during deserialization and preparation.
        /// </summary>
        [Test]
        public async Task RootReplacementsResolveChainsAndPrepareDerivedProperties()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[{\"name\":\"Id\",\"sqlName\":\"id\",\"dbType\":\"int\"}],\"primary\":{\"name\":\"Primary\",\"type\":\"datetime\",\"sqlName\":\"primary\",\"dbType\":\"int\"},\"propertyMap\":{\"Lookup\":{\"name\":\"Lookup\",\"type\":\"guid\",\"sqlName\":\"lookup\",\"dbType\":\"string\"}}}";
            var root = (FinalEntityConfig)JsonSerializer.Deserialize(json, typeof(FinalEntityConfig), OnRamp.Utility.JsonSerializer.CreateOptions(typeof(FinalEntityConfig)))!;

            Assert.That(root.Properties, Has.Count.EqualTo(1));
            Assert.That(root.Properties[0], Is.TypeOf<FinalPropertyConfig>());
            var property = (FinalPropertyConfig)root.Properties[0];
            Assert.That(property.SqlName, Is.EqualTo("id"));
            Assert.That(property.DbType, Is.EqualTo("int"));
            Assert.That(property.ExtraProperties, Is.Null);
            Assert.That(root.Primary, Is.TypeOf<FinalPropertyConfig>());
            Assert.That(root.PropertyMap["Lookup"], Is.TypeOf<FinalPropertyConfig>());

            await root.PrepareAsync(root, root);
            Assert.That(property.Root, Is.SameAs(root));
            Assert.That(property.Type, Is.EqualTo("string"));
            Assert.That(root.Primary.Type, Is.EqualTo("datetime"));
            Assert.That(root.PropertyMap["Lookup"].Type, Is.EqualTo("guid"));
            Assert.That(root.PropertyMap["Lookup"].Parent, Is.SameAs(root));

            var serialized = System.Text.Json.JsonSerializer.Serialize(root, typeof(FinalEntityConfig), OnRamp.Utility.JsonSerializer.CreateOptions(typeof(FinalEntityConfig)));
            Assert.That(serialized, Does.Contain("\"sqlName\":\"id\"").And.Contain("\"dbType\":\"int\""));
        }

        /// <summary>
        /// Verifies scoped replacements affect only the selected scalar, collection, and map properties.
        /// </summary>
        [Test]
        public async Task PropertyScopedReplacementsDeserializeAndRoundTrip()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[{\"name\":\"List\",\"listTag\":\"list\"}],\"primary\":{\"name\":\"Primary\",\"primaryTag\":\"primary\",\"nested\":{\"name\":\"Nested\"}},\"propertyMap\":{\"one\":{\"name\":\"Map\",\"mapTag\":\"map\"}},\"arrayProperties\":[{\"name\":\"Array\",\"listTag\":\"array\"}],\"interfaceProperties\":[{\"name\":\"Interface\",\"listTag\":\"interface\"}],\"untouched\":{\"name\":\"Original\"}}";
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedEntityConfig));
            var root = JsonSerializer.Deserialize<ScopedEntityConfig>(json, options)!;

            Assert.That(root.Properties![0], Is.TypeOf<ListScopedPropertyConfig>());
            Assert.That(root.Primary, Is.TypeOf<PrimaryScopedPropertyConfig>());
            Assert.That(((PrimaryScopedPropertyConfig)root.Primary!).Nested, Is.TypeOf<PropertyConfig>());
            Assert.That(root.PropertyMap!["one"], Is.TypeOf<MapScopedPropertyConfig>());
            Assert.That(root.ArrayProperties![0], Is.TypeOf<ListScopedPropertyConfig>());
            Assert.That(root.InterfaceProperties, Has.One.InstanceOf<ListScopedPropertyConfig>());
            Assert.That(root.Untouched, Is.TypeOf<PropertyConfig>());

            await root.PrepareAsync(root, root);
            Assert.That(root.Primary!.Type, Is.EqualTo("string"));
            Assert.That(root.Properties[0].Type, Is.EqualTo("datetime"));
            Assert.That(root.Untouched!.Type, Is.EqualTo("string"));
            Assert.That(root.PropertyMap["one"].Parent, Is.SameAs(root));

            var serialized = JsonSerializer.Serialize(root, options);
            var roundTrip = JsonSerializer.Deserialize<ScopedEntityConfig>(serialized, options)!;
            Assert.That(((PrimaryScopedPropertyConfig)roundTrip.Primary!).PrimaryTag, Is.EqualTo("primary"));
            Assert.That(((ListScopedPropertyConfig)roundTrip.Properties![0]).ListTag, Is.EqualTo("list"));
            Assert.That(((MapScopedPropertyConfig)roundTrip.PropertyMap!["one"]).MapTag, Is.EqualTo("map"));
            Assert.That(((ListScopedPropertyConfig)roundTrip.ArrayProperties![0]).ListTag, Is.EqualTo("array"));
        }

        /// <summary>
        /// Verifies scoped mappings override global mappings, compose in chains, and remain local to the property.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsComposeWithGlobalMappings()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[{\"name\":\"List\"}],\"primary\":{\"name\":\"Primary\",\"primaryTag\":\"primary\",\"nested\":{\"name\":\"Nested\",\"globalTag\":\"nested\"}},\"propertyMap\":{\"one\":{\"name\":\"Map\",\"mapTag\":\"map\"}},\"arrayProperties\":[{\"name\":\"Array\",\"listTag\":\"array\"}],\"untouched\":{\"name\":\"Original\",\"globalTag\":\"global\"}}";
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedGlobalEntityConfig));
            var root = JsonSerializer.Deserialize<ScopedGlobalEntityConfig>(json, options)!;

            Assert.That(root.Properties![0], Is.TypeOf<AlternateListScopedPropertyConfig>());
            Assert.That(root.Primary, Is.TypeOf<FinalPrimaryScopedPropertyConfig>());
            Assert.That(((PrimaryScopedPropertyConfig)root.Primary!).Nested, Is.TypeOf<GlobalPropertyConfig>());
            Assert.That(root.PropertyMap!["one"], Is.TypeOf<FinalMapScopedPropertyConfig>());
            Assert.That(root.ArrayProperties![0], Is.TypeOf<ListScopedPropertyConfig>());
            Assert.That(root.Untouched, Is.TypeOf<GlobalPropertyConfig>());

            var serialized = JsonSerializer.Serialize(root, options);
            var roundTrip = JsonSerializer.Deserialize<ScopedGlobalEntityConfig>(serialized, options)!;
            Assert.That(((GlobalPropertyConfig)((PrimaryScopedPropertyConfig)roundTrip.Primary!).Nested!).GlobalTag, Is.EqualTo("nested"));
            Assert.That(((GlobalPropertyConfig)roundTrip.Untouched!).GlobalTag, Is.EqualTo("global"));
        }

        /// <summary>
        /// Verifies a scope can target a property on a nested replacement type.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsApplyToNestedOwners()
        {
            const string json = "{\"name\":\"Person\",\"primary\":{\"name\":\"Primary\",\"nested\":{\"name\":\"Nested\",\"mapTag\":\"nested\"}},\"untouched\":{\"name\":\"Original\"}}";
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(NestedScopedEntityConfig));
            var root = JsonSerializer.Deserialize<NestedScopedEntityConfig>(json, options)!;

            var nested = ((PrimaryScopedPropertyConfig)root.Primary!).Nested;
            Assert.That(nested, Is.TypeOf<MapScopedPropertyConfig>());
            Assert.That(((MapScopedPropertyConfig)nested!).MapTag, Is.EqualTo("nested"));
            Assert.That(root.Untouched, Is.TypeOf<PropertyConfig>());
        }

        /// <summary>
        /// Verifies a scoped mapping can refine the result of a global replacement.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsRefineGlobalResults()
        {
            const string json = "{\"name\":\"Person\",\"untouched\":{\"name\":\"Original\",\"globalTag\":\"global\"}}";
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedIntermediateEntityConfig));
            var root = JsonSerializer.Deserialize<ScopedIntermediateEntityConfig>(json, options)!;

            Assert.That(root.Untouched, Is.TypeOf<FinalGlobalPropertyConfig>());
            Assert.That(((FinalGlobalPropertyConfig)root.Untouched!).GlobalTag, Is.EqualTo("global"));
        }

        /// <summary>
        /// Verifies null scoped values and items retain standard JSON behavior.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsPreserveNullValues()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[null],\"primary\":null,\"propertyMap\":{\"one\":null},\"arrayProperties\":null}";
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedEntityConfig));
            var root = JsonSerializer.Deserialize<ScopedEntityConfig>(json, options)!;

            Assert.That(root.Properties![0], Is.Null);
            Assert.That(root.Primary, Is.Null);
            Assert.That(root.PropertyMap!["one"], Is.Null);
            Assert.That(root.ArrayProperties, Is.Null);

            var roundTrip = JsonSerializer.Deserialize<ScopedEntityConfig>(JsonSerializer.Serialize(root, options), options)!;
            Assert.That(roundTrip.Properties![0], Is.Null);
            Assert.That(roundTrip.PropertyMap!["one"], Is.Null);
        }

        /// <summary>
        /// Verifies a custom collection converter cannot bypass scoped item replacement.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsRejectCustomCollectionConverters()
        {
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedEntityConfig));
            options.Converters.Add(new CustomPropertyListConverter());

            var error = Assert.Throws<InvalidOperationException>((System.Action)(() => JsonSerializer.Deserialize<ScopedEntityConfig>("{\"name\":\"Person\"}", options)));
            Assert.That(error.Message, Does.Contain("Property 'Properties'").And.Contain("custom JSON converter"));
        }

        /// <summary>
        /// Verifies a custom converter for collection items cannot bypass scoped replacement.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsRejectCustomItemConverters()
        {
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(CollectionOnlyScopedEntityConfig));
            options.Converters.Add(new TestConfigConverter<PropertyConfig>());

            var error = Assert.Throws<InvalidOperationException>((System.Action)(() => JsonSerializer.Deserialize<CollectionOnlyScopedEntityConfig>("{\"name\":\"Person\"}", options)));
            Assert.That(error.Message, Does.Contain("Property 'Properties'").And.Contain("custom JSON converter"));
        }

        /// <summary>
        /// Verifies a custom owner converter cannot bypass scoped property replacement.
        /// </summary>
        [Test]
        public void PropertyScopedReplacementsRejectCustomOwnerConverters()
        {
            var options = OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ScopedEntityConfig));
            options.Converters.Insert(0, new TestConfigConverter<ScopedEntityConfig>());

            var error = Assert.Throws<InvalidOperationException>((System.Action)(() => JsonSerializer.Deserialize<ScopedEntityConfig>("{\"name\":\"Person\"}", options)));
            Assert.That(error.Message, Does.Contain("owner type").And.Contain("custom JSON converter"));
        }

        private sealed class CustomPropertyListConverter : JsonConverter<List<PropertyConfig>>
        {
            public override List<PropertyConfig> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                throw new NotSupportedException();

            public override void Write(Utf8JsonWriter writer, List<PropertyConfig> value, JsonSerializerOptions options) =>
                throw new NotSupportedException();
        }

        /// <summary>
        /// Verifies invalid or ambiguous scoped declarations fail when the replacement map is created.
        /// </summary>
        [TestCase(typeof(IncompletePropertyReplacementEntityConfig), "must specify both OwnerType and PropertyName")]
        [TestCase(typeof(MissingPropertyReplacementOwnerEntityConfig), "must specify both OwnerType and PropertyName")]
        [TestCase(typeof(InvalidPropertyReplacementOwnerEntityConfig), "owner type 'System.String' must derive from ConfigBase")]
        [TestCase(typeof(MissingPropertyReplacementEntityConfig), "property named 'Missing'")]
        [TestCase(typeof(UnnamedPropertyReplacementEntityConfig), "must have JsonPropertyNameAttribute")]
        [TestCase(typeof(IgnoredPropertyReplacementEntityConfig), "cannot be ignored")]
        [TestCase(typeof(ScalarPropertyReplacementEntityConfig), "must contain a ConfigBase type")]
        [TestCase(typeof(IncompatiblePropertyReplacementEntityConfig), "not assignable from replacement source")]
        [TestCase(typeof(ConflictingPropertyReplacementEntityConfig), "conflicting replacement types")]
        [TestCase(typeof(ConverterPropertyReplacementEntityConfig), "custom JSON converter")]
        [TestCase(typeof(ConverterOwnerReplacementEntityConfig), "cannot use a custom JSON converter")]
        [TestCase(typeof(HiddenScopedEntityConfig), "property named 'Primary'")]
        public void InvalidPropertyScopedReplacementsAreRejected(Type rootType, string expected)
        {
            var error = Assert.Throws<InvalidOperationException>((System.Action)(() => OnRamp.Utility.JsonSerializer.CreateOptions(rootType)));
            Assert.That(error.Message, Does.Contain(expected));

            var schemaError = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Schema(rootType)));
            Assert.That(schemaError.Message, Does.Contain(expected));

            using var directory = new TestDirectory();
            var markdownError = Assert.Throws<InvalidOperationException>((System.Action)(() => ReferenceGenerationCases.Markdown(rootType, directory.DirectoryPath)));
            Assert.That(markdownError.Message, Does.Contain(expected));
            Assert.That(System.IO.Directory.GetFiles(directory.DirectoryPath), Is.Empty);
        }

        /// <summary>
        /// Verifies appended options follow replacement inheritance without changing the base configuration.
        /// </summary>
        [TestCase(typeof(EntityConfig), "string", true)]
        [TestCase(typeof(EntityConfig), "datetime", false)]
        [TestCase(typeof(ExtendedEntityConfig), "datetime", true)]
        [TestCase(typeof(ExtendedEntityConfig), "guid", false)]
        [TestCase(typeof(FinalEntityConfig), "string", true)]
        [TestCase(typeof(FinalEntityConfig), "datetime", true)]
        [TestCase(typeof(FinalEntityConfig), "guid", true)]
        [TestCase(typeof(FinalEntityConfig), "GUID", false)]
        [TestCase(typeof(FinalEntityConfig), "unknown", false)]
        public async Task AppendedOptionsFollowReplacementInheritance(Type rootType, string value, bool valid)
        {
            var json = $"{{\"name\":\"Person\",\"properties\":[{{\"name\":\"Id\",\"type\":\"{value}\",\"dbType\":\"int\"}}]}}";
            var root = (EntityConfig)JsonSerializer.Deserialize(json, rootType, OnRamp.Utility.JsonSerializer.CreateOptions(rootType));

            if (valid)
            {
                await root.PrepareAsync(root, root);
                Assert.That(root.Properties[0].Type, Is.EqualTo(value));
            }
            else
            {
                var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
                Assert.That(ex.Message, Does.Contain($"Value '{value}' is invalid"));
                if (rootType == typeof(FinalEntityConfig))
                    Assert.That(ex.Message, Does.Contain("'string', 'int', 'decimal', 'datetime', 'guid'"));
            }
        }

        /// <summary>
        /// Verifies appended options retain property metadata inherited by a virtual override.
        /// </summary>
        [Test]
        public async Task AppendedOptionsRespectVirtualPropertyMetadata()
        {
            const string json = "{\"name\":\"Person\",\"properties\":[{\"name\":\"Id\",\"type\":\"datetime\"}]}";
            var root = JsonSerializer.Deserialize<VirtualOptionsEntityConfig>(json, OnRamp.Utility.JsonSerializer.CreateOptions(typeof(VirtualOptionsEntityConfig)));

            await root.PrepareAsync(root, root);
            Assert.That(root.Properties[0].Type, Is.EqualTo("datetime"));

            root.Properties[0].Type = "invalid";
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("'string', 'int', 'decimal', 'datetime'"));
        }

        /// <summary>
        /// Verifies inherited metadata can be disabled and then re-enabled by a further replacement.
        /// </summary>
        [Test]
        public async Task PropertyMetadataOverridesAreAppliedInReplacementOrder()
        {
            var optional = new OptionalNameEntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig> { new OptionalNamePropertyConfig() }
            };
            await optional.PrepareAsync(optional, optional);

            var required = new RequiredNameEntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig> { new RequiredNamePropertyConfig() }
            };
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => required.PrepareAsync(required, required));
            Assert.That(ex.Message, Does.Contain("Value is mandatory."));
        }

        /// <summary>
        /// Verifies metadata overrides do not disable unrelated uniqueness validation.
        /// </summary>
        [Test]
        public void PropertyMetadataOverridesPreserveUniqueness()
        {
            var root = new OptionalNameEntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig> { new OptionalNamePropertyConfig(), new OptionalNamePropertyConfig() }
            };

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("not unique"));
        }

        /// <summary>
        /// Verifies an inherited uniqueness requirement can be explicitly disabled.
        /// </summary>
        [Test]
        public async Task PropertyMetadataOverridesCanDisableUniqueness()
        {
            var root = new NonUniqueNameEntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig>
                {
                    new NonUniqueNamePropertyConfig { Name = "Same" },
                    new NonUniqueNamePropertyConfig { Name = "Same" }
                }
            };

            await root.PrepareAsync(root, root);
        }

        /// <summary>
        /// Verifies effective defaults are applied before validation and do not replace supplied values.
        /// </summary>
        [Test]
        public async Task PropertyDefaultOverridesAreAppliedBeforeValidation()
        {
            var root = new EntityConfig { Name = "Person" };
            var property = new DefaultOverridePropertyConfig { Name = "Id" };

            await property.PrepareAsync(root, root);
            Assert.That(property.Type, Is.EqualTo("datetime"));

            property.Type = "int";
            await property.PrepareAsync(root, root);
            Assert.That(property.Type, Is.EqualTo("int"));

            var invalid = new InvalidDefaultOverridePropertyConfig { Name = "Invalid" };
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => invalid.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("Value 'unknown' is invalid"));
            Assert.That(invalid.Type, Is.EqualTo("unknown"));

            var nullDefault = new NullDefaultOverridePropertyConfig { Name = "Optional" };
            await nullDefault.PrepareAsync(root, root);
            Assert.That(nullDefault.Type, Is.Null);
        }

        /// <summary>
        /// Verifies defaults are applied before collection uniqueness checks.
        /// </summary>
        [Test]
        public void PropertyDefaultOverridesAreAppliedBeforeUniquenessChecks()
        {
            var root = new EntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig>
                {
                    new UniqueDefaultNamePropertyConfig(),
                    new UniqueDefaultNamePropertyConfig()
                }
            };

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("Value 'Generated' is not unique."));
        }

        /// <summary>
        /// Verifies append declarations reject missing or unrestricted properties.
        /// </summary>
        [TestCase(typeof(MissingOptionsPropertyConfig), "property named 'Missing'")]
        [TestCase(typeof(UnrestrictedOptionsPropertyConfig), "non-empty CodeGenPropertyAttribute.Options")]
        public void InvalidOptionExtensionsFailDuringPreparation(Type propertyType, string message)
        {
            var root = new EntityConfig { Name = "Person" };
            var property = (PropertyConfig)Activator.CreateInstance(propertyType);
            property.Name = "Id";

            var ex = Assert.ThrowsAsync<InvalidOperationException>(asyncCode: () => property.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain(message));
        }

        /// <summary>
        /// Verifies conflicting sibling replacements are rejected before use.
        /// </summary>
        [Test]
        public void ReplacementMapRejectsSiblingCandidates()
        {
            var ex = Assert.Throws<InvalidOperationException>((System.Action)(() => OnRamp.Utility.JsonSerializer.CreateOptions(typeof(ConflictingEntityConfig))));
            Assert.That(ex.Message, Does.Contain("conflicting replacement types"));
        }

        /// <summary>
        /// Verifies unique properties declared on replacements are enforced across a collection.
        /// </summary>
        [Test]
        public void DerivedUniquePropertiesAreValidated()
        {
            var root = new FinalEntityConfig
            {
                Name = "Person",
                Properties = new List<PropertyConfig>
                {
                    new FinalPropertyConfig { Name = "Id", SqlName = "id", DbType = "int" },
                    new FinalPropertyConfig { Name = "Code", SqlName = "id", DbType = "string" }
                }
            };

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => root.PrepareAsync(root, root));
            Assert.That(ex.Message, Does.Contain("SqlName").And.Contain("not unique"));
        }

        /// <summary>
        /// Verifies custom and runtime parameter conversions fail visibly for invalid input.
        /// </summary>
        [Test]
        public void RuntimeAndCustomPropertiesExposeConversionErrors()
        {
            var root = new EntityConfig();
            root.CustomProperties.Add("count", "42");
            root.RuntimeParameters.Add("count", "42");
            Assert.That(root.GetCustomProperty<int>("count"), Is.EqualTo(42));
            Assert.That(root.TryGetCustomProperty<int>("count", out var count), Is.True);
            Assert.That(count, Is.EqualTo(42));
            Assert.That(root.GetRuntimeParameter<int>("count"), Is.EqualTo(42));
            root.CustomProperties["count"] = "invalid";
            root.RuntimeParameters["count"] = "invalid";
            Assert.Throws<FormatException>((System.Action)(() => root.GetCustomProperty<int>("count")));
            Assert.Throws<FormatException>((System.Action)(() => root.TryGetCustomProperty<int>("count", out _)));
            Assert.Throws<FormatException>((System.Action)(() => root.GetRuntimeParameter<int>("count")));
            Assert.Throws<FormatException>((System.Action)(() => root.TryGetRuntimeParameter<int>("count", out _)));
        }

        private sealed class FailSecondChildConfig : PropertyConfig
        {
            public int Attempts { get; private set; }

            protected override Task PrepareAsync()
            {
                Attempts++;
                if (Attempts == 2)
                    throw new InvalidOperationException("Expected preparation failure.");
                return Task.CompletedTask;
            }
        }

        private sealed class RetryChildRootConfig : EntityConfig
        {
            public FailSecondChildConfig Child { get; set; }

            protected override async Task PrepareAsync()
            {
                await base.PrepareAsync().ConfigureAwait(false);
                Child = await PrepareChildAsync(Child).ConfigureAwait(false);
                try
                {
                    await Child.PrepareAsync(this, this).ConfigureAwait(false);
                }
                catch (InvalidOperationException ex) when (ex.Message == "Expected preparation failure.")
                {
                }
                Child = await PrepareChildAsync(Child).ConfigureAwait(false);
            }
        }

        private sealed class ReparentChildRootConfig : EntityConfig
        {
            public ChildPreparationTrackingPropertyConfig Child { get; set; }

            protected override async Task PrepareAsync()
            {
                await base.PrepareAsync().ConfigureAwait(false);
                Child = await PrepareChildAsync(Child).ConfigureAwait(false);
                Child.OverrideRootAndParent(this, new EntityConfig());
                Child = await PrepareChildAsync(Child).ConfigureAwait(false);
            }
        }
    }
}
