using NUnit.Framework;
using NUnit.Framework.Legacy;
using OnRamp.Config;
using OnRamp.Test.Config;
using OnRamp.Test.InheritanceFixtures;
using OnRamp.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies script loading, configuration validation, and generated file results.
    /// </summary>
    [TestFixture]
    public class CodeGeneratorTest
    {
        /// <summary>
        /// Verifies missing scripts are reported.
        /// </summary>
        [Test]
        public void A100_Script_DoesNotExist()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync<CodeGenerator>(new CodeGeneratorArgs("DoesNotExist.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'DoesNotExist.yaml' does not exist.", ex.Message);
        }

        /// <summary>
        /// Verifies unsupported script file types are rejected.
        /// </summary>
        [Test]
        public void A110_Script_InvalidFileType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidFileType.xml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidFileType.xml' is invalid: Stream content type is not supported.", ex.Message);
        }

        /// <summary>
        /// Verifies invalid YAML script content is reported.
        /// </summary>
        [Test]
        public void A120_Script_InvalidYamlContent()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidYamlContent.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidYamlContent.yaml' is invalid: The JSON value could not be converted to OnRamp.Scripts.CodeGenScript. Path: $ | LineNumber: 0 | BytePositionInLine: 35.", ex.Message);
        }

        /// <summary>
        /// Verifies invalid JSON script content is reported.
        /// </summary>
        [Test]
        public void A130_Script_InvalidJsonContent()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidJsonContent.json").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidJsonContent.json' is invalid: '<' is an invalid start of a value. Path: $ | LineNumber: 0 | BytePositionInLine: 0.", ex.Message);
        }

        /// <summary>
        /// Verifies empty scripts are rejected.
        /// </summary>
        [Test]
        public void A140_Script_InvalidEmpty()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidEmpty.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidEmpty.yaml' is invalid: Stream is empty.", ex.Message);
        }

        /// <summary>
        /// Verifies scripts require a configuration type.
        /// </summary>
        [Test]
        public void A150_Script_InvalidEmptyConfigType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidEmptyConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidEmptyConfigType.yaml' is invalid: [ConfigType] Value is mandatory.", ex.Message);
        }

        /// <summary>
        /// Verifies script configuration types must derive from the root configuration base.
        /// </summary>
        [Test]
        public void A160_Script_InvalidConfigType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InvalidConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InvalidConfigType.yaml' is invalid: [ConfigType] Type 'OnRamp.Scripts.CodeGenScriptItem' must inherit from ConfigRootBase<TRoot>.", ex.Message);
        }

        /// <summary>
        /// Verifies missing generator types are reported.
        /// </summary>
        [Test]
        public void B100_Generator_DoesNotExist()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorDoesNotExist.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'GeneratorDoesNotExist.yaml' is invalid: [Generate.Type] Type 'OnRamp.Test.Generators.DoesNotExist, OnRamp.Test' does not exist.", ex.Message);
        }

        /// <summary>
        /// Verifies generator and script root configuration types must match.
        /// </summary>
        [Test]
        public void B110_Generator_DiffConfigType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorDiffConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'GeneratorDiffConfigType.yaml' is invalid: [Generate.Type] Type 'OnRamp.Test.Generators.ScriptsGenerator, OnRamp.Test' RootType 'CodeGenScript' must be assignable from the ConfigType 'EntityConfig'.", ex.Message);
        }

        /// <summary>
        /// Verifies a generator targeting a base root accepts a derived root configuration.
        /// </summary>
        [Test]
        public async Task B115_Generator_BaseRootAcceptsDerivedConfigType()
        {
            var generator = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorExtendedRoot.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var root = await generator.LoadConfigAsync(
                new StringReader("{\"name\":\"Person\",\"properties\":[{\"name\":\"Id\",\"sqlName\":\"id\",\"dbType\":\"int\"}]}"),
                StreamContentType.Json);

            ClassicAssert.IsInstanceOf<OnRamp.Test.Config.FinalEntityConfig>(root);
            ClassicAssert.IsInstanceOf<OnRamp.Test.Config.FinalPropertyConfig>(((OnRamp.Test.Config.EntityConfig)root).Properties[0]);
        }

        /// <summary>
        /// Verifies templates can read replacement-only members from config objects declared as base types.
        /// </summary>
        [Test]
        public async Task B116_HandlebarsTemplatesReadReplacementProperties()
        {
            var generator = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorExtendedRoot.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var root = await generator.LoadConfigAsync(
                new StringReader("{\"name\":\"Person\",\"properties\":[{\"name\":\"Id\",\"type\":\"datetime\",\"sqlName\":\"ID\",\"dbType\":\"int\"},{\"name\":\"Code\",\"type\":\"guid\",\"dbType\":\"string\"}]}"),
                StreamContentType.Json);
            var template = new HandlebarsCodeGenerator(
                "{{#each Properties}}{{Name}}:{{#if SqlName}}{{SqlName}}:{{upper SqlName}}{{else}}no-sql-name{{/if}}:{{#if DbType}}{{DbType}}{{#ifeq DbType 'int'}}:integer{{else}}:other{{/ifeq}}{{else}}no-db-type{{/if}}:{{#ifeq Type 'guid'}}{{upper Type}}{{else}}{{Type}}{{/ifeq}};{{/each}}");

            Assert.That(template.Generate(root), Is.EqualTo("Id:ID:ID:int:integer:datetime;Code:no-sql-name:string:other:GUID;"));
        }

        /// <summary>
        /// Verifies scoped types are loaded and exposed to templates for both supported config formats.
        /// </summary>
        [TestCase(StreamContentType.Json, "{\"name\":\"Person\",\"properties\":[{\"name\":\"Item\",\"listTag\":\"list\"}],\"primary\":{\"name\":\"Primary\",\"primaryTag\":\"primary\"}}")]
        [TestCase(StreamContentType.Yaml, "name: Person\nproperties:\n  - name: Item\n    listTag: list\nprimary:\n  name: Primary\n  primaryTag: primary\n")]
        public async Task B117_PropertyScopedReplacementsReachTemplates(StreamContentType contentType, string config)
        {
            var generator = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorScopedRoot.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var root = await generator.LoadConfigAsync(new StringReader(config), contentType);
            var template = new HandlebarsCodeGenerator("{{Primary.PrimaryTag}}:{{#each Properties}}{{ListTag}}{{/each}}");

            Assert.That(template.Generate(root), Is.EqualTo("primary:list"));
        }

        /// <summary>
        /// Verifies generators must implement the required base type.
        /// </summary>
        [Test]
        public void B120_Generator_NotInherits()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorNotInherits.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'GeneratorNotInherits.yaml' is invalid: [Generate.Type] Type 'OnRamp.Test.Generators.NotInheritsGenerator, OnRamp.Test' does not implement CodeGeneratorBase and/or have a default parameterless constructor.", ex.Message);
        }

        /// <summary>
        /// Verifies missing generator templates are reported.
        /// </summary>
        [Test]
        public void B130_Generator_TemplateDoesNotExist()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorTemplateDoesNotExist.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'GeneratorTemplateDoesNotExist.yaml' is invalid: [Generate.Template] Template 'DoesNotExist.hbs' does not exist.", ex.Message);
        }

        /// <summary>
        /// Verifies generator runtime parameters are loaded with their declared types.
        /// </summary>
        [Test]
        public async Task B140_Generator_RuntimeParams()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("GeneratorRuntimeParams.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            ClassicAssert.NotNull(cg);
            ClassicAssert.NotNull(cg.Scripts?.Generators);
            ClassicAssert.AreEqual(1, cg.Scripts.Generators.Count);
            ClassicAssert.AreEqual(3, cg.Scripts.Generators[0].RuntimeParameters.Count);
            ClassicAssert.IsTrue(cg.Scripts.Generators[0].RuntimeParameters.ContainsKey("IsGenOnce"));
            ClassicAssert.AreEqual(false, cg.Scripts.Generators[0].RuntimeParameters["IsGenOnce"]);
            ClassicAssert.IsTrue(cg.Scripts.Generators[0].RuntimeParameters.ContainsKey("Company"));
            ClassicAssert.AreEqual("Xxx", cg.Scripts.Generators[0].RuntimeParameters["Company"]);
            ClassicAssert.IsTrue(cg.Scripts.Generators[0].RuntimeParameters.ContainsKey("AppName"));
            ClassicAssert.AreEqual("Yyy", cg.Scripts.Generators[0].RuntimeParameters["AppName"]);
        }

        /// <summary>
        /// Verifies inherited scripts with unrelated configuration types are rejected.
        /// </summary>
        [Test]
        public void C100_Inherits_DiffConfigType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InheritsDiffConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'InheritsDiffConfigType.yaml' is invalid: Script 'InheritsDiffConfigType2.yaml' is invalid: [ConfigType] Inherited ConfigType 'OnRamp.Test.Config.InheritAlternateConfigType, OnRamp.Test' must be assignable from root ConfigType 'OnRamp.Scripts.CodeGenScript'.", ex.Message);
        }

        /// <summary>
        /// Verifies inherited scripts with matching configuration types load.
        /// </summary>
        [Test]
        public async Task C110_Inherits_SameConfigType()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("InheritsSameConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            ClassicAssert.NotNull(cg);
        }

        /// <summary>
        /// Verifies scripts targeting a base config type can be inherited by a derived config root.
        /// </summary>
        [Test]
        public async Task C120_Inherits_BaseConfigIntoDerivedRoot()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("InheritsExtendedConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));

            ClassicAssert.AreEqual(typeof(OnRamp.Test.Config.FinalEntityConfig), cg.Scripts.GetConfigType());
            ClassicAssert.AreEqual(2, cg.Scripts.Generators!.Count);
        }

        /// <summary>
        /// Verifies a script targeting a derived config type cannot be inherited by a base config root.
        /// </summary>
        [Test]
        public void C130_Inherits_DerivedConfigIntoBaseRoot()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("InheritsBaseFromExtendedConfigType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));

            ClassicAssert.AreEqual("Script 'InheritsBaseFromExtendedConfigType.yaml' is invalid: Script 'GeneratorExtendedRoot.yaml' is invalid: [ConfigType] Inherited ConfigType 'OnRamp.Test.Config.FinalEntityConfig, OnRamp.Test' must be assignable from root ConfigType 'OnRamp.Test.Config.EntityConfig, OnRamp.Test'.", ex.Message);
        }

        /// <summary>
        /// Verifies a local override can inherit a chain of same-name assembly scripts.
        /// </summary>
        [TestCase("SameNameInheritance.yaml")]
        [TestCase("sAmEnAmEiNhErItAnCe")]
        public async Task C140_Inherits_SameNameFromFileAndAssemblies(string inheritedName)
        {
            using var directory = new TestDirectory();
            var scriptsDirectory = Path.Combine(directory.DirectoryPath, "Scripts");
            Directory.CreateDirectory(scriptsDirectory);
            var requested = Path.Combine(directory.DirectoryPath, "SameNameInheritance");
            File.WriteAllText(Path.Combine(scriptsDirectory, "SameNameInheritance.yaml"),
                CreateInheritanceScript("local.txt", typeof(FinalEntityConfig), typeof(RootInheritanceEditor), inheritedName));

            var args = new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly, typeof(ScriptFixtureMarker).Assembly);
            var cg = await CodeGenerator.CreateAsync(args);

            Assert.That(args.ScriptFileName, Is.EqualTo($"{requested}.yaml"));
            Assert.That(cg.Scripts.GetConfigType(), Is.EqualTo(typeof(FinalEntityConfig)));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "base.txt", "assembly.txt", "local.txt" }));
            foreach (var item in cg.Scripts.Generators)
            {
                Assert.That(item.Root, Is.SameAs(cg.Scripts));
                Assert.That(item.Parent, Is.SameAs(cg.Scripts));
            }

            var config = await cg.LoadConfigAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            Assert.That(config, Is.InstanceOf<FinalEntityConfig>());
            Assert.That((List<string>)config.CustomProperties["inheritanceEditors"], Is.EqualTo(new[]
            {
                "MiddleInheritanceEditor:before", "BaseInheritanceEditor:before", "RootInheritanceEditor:before",
                "RootInheritanceEditor:after", "BaseInheritanceEditor:after", "MiddleInheritanceEditor:after"
            }));
        }

        /// <summary>
        /// Verifies extensionless same-name inheritance also resolves and parses JSON scripts.
        /// </summary>
        [Test]
        public async Task C145_Inherits_ExtensionlessSameNameJson()
        {
            using var directory = new TestDirectory();
            var scriptsDirectory = Path.Combine(directory.DirectoryPath, "Scripts");
            Directory.CreateDirectory(scriptsDirectory);
            var requested = Path.Combine(directory.DirectoryPath, "SameNameJson");
            File.WriteAllText(Path.Combine(scriptsDirectory, "SameNameJson.json"),
                "{\"configType\":\"OnRamp.Test.Config.FinalEntityConfig, OnRamp.Test\"," +
                "\"inherits\":[\"SAMENAMEJSON\"]," +
                "\"generators\":[{\"type\":\"OnRamp.Test.Generators.EntityGenerator, OnRamp.Test\"," +
                "\"template\":\"EntityExample.hbs\",\"file\":\"local-json.txt\"}]}");

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "base-json.txt", "local-json.txt" }));
        }

        /// <summary>
        /// Verifies same-name inheritance advances between distinct embedded assemblies.
        /// </summary>
        [Test]
        public async Task C150_Inherits_SameNameAcrossAssemblies()
        {
            var args = new CodeGeneratorArgs("SameNameInheritance.yaml")
                .AddAssembly(typeof(CodeGeneratorTest).Assembly, typeof(ScriptFixtureMarker).Assembly);
            args.Assemblies.Add(typeof(CodeGeneratorTest).Assembly);
            var cg = await CodeGenerator.CreateAsync(args);

            Assert.That(cg.Scripts.GetConfigType(), Is.EqualTo(typeof(ExtendedEntityConfig)));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "base.txt", "assembly.txt" }));
        }

        /// <summary>
        /// Verifies a literal file can inherit the content-folder file before the assembly chain.
        /// </summary>
        [Test]
        public async Task C160_Inherits_SameNameThroughFileSources()
        {
            using var directory = new TestDirectory();
            var scriptsDirectory = Path.Combine(directory.DirectoryPath, "Scripts");
            Directory.CreateDirectory(scriptsDirectory);
            var requested = Path.Combine(directory.DirectoryPath, "SameNameInheritance.yaml");
            File.WriteAllText(requested, CreateInheritanceScript("literal.txt", typeof(FinalEntityConfig), null, requested));
            File.WriteAllText(Path.Combine(scriptsDirectory, "SameNameInheritance.yaml"),
                CreateInheritanceScript("folder.txt", typeof(ExtendedEntityConfig), null, "SameNameInheritance.yaml"));

            var args = new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly, typeof(ScriptFixtureMarker).Assembly);
            var cg = await CodeGenerator.CreateAsync(args);

            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "base.txt", "assembly.txt", "folder.txt", "literal.txt" }));
        }

        /// <summary>
        /// Verifies same-name inheritance from a qualified root probes its sibling Scripts directory.
        /// </summary>
        [Test]
        public async Task C165_Inherits_SameNameRelativeToQualifiedRoot()
        {
            using var directory = new TestDirectory();
            var overrides = Path.Combine(directory.DirectoryPath, "overrides");
            Directory.CreateDirectory(Path.Combine(overrides, "Scripts"));
            var requested = Path.Combine(overrides, "Foo.yaml");
            File.WriteAllText(requested, CreateInheritanceScript("root.txt", typeof(EntityConfig), null, "Foo.yaml"));
            File.WriteAllText(Path.Combine(overrides, "Scripts", "Foo.yaml"),
                CreateInheritanceScript("nested.txt", typeof(EntityConfig), null));

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "nested.txt", "root.txt" }));
        }

        /// <summary>
        /// Verifies same-name inheritance reports when no later source provides the script.
        /// </summary>
        [Test]
        public void C170_Inherits_SameNameWithoutFurtherSource()
        {
            using var directory = new TestDirectory();
            var scriptsDirectory = Path.Combine(directory.DirectoryPath, "Scripts");
            Directory.CreateDirectory(scriptsDirectory);
            var requested = Path.Combine(directory.DirectoryPath, "NoFurtherSource.yaml");
            File.WriteAllText(Path.Combine(scriptsDirectory, "NoFurtherSource.yaml"),
                CreateInheritanceScript("local.txt", typeof(EntityConfig), null, "NoFurtherSource.yaml"));

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            Assert.That(ex.Message, Does.Contain("Script 'NoFurtherSource.yaml' inherits itself but no further source provides it."));
        }

        /// <summary>
        /// Verifies a repeated assembly does not count as a distinct source for the same resource.
        /// </summary>
        [Test]
        public void C171_Inherits_DuplicateAssemblyIsNotAnotherSource()
        {
            var args = new CodeGeneratorArgs("SameNameInheritance.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly);
            args.Assemblies.Add(typeof(CodeGeneratorTest).Assembly);

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(args));
            Assert.That(ex.Message, Does.Contain("inherits itself but no further source provides it."));
        }

        /// <summary>
        /// Verifies cycles are detected using resolved file identities, including path aliases.
        /// </summary>
        [Test]
        public void C180_Inherits_CycleIsReported()
        {
            using var directory = new TestDirectory();
            var first = Path.Combine(directory.DirectoryPath, "First.yaml");
            var second = Path.Combine(directory.DirectoryPath, "Second.yaml");
            var firstAlias = Path.Combine(directory.DirectoryPath, ".", "First.yaml");
            File.WriteAllText(first, CreateInheritanceScript("first.txt", typeof(EntityConfig), null, second));
            File.WriteAllText(second, CreateInheritanceScript("second.txt", typeof(EntityConfig), null, firstAlias));

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs(first).AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            Assert.That(ex.Message, Does.Contain($"Script inheritance cycle detected: '{first}' -> '{second}' -> '{firstAlias}'."));
        }

        /// <summary>
        /// Verifies cycles through embedded resources are detected regardless of request spelling.
        /// </summary>
        [Test]
        public void C185_Inherits_EmbeddedResourceCycleIsReported()
        {
            var args = new CodeGeneratorArgs("ResourceCycleA.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly);
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(args));

            Assert.That(ex.Message, Does.Contain("Script inheritance cycle detected: 'ResourceCycleA.yaml' -> 'ResourceCycleB' -> 'RESOURCECYCLEA'."));
        }

        /// <summary>
        /// Verifies a shared parent can be inherited through separate branches.
        /// </summary>
        [Test]
        public async Task C190_Inherits_SharedParentIsNotCycle()
        {
            using var directory = new TestDirectory();
            var root = Path.Combine(directory.DirectoryPath, "Root.yaml");
            var left = Path.Combine(directory.DirectoryPath, "Left.yaml");
            var right = Path.Combine(directory.DirectoryPath, "Right.yaml");
            var shared = Path.Combine(directory.DirectoryPath, "Shared.yaml");
            File.WriteAllText(root, CreateInheritanceScript("root.txt", typeof(EntityConfig), null, left, right));
            File.WriteAllText(left, CreateInheritanceScript("left.txt", typeof(EntityConfig), null, shared));
            File.WriteAllText(right, CreateInheritanceScript("right.txt", typeof(EntityConfig), null, shared));
            File.WriteAllText(shared, CreateInheritanceScript("shared.txt", typeof(EntityConfig), null));

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs(root).AddAssembly(typeof(CodeGeneratorTest).Assembly));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "shared.txt", "left.txt", "shared.txt", "right.txt", "root.txt" }));
        }

        /// <summary>
        /// Verifies distinct qualified names restart probing even when their basenames match.
        /// </summary>
        [Test]
        public async Task C200_Inherits_DifferentQualifiedNameRestartsProbing()
        {
            using var directory = new TestDirectory();
            var overrideDirectory = Path.Combine(directory.DirectoryPath, "override");
            var baseDirectory = Path.Combine(directory.DirectoryPath, "base");
            Directory.CreateDirectory(Path.Combine(overrideDirectory, "Scripts"));
            Directory.CreateDirectory(baseDirectory);
            var requested = Path.Combine(overrideDirectory, "Same.yaml");
            var parent = Path.Combine(baseDirectory, "Same.yaml");
            File.WriteAllText(Path.Combine(overrideDirectory, "Scripts", "Same.yaml"), CreateInheritanceScript("root.txt", typeof(EntityConfig), null, parent));
            File.WriteAllText(parent, CreateInheritanceScript("parent.txt", typeof(EntityConfig), null));

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly));
            Assert.That(cg.Scripts.Generators.Select(x => x.File), Is.EqualTo(new[] { "parent.txt", "root.txt" }));
        }

        /// <summary>
        /// Verifies same-name inheritance retains configuration type assignability checks.
        /// </summary>
        [Test]
        public void C210_Inherits_SameNameRejectsDerivedParentConfig()
        {
            using var directory = new TestDirectory();
            var scriptsDirectory = Path.Combine(directory.DirectoryPath, "Scripts");
            Directory.CreateDirectory(scriptsDirectory);
            var requested = Path.Combine(directory.DirectoryPath, "SameNameInheritance.yaml");
            File.WriteAllText(Path.Combine(scriptsDirectory, "SameNameInheritance.yaml"),
                CreateInheritanceScript("local.txt", typeof(EntityConfig), null, "SameNameInheritance.yaml"));

            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs(requested).AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            Assert.That(ex.Message, Does.Contain("Inherited ConfigType 'OnRamp.Test.Config.ExtendedEntityConfig, OnRamp.Test' must be assignable from root ConfigType 'OnRamp.Test.Config.EntityConfig, OnRamp.Test'."));
        }

        /// <summary>
        /// Creates a valid script with the specified inherited names.
        /// </summary>
        private static string CreateInheritanceScript(string file, Type configType, Type editorType, params string[] inherits)
        {
            var parents = string.Join(", ", inherits.Select(x => $"'{x.Replace("'", "''")}'"));
            var editor = editorType == null ? string.Empty : $"editorType: {editorType.FullName}, OnRamp.Test\n";
            return $"configType: {configType.FullName}, OnRamp.Test\ninherits: [{parents}]\n{editor}generators:\n" +
                $"- {{ type: 'OnRamp.Test.Generators.EntityGenerator, OnRamp.Test', template: EntityExample.hbs, file: '{file}' }}\n";
        }

        /// <summary>
        /// Records the base script editor's execution alongside inherited editors.
        /// </summary>
        public class BaseInheritanceEditor : IConfigEditor
        {
            /// <summary>
            /// Records execution before configuration preparation.
            /// </summary>
            public Task BeforePrepareAsync(IRootConfig config)
            {
                Record(config, "before");
                return Task.CompletedTask;
            }

            /// <summary>
            /// Records execution after configuration preparation.
            /// </summary>
            public Task AfterPrepareAsync(IRootConfig config)
            {
                Record(config, "after");
                return Task.CompletedTask;
            }

            /// <summary>
            /// Records the editor and phase on the configuration.
            /// </summary>
            private void Record(IRootConfig config, string phase)
            {
                var properties = ((ConfigBase)config).CustomProperties;
                if (!properties.TryGetValue("inheritanceEditors", out var value))
                    properties["inheritanceEditors"] = value = new List<string>();

                ((List<string>)value).Add($"{GetType().Name}:{phase}");
            }
        }

        /// <summary>
        /// Identifies the middle script editor.
        /// </summary>
        public class MiddleInheritanceEditor : BaseInheritanceEditor { }

        /// <summary>
        /// Identifies the root script editor.
        /// </summary>
        public class RootInheritanceEditor : BaseInheritanceEditor { }

        /// <summary>
        /// Verifies missing configuration editor types are reported.
        /// </summary>
        [Test]
        public void D100_Editor_TypeNotFound()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("EditorTypeNotFound.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'EditorTypeNotFound.yaml' is invalid: [EditorType] Type 'OnRamp.Scripts.NotFound' does not exist.", ex.Message);
        }

        /// <summary>
        /// Verifies configuration editors must implement the editor contract.
        /// </summary>
        [Test]
        public void D110_Editor_InvalidType()
        {
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs("EditorInvalidType.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly)));
            ClassicAssert.AreEqual("Script 'EditorInvalidType.yaml' is invalid: [EditorType] Type 'OnRamp.Scripts.CodeGenScript' does not implement IConfigEditor and/or have a default parameterless constructor.", ex.Message);
        }

        /// <summary>
        /// Verifies missing configuration files are reported.
        /// </summary>
        [Test]
        public async Task E100_Config_DoesNotExist()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => cg.GenerateAsync("DoesNotExist.yaml"));
            ClassicAssert.AreEqual("Config 'DoesNotExist.yaml' does not exist.", ex.Message);
        }

        /// <summary>
        /// Verifies unsupported configuration file types are rejected.
        /// </summary>
        [Test]
        public async Task E110_Config_InvalidFileType()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => cg.GenerateAsync("Data/InvalidFileType.xml"));
            ClassicAssert.AreEqual("Config 'Data/InvalidFileType.xml' is invalid: Stream content type is not supported.", ex.Message);
        }

        /// <summary>
        /// Verifies mandatory configuration values are enforced.
        /// </summary>
        [Test]
        public async Task E120_Config_MandatoryValue()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => cg.GenerateAsync("Data/MandatoryValue.yaml"));
            ClassicAssert.AreEqual("Config 'Data/MandatoryValue.yaml' is invalid: [Property.Name] Value is mandatory.", ex.Message);
        }

        /// <summary>
        /// Verifies invalid configuration options are reported.
        /// </summary>
        [Test]
        public async Task E130_Config_InvalidOption()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => cg.GenerateAsync("Data/InvalidOption.yaml"));
            ClassicAssert.AreEqual("Config 'Data/InvalidOption.yaml' is invalid: [Property(Name='Salary').Type] Value 'unknown' is invalid; valid values are: 'string', 'int', 'decimal'.", ex.Message);
        }

        /// <summary>
        /// Verifies duplicate configuration values are rejected when uniqueness is required.
        /// </summary>
        [Test]
        public async Task E140_Config_NonUniqueValue()
        {
            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly));
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => cg.GenerateAsync("Data/NonUniqueValue.yaml"));
            ClassicAssert.AreEqual("Config 'Data/NonUniqueValue.yaml' is invalid: [Property(Name='Amount').Name] Value 'Amount' is not unique.", ex.Message);
        }

        /// <summary>
        /// Verifies generation creates all expected files and statistics.
        /// </summary>
        [Test]
        public async Task F100_Generate_CreateAll()
        {
            if (Directory.Exists("F100"))
                Directory.Delete("F100", true);

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly).AddParameter("Directory", "F100").AddParameter("AppName", "Zzz"));
            var stats = await cg .GenerateAsync("Data/ValidEntity.yaml");

            ClassicAssert.NotNull(stats);
            ClassicAssert.AreEqual(4, stats.CreatedCount);
            ClassicAssert.AreEqual(0, stats.UpdatedCount);
            ClassicAssert.AreEqual(0, stats.NotChangedCount);
            ClassicAssert.AreEqual(4, stats.LinesOfCodeCount);
            ClassicAssert.NotNull(stats.ElapsedMilliseconds);

            ClassicAssert.IsTrue(Directory.Exists("F100"));
            ClassicAssert.AreEqual(4, Directory.GetFiles("F100").Length);

            ClassicAssert.IsTrue(File.Exists("F100/Person.txt"));
            ClassicAssert.AreEqual("Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary", File.ReadAllText("F100/Person.txt"));

            ClassicAssert.IsTrue(File.Exists("F100/Name.txt"));
            ClassicAssert.AreEqual("Name: Person.Name, Type: string", File.ReadAllText("F100/Name.txt"));

            ClassicAssert.IsTrue(File.Exists("F100/Age.txt"));
            ClassicAssert.AreEqual("Name: Person.Age, Type: int", File.ReadAllText("F100/Age.txt"));

            ClassicAssert.IsTrue(File.Exists("F100/Salary.txt"));
            ClassicAssert.AreEqual("Name: Person.Salary, Type: decimal?", File.ReadAllText("F100/Salary.txt"));
        }

        /// <summary>
        /// Verifies generation distinguishes created, updated, and unchanged files.
        /// </summary>
        [Test]
        public async Task F110_Generate_Mix()
        {
            if (Directory.Exists("F110"))
                Directory.Delete("F110", true);

            Directory.CreateDirectory("F110");
            File.WriteAllText("F110/Person.txt", "Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary");
            File.WriteAllText("F110/Name.txt", "Name: Person.Name, Type: xxx");

            var cg = await CodeGenerator.CreateAsync(CodeGeneratorArgs.Create<CodeGeneratorTest>("ValidEntity.yaml").AddParameter("Directory", "F110").AddParameter("AppName", "Zzz"));
            var stats = await cg .GenerateAsync("Data/ValidEntity.yaml");

            ClassicAssert.NotNull(stats);
            ClassicAssert.AreEqual(2, stats.CreatedCount);
            ClassicAssert.AreEqual(1, stats.UpdatedCount);
            ClassicAssert.AreEqual(1, stats.NotChangedCount);
            ClassicAssert.AreEqual(4, stats.LinesOfCodeCount);
            ClassicAssert.NotNull(stats.ElapsedMilliseconds);

            ClassicAssert.IsTrue(Directory.Exists("F110"));
            ClassicAssert.AreEqual(4, Directory.GetFiles("F110").Length);

            ClassicAssert.IsTrue(File.Exists("F110/Person.txt"));
            ClassicAssert.AreEqual("Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary", File.ReadAllText("F110/Person.txt"));

            ClassicAssert.IsTrue(File.Exists("F110/Name.txt"));
            ClassicAssert.AreEqual("Name: Person.Name, Type: string", File.ReadAllText("F110/Name.txt"));

            ClassicAssert.IsTrue(File.Exists("F110/Age.txt"));
            ClassicAssert.AreEqual("Name: Person.Age, Type: int", File.ReadAllText("F110/Age.txt"));

            ClassicAssert.IsTrue(File.Exists("F110/Salary.txt"));
            ClassicAssert.AreEqual("Name: Person.Salary, Type: decimal?", File.ReadAllText("F110/Salary.txt"));
        }

        /// <summary>
        /// Verifies simulation reports changes without writing generated files.
        /// </summary>
        [Test]
        public async Task F120_Generate_Simulation()
        {
            if (Directory.Exists("F120"))
                Directory.Delete("F120", true);

            Directory.CreateDirectory("F120");
            File.WriteAllText("F120/Person.txt", "Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary");
            File.WriteAllText("F120/Name.txt", "Name: Person.Name, Type: xxx");

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml") { IsSimulation = true }.AddAssembly(typeof(CodeGeneratorTest).Assembly).AddParameter("Directory", "F120").AddParameter("AppName", "Zzz"));
            var stats = await cg.GenerateAsync("Data/ValidEntity.yaml");

            ClassicAssert.NotNull(stats);
            ClassicAssert.AreEqual(2, stats.CreatedCount);
            ClassicAssert.AreEqual(1, stats.UpdatedCount);
            ClassicAssert.AreEqual(1, stats.NotChangedCount);
            ClassicAssert.AreEqual(4, stats.LinesOfCodeCount);
            ClassicAssert.NotNull(stats.ElapsedMilliseconds);

            ClassicAssert.IsTrue(Directory.Exists("F120"));
            ClassicAssert.AreEqual(2, Directory.GetFiles("F120").Length);

            ClassicAssert.IsTrue(File.Exists("F120/Person.txt"));
            ClassicAssert.AreEqual("Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary", File.ReadAllText("F120/Person.txt"));

            ClassicAssert.IsTrue(File.Exists("F120/Name.txt"));
            ClassicAssert.AreEqual("Name: Person.Name, Type: xxx", File.ReadAllText("F120/Name.txt"));

            ClassicAssert.IsFalse(File.Exists("F120/Age.txt"));
            ClassicAssert.IsFalse(File.Exists("F120/Salary.txt"));
        }

        /// <summary>
        /// Verifies configuration editors affect generated content.
        /// </summary>
        [Test]
        public async Task F130_Generate_WithConfigEditor()
        {
            if (Directory.Exists("F130"))
                Directory.Delete("F130", true);

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntityWithConfigEditor.yaml").AddAssembly(typeof(CodeGeneratorTest).Assembly).AddParameter("Directory", "F130"));
            var stats = await cg.GenerateAsync("Data/ValidEntity.yaml");

            ClassicAssert.NotNull(stats);
            ClassicAssert.AreEqual(1, stats.CreatedCount);
            ClassicAssert.AreEqual(0, stats.UpdatedCount);
            ClassicAssert.AreEqual(0, stats.NotChangedCount);
            ClassicAssert.AreEqual(1, stats.LinesOfCodeCount);
            ClassicAssert.NotNull(stats.ElapsedMilliseconds);

            ClassicAssert.IsTrue(Directory.Exists("F130"));
            ClassicAssert.AreEqual(1, Directory.GetFiles("F130").Length);

            ClassicAssert.IsTrue(File.Exists("F130/PERSON.txt"));
            ClassicAssert.AreEqual("Name: PERSON, CompanyName: Xxx, AppName: Yyy, Properties: Name, Age, Salary", File.ReadAllText("F130/PERSON.txt"));
        }

        /// <summary>
        /// Verifies unexpected file changes are rejected.
        /// </summary>
        [Test]
        public async Task F140_Generate_ExpectNoChanges_Error()
        {
            if (Directory.Exists("F140"))
                Directory.Delete("F140", true);

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml") { ExpectNoChanges = true }.AddAssembly(typeof(CodeGeneratorTest).Assembly).AddParameter("Directory", "F140"));
            var ex = Assert.ThrowsAsync<CodeGenChangesFoundException>(asyncCode: () => cg.GenerateAsync("Data/ValidEntity.yaml"));
            ClassicAssert.IsTrue(ex.Message.EndsWith("Person.txt' would be created as a result of the code generation."));
        }

        /// <summary>
        /// Verifies unchanged generated files satisfy the no-changes requirement.
        /// </summary>
        [Test]
        public async Task F150_Generate_ExpectNoChanges_Success()
        {
            if (Directory.Exists("F150"))
                Directory.Delete("F150", true);

            Directory.CreateDirectory("F150");
            File.WriteAllText("F150/Person.txt", "Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary");
            File.WriteAllText("F150/Name.txt", "Name: Person.Name, Type: string");
            File.WriteAllText("F150/Age.txt", "Name: Person.Age, Type: int");
            File.WriteAllText("F150/Salary.txt", "Name: Person.Salary, Type: decimal?");

            var cg = await CodeGenerator.CreateAsync(new CodeGeneratorArgs("ValidEntity.yaml") { ExpectNoChanges = true }.AddAssembly(typeof(CodeGeneratorTest).Assembly).AddParameter("Directory", "F150").AddParameter("AppName", "Zzz"));
            var stats = await cg .GenerateAsync("Data/ValidEntity.yaml");

            ClassicAssert.NotNull(stats);
            ClassicAssert.AreEqual(0, stats.CreatedCount);
            ClassicAssert.AreEqual(0, stats.UpdatedCount);
            ClassicAssert.AreEqual(4, stats.NotChangedCount);
            ClassicAssert.AreEqual(4, stats.LinesOfCodeCount);
            ClassicAssert.NotNull(stats.ElapsedMilliseconds);

            ClassicAssert.IsTrue(File.Exists("F150/Person.txt"));
            ClassicAssert.AreEqual("Name: Person, CompanyName: Xxx, AppName: Zzz, Properties: Name, Age, Salary", File.ReadAllText("F150/Person.txt"));

            ClassicAssert.IsTrue(File.Exists("F150/Name.txt"));
            ClassicAssert.AreEqual("Name: Person.Name, Type: string", File.ReadAllText("F150/Name.txt"));

            ClassicAssert.IsTrue(File.Exists("F150/Age.txt"));
            ClassicAssert.AreEqual("Name: Person.Age, Type: int", File.ReadAllText("F150/Age.txt"));

            ClassicAssert.IsTrue(File.Exists("F150/Salary.txt"));
            ClassicAssert.AreEqual("Name: Person.Salary, Type: decimal?", File.ReadAllText("F150/Salary.txt"));
        }
    }
}