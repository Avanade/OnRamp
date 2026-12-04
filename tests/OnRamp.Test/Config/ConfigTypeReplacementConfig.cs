using OnRamp.Config;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

#nullable enable

namespace OnRamp.Test.Config
{
    [CodeGenReplace(typeof(PropertyConfig), typeof(ExtendedPropertyConfig))]
    public class ExtendedEntityConfig : EntityConfig
    {
        [JsonPropertyName("primary")]
        [CodeGenProperty("Key", Title = "The primary property.")]
        public PropertyConfig? Primary { get; set; }

        [JsonPropertyName("propertyMap")]
        [CodeGenPropertyMap("Collection", Title = "Properties indexed by key.")]
        public Dictionary<string, PropertyConfig>? PropertyMap { get; set; }

        protected override async Task PrepareAsync()
        {
            await base.PrepareAsync().ConfigureAwait(false);
            if (Primary != null)
                await Primary.PrepareAsync(this, this).ConfigureAwait(false);
            PropertyMap = await PrepareMapAsync(PropertyMap, nameof(PropertyMap)).ConfigureAwait(false);
        }
    }

    [CodeGenReplace(typeof(ExtendedPropertyConfig), typeof(FinalPropertyConfig))]
    public class FinalEntityConfig : ExtendedEntityConfig
    {
    }

