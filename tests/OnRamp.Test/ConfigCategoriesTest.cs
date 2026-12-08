using NUnit.Framework;
using OnRamp.Config;
using OnRamp.Test.Config;
using OnRamp.Utility;
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies effective category resolution and its validation during preparation and reference generation.
    /// </summary>
    [TestFixture]
    public class ConfigCategoriesTest
    {
        /// <summary>
        /// Verifies a derived re-declaration overrides the inherited category (single section, derived metadata) while keeping the inherited (base) position.
        /// </summary>
        [Test]
        public async Task DerivedCategoryOverridesInherited()
        {
            var config = new OverrideCategoryConfig { Name = "Test" };
            await config.PrepareAsync(config, config);

            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<OverrideCategoryConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "OverrideEntity.md"));

            Assert.That(markdown.Split('\n').Count(x => x == "## Key"), Is.EqualTo(1));
            Assert.That(markdown, Does.Contain("[`Key`](#key) | Overridden key."));
            Assert.That(markdown, Does.Not.Contain("Provides the _Key_ configuration."));
            Assert.That(markdown.IndexOf("[`Extra`]"), Is.LessThan(markdown.IndexOf("[`Key`]")));
            Assert.That(markdown.IndexOf("[`Key`]"), Is.LessThan(markdown.IndexOf("[`Collection`]")));
            Assert.That(markdown.IndexOf("## Extra"), Is.LessThan(markdown.IndexOf("## Key")));
            Assert.That(markdown.IndexOf("## Key"), Is.LessThan(markdown.IndexOf("## Collection")));
            Assert.That(markdown, Does.Contain("`extra`"));
        }

        /// <summary>
        /// Verifies a case-insensitive category override retains the inherited canonical spelling.
        /// </summary>
        [Test]
        public async Task DerivedCategoryOverridePreservesCanonicalName()
        {
            var config = new CaseOverrideCategoryConfig { Name = "Test" };
            await config.PrepareAsync(config, config);

            using var directory = new TestDirectory();
            MarkdownDocumentationGenerator.Generate<CaseOverrideCategoryConfig>(directory: directory.DirectoryPath);
            var markdown = File.ReadAllText(Path.Combine(directory.DirectoryPath, "CaseOverrideEntity.md"));

            Assert.That(markdown, Does.Contain("## Key").And.Contain("Provides the overridden key configuration."));
            Assert.That(markdown, Does.Not.Contain("## key"));
            Assert.That(markdown, Does.Contain("[`Key`](#key)"));
        }

        /// <summary>
        /// Verifies duplicate category names (case-insensitive) within a single type are rejected on load and by both reference generators.
        /// </summary>
        [Test]
        public void DuplicateCategoryWithinTypeThrows()
        {
            var config = new DuplicateCategoryConfig { Name = "Test" };
            const string message = "has multiple CodeGenCategoryAttribute declarations for category 'key'.";
            Assert.That(Assert.ThrowsAsync<InvalidOperationException>((Func<Task>)(() => config.PrepareAsync(config, config))).Message, Does.Contain(message));

            using var directory = new TestDirectory();
            Assert.That(Assert.Throws<InvalidOperationException>((Action)(() => MarkdownDocumentationGenerator.Generate<DuplicateCategoryConfig>(directory: directory.DirectoryPath))).Message, Does.Contain(message));
            Assert.That(Assert.Throws<InvalidOperationException>((Action)(() => JsonSchemaGenerator.Generate<DuplicateCategoryConfig>(new MemoryStream()))).Message, Does.Contain(message));
        }

        /// <summary>
        /// Verifies a property referencing an undeclared category is rejected rather than silently omitted from the documentation.
        /// </summary>
        [Test]
        public void UndeclaredPropertyCategoryThrows()
        {
            var config = new UndeclaredCategoryConfig { Name = "Test" };
            Assert.That(Assert.ThrowsAsync<InvalidOperationException>((Func<Task>)(() => config.PrepareAsync(config, config))).Message,
                Does.Contain("Property 'Missing' references category 'Missing' which is not declared using a CodeGenCategoryAttribute."));

            using var directory = new TestDirectory();
            Assert.That(Assert.Throws<InvalidOperationException>((Action)(() => MarkdownDocumentationGenerator.Generate<UndeclaredCategoryConfig>(directory: directory.DirectoryPath))).Message,
                Does.Contain("references category 'Missing'"));
        }

        /// <summary>
        /// Verifies a category name differing only by case is rejected with a hint to the declared name.
        /// </summary>
        [Test]
        public void CaseMismatchedPropertyCategoryThrows()
        {
            var config = new CaseMismatchCategoryConfig { Name = "Test" };
            Assert.That(Assert.ThrowsAsync<InvalidOperationException>((Func<Task>)(() => config.PrepareAsync(config, config))).Message,
                Does.Contain("references category 'key' which is not declared using a CodeGenCategoryAttribute; the category name must match 'Key' exactly (case-sensitive)."));
        }

        /// <summary>
        /// Overrides the inherited <c>Key</c> category and adds a new category.
        /// </summary>
        [CodeGenClass("OverrideEntity", Title = "Override entity.")]
        [CodeGenCategory("Key", Title = "Overridden key.")]
        [CodeGenCategory("Extra", Title = "Extra configuration.")]
        private sealed class OverrideCategoryConfig : EntityConfig
        {
            /// <summary>
            /// Gets or sets a property in the added category.
            /// </summary>
            [JsonPropertyName("extra")]
            [CodeGenProperty("Extra", Title = "The extra value.")]
            public string Extra { get; set; }
        }

        /// <summary>
        /// Re-declares the inherited category with different casing.
        /// </summary>
        [CodeGenClass("CaseOverrideEntity", Title = "Case override entity.")]
        [CodeGenCategory("key", Title = "Provides the overridden key configuration.")]
        private sealed class CaseOverrideCategoryConfig : EntityConfig { }

        /// <summary>
        /// Declares the same category twice (differing by case only).
        /// </summary>
        [CodeGenClass("DuplicateEntity", Title = "Duplicate entity.")]
        [CodeGenCategory("Key")]
        [CodeGenCategory("key")]
        private sealed class DuplicateCategoryConfig : EntityConfig { }

        /// <summary>
        /// Has a property referencing a category that is not declared.
        /// </summary>
        [CodeGenClass("UndeclaredEntity", Title = "Undeclared entity.")]
        private sealed class UndeclaredCategoryConfig : EntityConfig
        {
            /// <summary>
            /// Gets or sets a property in an undeclared category.
            /// </summary>
            [JsonPropertyName("missing")]
            [CodeGenProperty("Missing", Title = "The missing value.")]
            public string Missing { get; set; }
        }

        /// <summary>
        /// Has a property referencing a declared category using different casing.
        /// </summary>
        [CodeGenClass("CaseMismatchEntity", Title = "Case mismatch entity.")]
        private sealed class CaseMismatchCategoryConfig : EntityConfig
        {
            /// <summary>
            /// Gets or sets a property in a mis-cased category.
            /// </summary>
            [JsonPropertyName("other")]
            [CodeGenProperty("key", Title = "The other value.")]
            public string Other { get; set; }
        }
    }
}
