using OnRamp.Config;
using System.Collections.Generic;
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
}

#nullable disable