    // Repeated options exercise deduplication against base and earlier additions.
    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), Description = "Extended database type.", AppendOptions = new[] { "datetime", "int" })]
    public class ExtendedPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("sqlName")]
        [CodeGenProperty("Key", Title = "The database column name.", IsUnique = true)]
        public string? SqlName { get; set; }
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), AppendOptions = new[] { "guid", "datetime" })]
    public class FinalPropertyConfig : ExtendedPropertyConfig
    {
        [JsonPropertyName("dbType")]
        [CodeGenProperty("Key", Title = "The database type.", IsMandatory = true)]
        public string? DbType { get; set; }
    }

    public class SiblingPropertyConfig : PropertyConfig
    {
    }

    [CodeGenClass("DatabaseProperty", Title = "Database property.")]
    public class NamedPropertyConfig : FinalPropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(NamedPropertyConfig))]
    public class NamedReplacementEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(ExtendedPropertyConfig))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(SiblingPropertyConfig))]
    public class ConflictingEntityConfig : EntityConfig
    {
    }

    [CodeGenOverrideProperty("Missing", AppendOptions = new[] { "extra" })]
    public class MissingOptionsPropertyConfig : PropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(MissingOptionsPropertyConfig))]
    public class MissingOptionsEntityConfig : EntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Name), AppendOptions = new[] { "extra" })]
    public class UnrestrictedOptionsPropertyConfig : PropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(UnrestrictedOptionsPropertyConfig))]
    public class UnrestrictedOptionsEntityConfig : EntityConfig
    {
    }

    public class VirtualOptionsPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("type")]
        [CodeGenProperty("Key", Options = new[] { "string", "int", "decimal" })]
        public new virtual string? Type { get => base.Type; set => base.Type = value; }
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), AppendOptions = new[] { "datetime" })]
    public class VirtualOverrideOptionsPropertyConfig : VirtualOptionsPropertyConfig
    {
        [JsonPropertyName("type")]
        public override string? Type { get => base.Type; set => base.Type = value; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(VirtualOverrideOptionsPropertyConfig))]
    public class VirtualOptionsEntityConfig : EntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Name), IsMandatory = CodeGenBooleanOverride.Disabled, Description = "An optional property name.")]
    public class OptionalNamePropertyConfig : PropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(OptionalNamePropertyConfig))]
    public class OptionalNameEntityConfig : EntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Name), IsMandatory = CodeGenBooleanOverride.Enabled, Description = "A required property name.")]
    public class RequiredNamePropertyConfig : OptionalNamePropertyConfig
    {
    }

    [CodeGenReplace(typeof(OptionalNamePropertyConfig), typeof(RequiredNamePropertyConfig))]
    public class RequiredNameEntityConfig : OptionalNameEntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Name), IsUnique = CodeGenBooleanOverride.Disabled)]
    public class NonUniqueNamePropertyConfig : OptionalNamePropertyConfig
    {
    }

    [CodeGenReplace(typeof(OptionalNamePropertyConfig), typeof(NonUniqueNamePropertyConfig))]
    public class NonUniqueNameEntityConfig : OptionalNameEntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), DefaultValue = "datetime", AppendOptions = new[] { "datetime" })]
    public class DefaultOverridePropertyConfig : PropertyConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), DefaultValue = "unknown")]
    public class InvalidDefaultOverridePropertyConfig : PropertyConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), DefaultValue = null)]
    public class NullDefaultOverridePropertyConfig : PropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(DefaultOverridePropertyConfig))]
    public class DefaultOverrideEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(NullDefaultOverridePropertyConfig))]
    public class NullDefaultOverrideEntityConfig : EntityConfig
    {
    }

    [CodeGenOverrideProperty(nameof(PropertyConfig.Name), DefaultValue = "Generated")]
    public class UniqueDefaultNamePropertyConfig : PropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(ListScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.Properties))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.Primary))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(MapScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.PropertyMap))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(ListScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.ArrayProperties))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(ListScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.InterfaceProperties))]
    public class ScopedEntityConfig : EntityConfig
    {
        [JsonPropertyName("primary")]
        [CodeGenProperty("Key")]
        public PropertyConfig? Primary { get; set; }

        [JsonPropertyName("propertyMap")]
        [CodeGenPropertyMap("Collection")]
        public Dictionary<string, PropertyConfig>? PropertyMap { get; set; }

        [JsonPropertyName("arrayProperties")]
        [CodeGenPropertyCollection("Collection")]
        public PropertyConfig[]? ArrayProperties { get; set; }

        [JsonPropertyName("interfaceProperties")]
        [CodeGenPropertyCollection("Collection")]
        public ICollection<PropertyConfig>? InterfaceProperties { get; set; }

        [JsonPropertyName("untouched")]
        [CodeGenProperty("Key")]
        public PropertyConfig? Untouched { get; set; }

        protected override async Task PrepareAsync()
        {
            await base.PrepareAsync().ConfigureAwait(false);
            Primary = await PrepareChildAsync(Primary).ConfigureAwait(false);
            Untouched = await PrepareChildAsync(Untouched).ConfigureAwait(false);
            if (ArrayProperties != null)
                foreach (var property in ArrayProperties)
                    await PrepareChildAsync(property).ConfigureAwait(false);
            if (InterfaceProperties != null)
                foreach (var property in InterfaceProperties)
                    await PrepareChildAsync(property).ConfigureAwait(false);
            PropertyMap = await PrepareMapAsync(PropertyMap, nameof(PropertyMap)).ConfigureAwait(false);
        }
    }

    [CodeGenReplace(typeof(ExtendedPropertyConfig), typeof(ChildPreparationTrackingPropertyConfig))]
    public class ChildPreparingEntityConfig : ExtendedEntityConfig
    {
        [JsonPropertyName("additional")]
        [CodeGenProperty("Key")]
        public PropertyConfig? Additional { get; set; }

        [JsonPropertyName("branch")]
        [CodeGenProperty("Key")]
        public ChildPreparationBranchConfig? Branch { get; set; }

        public Task<T?> PrepareOneAsync<T>(T? child) where T : ConfigBase => PrepareChildAsync(child);

        protected override async Task PrepareAsync()
        {
            await base.PrepareAsync().ConfigureAwait(false);
            Primary = await PrepareChildAsync(Primary).ConfigureAwait(false);
            Additional = await PrepareChildAsync(Additional).ConfigureAwait(false);
            Additional = await PrepareChildAsync(Additional).ConfigureAwait(false);
            Branch = await PrepareChildAsync(Branch).ConfigureAwait(false);
            if (Properties != null)
                foreach (var property in Properties)
                    await PrepareChildAsync(property).ConfigureAwait(false);
            if (PropertyMap != null)
                foreach (var property in PropertyMap.Values)
                    await PrepareChildAsync(property).ConfigureAwait(false);
        }
    }

    public class ChildPreparationTrackingPropertyConfig : ExtendedPropertyConfig
    {
        public int PrepareCalls { get; private set; }

        protected override async Task PrepareAsync()
        {
            await Task.Yield();
            PrepareCalls++;
            await base.PrepareAsync().ConfigureAwait(false);
        }
    }

    [CodeGenClass("ChildPreparationBranch")]
    [CodeGenCategory("Key")]
    public class ChildPreparationBranchConfig : ConfigBase<EntityConfig, EntityConfig>
    {
        [JsonPropertyName("leaf")]
        [CodeGenProperty("Key")]
        public ChildPreparationLeafConfig? Leaf { get; set; }

        protected override async Task PrepareAsync() => Leaf = await PrepareChildAsync(Leaf).ConfigureAwait(false);
    }

    [CodeGenClass("ChildPreparationLeaf")]
    [CodeGenCategory("Key")]
    public class ChildPreparationLeafConfig : ConfigBase<EntityConfig, ChildPreparationBranchConfig>
    {
        [JsonPropertyName("label")]
        [CodeGenProperty("Key", IsMandatory = true)]
        public string? Label { get; set; }

        public int PrepareCalls { get; private set; }

        protected override Task PrepareAsync()
        {
            PrepareCalls++;
            return Task.CompletedTask;
        }
    }

    public class ChildWithDifferentRootConfig : ConfigBase<PropertyConfig, EntityConfig>
    {
        protected override Task PrepareAsync() => Task.CompletedTask;
    }

    public class ChildWithDifferentParentConfig : ConfigBase<EntityConfig, PropertyConfig>
    {
        protected override Task PrepareAsync() => Task.CompletedTask;
    }

    public class ChildPreparationCycleRoot : ConfigRootBase<ChildPreparationCycleRoot>
    {
        public ChildPreparationCycleRoot? Child { get; set; }

        protected override async Task PrepareAsync() => Child = await PrepareChildAsync(Child).ConfigureAwait(false);
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(ListScopedPropertyConfig), OwnerType = typeof(EntityConfig), PropertyName = nameof(EntityConfig.Properties))]
    public class CollectionOnlyScopedEntityConfig : EntityConfig
    {
    }

    [CodeGenClass("PrimaryProperty")]
    public class PrimaryScopedPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("primaryTag")]
        [CodeGenProperty("Key")]
        public string? PrimaryTag { get; set; }

        [JsonPropertyName("nested")]
        [CodeGenProperty("Key")]
        public PropertyConfig? Nested { get; set; }
    }

    [CodeGenClass("ListProperty")]
    [CodeGenOverrideProperty(nameof(PropertyConfig.Type), DefaultValue = "datetime", AppendOptions = new[] { "datetime" })]
    public class ListScopedPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("listTag")]
        [CodeGenProperty("Key")]
        public string? ListTag { get; set; }
    }

    [CodeGenClass("MapProperty")]
    public class MapScopedPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("mapTag")]
        [CodeGenProperty("Key")]
        public string? MapTag { get; set; }
    }

    [CodeGenClass("GlobalProperty")]
    public class GlobalPropertyConfig : PropertyConfig
    {
        [JsonPropertyName("globalTag")]
        [CodeGenProperty("Key")]
        public string? GlobalTag { get; set; }
    }

    [CodeGenClass("FinalGlobalProperty")]
    public class FinalGlobalPropertyConfig : GlobalPropertyConfig
    {
    }

    [CodeGenClass("AlternateListProperty")]
    public class AlternateListScopedPropertyConfig : PropertyConfig
    {
    }

    [CodeGenClass("FinalPrimaryProperty")]
    public class FinalPrimaryScopedPropertyConfig : PrimaryScopedPropertyConfig
    {
    }

    [CodeGenClass("FinalMapProperty")]
    public class FinalMapScopedPropertyConfig : MapScopedPropertyConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(GlobalPropertyConfig))]
    [CodeGenReplace(typeof(PrimaryScopedPropertyConfig), typeof(FinalPrimaryScopedPropertyConfig))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(AlternateListScopedPropertyConfig), OwnerType = typeof(ScopedGlobalEntityConfig), PropertyName = nameof(ScopedGlobalEntityConfig.Properties))]
    [CodeGenReplace(typeof(MapScopedPropertyConfig), typeof(FinalMapScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.PropertyMap))]
    public class ScopedGlobalEntityConfig : ScopedEntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(MapScopedPropertyConfig), OwnerType = typeof(PrimaryScopedPropertyConfig), PropertyName = nameof(PrimaryScopedPropertyConfig.Nested))]
    public class NestedScopedEntityConfig : ScopedEntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(GlobalPropertyConfig))]
    [CodeGenReplace(typeof(GlobalPropertyConfig), typeof(FinalGlobalPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.Untouched))]
    public class ScopedIntermediateEntityConfig : ScopedEntityConfig
    {
    }

    public class HiddenScopedEntityConfig : ScopedEntityConfig
    {
        [JsonPropertyName("primary")]
        [CodeGenProperty("Key")]
        public new string? Primary { get; set; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig))]
    public class IncompletePropertyReplacementEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), PropertyName = nameof(EntityConfig.Properties))]
    public class MissingPropertyReplacementOwnerEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(string), PropertyName = "Length")]
    public class InvalidPropertyReplacementOwnerEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = "Missing")]
    public class MissingPropertyReplacementEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(EntityConfig), PropertyName = nameof(EntityConfig.Name))]
    public class ScalarPropertyReplacementEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(EntityConfig), typeof(ScopedEntityConfig), OwnerType = typeof(EntityConfig), PropertyName = nameof(EntityConfig.Properties))]
    public class IncompatiblePropertyReplacementEntityConfig : EntityConfig
    {
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.Primary))]
    [CodeGenReplace(typeof(PropertyConfig), typeof(MapScopedPropertyConfig), OwnerType = typeof(ScopedEntityConfig), PropertyName = nameof(ScopedEntityConfig.Primary))]
    public class ConflictingPropertyReplacementEntityConfig : EntityConfig
    {
    }

    public class ConverterScopedOwnerConfig : EntityConfig
    {
        [JsonPropertyName("converted")]
        [CodeGenProperty("Key")]
        [JsonConverter(typeof(TestConfigConverter<PropertyConfig>))]
        public PropertyConfig? Converted { get; set; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(ConverterScopedOwnerConfig), PropertyName = nameof(ConverterScopedOwnerConfig.Converted))]
    public class ConverterPropertyReplacementEntityConfig : EntityConfig
    {
    }

    [JsonConverter(typeof(TestConfigConverter<AttributedScopedOwnerConfig>))]
    public class AttributedScopedOwnerConfig : EntityConfig
    {
        [JsonPropertyName("primary")]
        [CodeGenProperty("Key")]
        public PropertyConfig? Primary { get; set; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(AttributedScopedOwnerConfig), PropertyName = nameof(AttributedScopedOwnerConfig.Primary))]
    public class ConverterOwnerReplacementEntityConfig : EntityConfig
    {
    }

    public class TestConfigConverter<T> : JsonConverter<T> where T : ConfigBase
    {
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            throw new NotSupportedException();
    }

    public class UnnamedScopedOwnerConfig : EntityConfig
    {
        [CodeGenProperty("Key")]
        public PropertyConfig? Unnamed { get; set; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(UnnamedScopedOwnerConfig), PropertyName = nameof(UnnamedScopedOwnerConfig.Unnamed))]
    public class UnnamedPropertyReplacementEntityConfig : EntityConfig
    {
    }

    public class IgnoredScopedOwnerConfig : EntityConfig
    {
        [JsonPropertyName("ignored")]
        [JsonIgnore]
        [CodeGenProperty("Key")]
        public PropertyConfig? Ignored { get; set; }
    }

    [CodeGenReplace(typeof(PropertyConfig), typeof(PrimaryScopedPropertyConfig), OwnerType = typeof(IgnoredScopedOwnerConfig), PropertyName = nameof(IgnoredScopedOwnerConfig.Ignored))]
    public class IgnoredPropertyReplacementEntityConfig : EntityConfig
    {
    }
}

#nullable disable
