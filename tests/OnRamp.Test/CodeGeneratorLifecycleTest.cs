using Microsoft.Extensions.Logging;
using NUnit.Framework;
using OnRamp.Config;
using OnRamp.Scripts;
using OnRamp.Test.Config;
using OnRamp.Test.InheritanceFixtures;
using OnRamp.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace OnRamp.Test
{
    /// <summary>
    /// Verifies configuration loading, pre-deserialization hooks, and isolated generation modes.
    /// </summary>
    [TestFixture]
    public class CodeGeneratorLifecycleTest
    {
        /// <summary>
        /// Verifies JSON and YAML stream loading prepares configuration without creating output files.
        /// </summary>
        [TestCase(StreamContentType.Json, "{\"name\":\"Person\",\"properties\":[{\"name\":\"Age\"}]}")]
        [TestCase(StreamContentType.Yaml, "name: Person\nproperties:\n- name: Age\n")]
        public async Task LoadConfigPreparesWithoutGenerating(StreamContentType type, string text)
        {
            using var directory = new TestDirectory();
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml")
                .AddParameter("Directory", directory.DirectoryPath).AddParameter("Custom", "value");
            var generator = await CodeGenerator.CreateAsync(args);
            using var reader = new StringReader(text);
            var root = (EntityConfig)await generator.LoadConfigAsync(reader, type);
            Assert.That(root.Name, Is.EqualTo("Person"));
            Assert.That(root.CodeGenArgs, Is.SameAs(args));
            Assert.That(root.GetRuntimeParameter<string>("Custom"), Is.EqualTo("value"));
            Assert.That(root.Properties.Count, Is.EqualTo(1));
            Assert.That(root.Properties[0].Root, Is.SameAs(root));
            Assert.That(root.Properties[0].Parent, Is.SameAs(root));
            Assert.That(root.Properties[0].Type, Is.EqualTo("string"));
            Assert.That(Directory.GetFiles(directory.DirectoryPath), Is.Empty);
            Assert.That(reader.Peek(), Is.EqualTo(-1));
        }

        /// <summary>
        /// Verifies a tab delimiter from a YAML interface configuration reaches generated output.
        /// </summary>
        [Test]
        public async Task YamlInterfaceTabDelimiterReachesGeneratedOutput()
        {
            using var directory = new TestDirectory();
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("YamlFileInterface.yaml")
                .AddParameter("Directory", directory.DirectoryPath);
            var generator = await CodeGenerator.CreateAsync(args);
            using var reader = new StringReader("file:\n  delimiter: \"\\t\"\n");

            var statistics = await generator.GenerateAsync(reader, StreamContentType.Yaml);

            Assert.That(statistics.CreatedCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(Path.Combine(directory.DirectoryPath, "delimiter.txt")), Is.EqualTo("\t"));
        }

        /// <summary>
        /// Verifies configuration stream errors include the supplied source name and do not write output.
        /// </summary>
        [TestCase(StreamContentType.Unknown, "name: Person", "Stream content type is not supported.")]
        [TestCase(StreamContentType.Json, "null", "Stream is empty.")]
        [TestCase(StreamContentType.Yaml, "", "Stream is empty.")]
        [TestCase(StreamContentType.Json, "{bad", "invalid")]
        public async Task LoadConfigErrorsRetainSourceContext(StreamContentType type, string text, string message)
        {
            using var directory = new TestDirectory();
            var generator = await CodeGenerator.CreateAsync(CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", directory.DirectoryPath));
            using var reader = new StringReader(text);
            var ex = Assert.ThrowsAsync<CodeGenException>(asyncCode: () => generator.LoadConfigAsync(reader, type, "supplied-config"));
            Assert.That(ex.Message, Does.StartWith("Config 'supplied-config' is invalid:").And.Contain(message));
            Assert.That(Directory.GetFiles(directory.DirectoryPath), Is.Empty);
        }

        /// <summary>
        /// Verifies missing script and configuration arguments fail with domain-specific errors.
        /// </summary>
        [Test]
        public async Task MissingFileArgumentsAreReported()
        {
            Assert.That(Assert.ThrowsAsync<CodeGenException>(asyncCode: () => CodeGenerator.CreateAsync(new CodeGeneratorArgs())).Message,
                Is.EqualTo("Script file name must be specified."));
            var generator = await CodeGenerator.CreateAsync(CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml"));
            Assert.That(Assert.ThrowsAsync<CodeGenException>(asyncCode: () => generator.LoadConfigAsync()).Message,
                Is.EqualTo("Config file must be specified."));
        }

        /// <summary>
        /// Verifies stream generation writes once and recognizes identical output on the next invocation.
        /// </summary>
        [Test]
        public async Task StreamGenerationIsRepeatableAndDetectsUnchangedFiles()
        {
            using var directory = new TestDirectory();
            var generator = await CodeGenerator.CreateAsync(CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", directory.DirectoryPath));
            using var first = new StringReader("{\"name\":\"Person\",\"properties\":[{\"name\":\"Age\",\"type\":\"int\"}]}");
            var created = await generator.GenerateAsync(first, StreamContentType.Json);
            Assert.That(created.CreatedCount, Is.EqualTo(2));
            Assert.That(created.UpdatedCount, Is.Zero);
            Assert.That(created.NotChangedCount, Is.Zero);
            Assert.That(created.LinesOfCodeCount, Is.EqualTo(2));
            Assert.That(created.Artefacts.Select(x => x.Outcome), Is.EqualTo(new[] { CodeGenOutcome.Created, CodeGenOutcome.Created }));
            Assert.That(created.Artefacts.Select(x => Path.GetFileName(x.FullPath)), Is.EqualTo(new[] { "Person.txt", "Age.txt" }));
            Assert.That(created.ElapsedMilliseconds, Is.GreaterThanOrEqualTo(0));
            Assert.That(File.ReadAllText(Path.Combine(directory.DirectoryPath, "Age.txt")), Is.EqualTo("Name: Person.Age, Type: int"));

            using var second = new StringReader("name: Person\nproperties:\n- name: Age\n  type: int\n");
            var unchanged = await generator.GenerateAsync(second, StreamContentType.Yaml);
            Assert.That(unchanged.CreatedCount, Is.Zero);
            Assert.That(unchanged.UpdatedCount, Is.Zero);
            Assert.That(unchanged.NotChangedCount, Is.EqualTo(2));
            Assert.That(unchanged.Artefacts.Select(x => x.Outcome), Is.EqualTo(new[] { CodeGenOutcome.NotChanged, CodeGenOutcome.NotChanged }));
            Assert.That(Directory.GetFiles(directory.DirectoryPath).Select(Path.GetFileName), Is.EquivalentTo(new[] { "Person.txt", "Age.txt" }));

            var updated = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\",\"properties\":[{\"name\":\"Age\",\"type\":\"string\"}]}"), StreamContentType.Json);
            Assert.That(updated.Artefacts.Select(x => x.Outcome), Is.EqualTo(new[] { CodeGenOutcome.NotChanged, CodeGenOutcome.Updated }));
            Assert.That(updated.UpdatedCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(Path.Combine(directory.DirectoryPath, "Age.txt")), Is.EqualTo("Name: Person.Age, Type: string"));
        }

        /// <summary>
        /// Verifies simulation neither creates a nonexistent output directory nor writes generated files.
        /// </summary>
        [Test]
        public async Task SimulationDoesNotCreateOutputDirectory()
        {
            using var directory = new TestDirectory();
            var output = Path.Combine(directory.DirectoryPath, "not-created");
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", output);
            args.IsSimulation = true;
            var generator = await CodeGenerator.CreateAsync(args);
            using var reader = new StringReader("{\"name\":\"Person\"}");
            var stats = await generator.GenerateAsync(reader, StreamContentType.Json);
            Assert.That(stats.CreatedCount, Is.EqualTo(1));
            Assert.That(stats.UpdatedCount, Is.Zero);
            Assert.That(stats.NotChangedCount, Is.Zero);
            Assert.That(stats.Artefacts.Single().IsSimulation, Is.True);
            Assert.That(stats.Artefacts.Single().Outcome, Is.EqualTo(CodeGenOutcome.Created));
            Assert.That(Directory.Exists(output), Is.False);
        }

        /// <summary>
        /// Verifies an expected-no-changes failure leaves an existing artifact untouched.
        /// </summary>
        [Test]
        public async Task ExpectNoChangesDoesNotOverwriteExistingArtifact()
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.DirectoryPath, "Person.txt");
            File.WriteAllText(path, "user content");
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", directory.DirectoryPath);
            args.ExpectNoChanges = true;
            var generator = await CodeGenerator.CreateAsync(args);
            using var reader = new StringReader("{\"name\":\"Person\"}");
            var ex = Assert.ThrowsAsync<CodeGenChangesFoundException>(asyncCode: () => generator.GenerateAsync(reader, StreamContentType.Json));
            Assert.That(ex.Message, Does.Contain("Person.txt").And.Contain("updated"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("user content"));
            Assert.That(Directory.GetFiles(directory.DirectoryPath).Length, Is.EqualTo(1));
        }

        /// <summary>
        /// Verifies non-root configurations cannot be passed directly to generation.
        /// </summary>
        [Test]
        public async Task GenerateRejectsNonRootConfiguration()
        {
            var generator = await CodeGenerator.CreateAsync(CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml"));
            var ex = Assert.Throws<ArgumentException>((System.Action)(() => generator.GenerateAsync(new PropertyConfig())));
            Assert.That(ex.ParamName, Is.EqualTo("config"));
            Assert.That(ex.Message, Does.Contain("IRootConfig"));
        }

        /// <summary>
        /// Verifies pre-deserialization hooks can change configuration before preparation and preserve context.
        /// </summary>
        [Test]
        public async Task ConfigurationLoadHookRunsBeforePreparation()
        {
            using var directory = new TestDirectory();
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", directory.DirectoryPath);
            var generator = await CodeGenerator.CreateAsync<ObservingGenerator>(args);
            using var reader = new StringReader("{\"name\":\"original\",\"properties\":[{}]}");
            var root = (EntityConfig)await generator.LoadConfigAsync(reader, StreamContentType.Json, "hook-config");
            Assert.That(generator.LoadedNames, Is.EqualTo(new[] { "hook-config" }));
            Assert.That(root.Name, Is.EqualTo("edited"));
            Assert.That(root.Properties[0].Name, Is.EqualTo("EditedProperty"));
            Assert.That(root.Properties[0].Type, Is.EqualTo("string"));
            Assert.That(Directory.GetFiles(directory.DirectoryPath), Is.Empty);
        }

        /// <summary>
        /// Verifies all outcomes are recorded before the hook and callback, with merged statistics.
        /// </summary>
        [Test]
        public async Task ArtefactOutcomesAreRecordedAndNotifiedInOrder()
        {
            using var directory = new TestDirectory();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            var statistics = new CodeGenStatistics();
            var script = generator.Scripts.Generators[0];
            var notified = new List<CodeGenArtefact>();
            ((ICodeGeneratorRunOptions)generator.CodeGenArgs).ArtefactProcessed = artefact =>
            {
                Assert.That(generator.Notifications.Last(), Is.EqualTo($"hook:{artefact.Outcome}"));
                generator.Notifications.Add($"callback:{artefact.Outcome}");
                notified.Add(artefact);
            };

            generator.Process("target.txt", "first", statistics);
            generator.Process("target.txt", "first", statistics);
            generator.Process("target.txt", "second", statistics);
            Assert.That(statistics.ToString(), Is.EqualTo("[Files: Unchanged = 1, Updated = 1, Created = 1]"));

            script.IsGenOnce = true;
            using (var locked = File.Open(Path.Combine(directory.DirectoryPath, "target.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                generator.Process("target.txt", "never written", statistics);
            File.WriteAllText(Path.Combine(directory.DirectoryPath, "z.sql"), "z");
            File.WriteAllText(Path.Combine(directory.DirectoryPath, "a.sql"), "a");
            script.GenOncePattern = "*.sql";
            generator.Process("new.sql", "never written", statistics, "*.sql");

            var outcomes = new[] { CodeGenOutcome.Created, CodeGenOutcome.NotChanged, CodeGenOutcome.Updated, CodeGenOutcome.GenOnceSkipped, CodeGenOutcome.GenOnceSkipped };
            Assert.That(statistics.Artefacts.Select(x => x.Outcome), Is.EqualTo(outcomes));
            Assert.That(notified, Is.EqualTo(statistics.Artefacts));
            Assert.That(generator.Notifications, Is.EqualTo(outcomes.SelectMany(x => new[] { $"hook:{x}", $"callback:{x}" })));
            Assert.That(statistics.Artefacts.All(x => ReferenceEquals(x.Script, script)), Is.True);
            Assert.That(statistics.Artefacts.Take(3).All(x => x.MatchedPath == null && !x.IsGenOnce && !x.IsSimulation), Is.True);
            Assert.That(statistics.Artefacts.Take(3).All(x => x.Tags.Count == 0), Is.True);
            Assert.That(statistics.Artefacts[3].MatchedPath, Is.EqualTo(Path.Combine(directory.DirectoryPath, "target.txt")));
            Assert.That(statistics.Artefacts[4].FullPath, Is.EqualTo(Path.Combine(directory.DirectoryPath, "new.sql")));
            Assert.That(statistics.Artefacts[4].MatchedPath, Is.EqualTo(Path.Combine(directory.DirectoryPath, "a.sql")));
            Assert.That(statistics.Artefacts.Skip(3).All(x => x.IsGenOnce), Is.True);
            Assert.That(statistics.GenOnceSkippedCount, Is.EqualTo(2));
            Assert.That(File.ReadAllText(Path.Combine(directory.DirectoryPath, "target.txt")), Is.EqualTo("second"));
            Assert.That(File.Exists(Path.Combine(directory.DirectoryPath, "new.sql")), Is.False);

            var merged = new CodeGenStatistics { ElapsedMilliseconds = 10 };
            merged.Add(statistics);
            Assert.That(merged.Artefacts, Is.EqualTo(statistics.Artefacts));
            Assert.That(merged.LinesOfCodeCount, Is.EqualTo(3));
            Assert.That(merged.ToString(), Is.EqualTo("[Files: Unchanged = 1, Updated = 1, Created = 1, GenOnceSkipped = 2]"));
            Assert.That(merged.ToSummaryString(), Is.EqualTo("[10ms, Files: Unchanged = 1, Updated = 1, Created = 1, GenOnceSkipped = 2, TotalLines = 3]"));
            Assert.Throws<NotSupportedException>((System.Action)(() => ((IList<CodeGenArtefact>)merged.Artefacts).Clear()));
        }

        /// <summary>
        /// Verifies simulation reports every outcome without creating or changing files.
        /// </summary>
        [Test]
        public async Task SimulationReportsOutcomesWithoutWriting()
        {
            using var directory = new TestDirectory();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            generator.CodeGenArgs.IsSimulation = true;
            var statistics = new CodeGenStatistics();
            var existing = Path.Combine(directory.DirectoryPath, "existing.txt");
            File.WriteAllText(existing, "original");

            generator.Process("new.txt", "new", statistics);
            generator.Process("existing.txt", "changed", statistics);
            generator.Process("existing.txt", "original", statistics);
            generator.Scripts.Generators[0].IsGenOnce = true;
            generator.Process("existing.txt", "ignored", statistics);

            Assert.That(statistics.Artefacts.Select(x => x.Outcome), Is.EqualTo(new[] { CodeGenOutcome.Created, CodeGenOutcome.Updated, CodeGenOutcome.NotChanged, CodeGenOutcome.GenOnceSkipped }));
            Assert.That(statistics.Artefacts.All(x => x.IsSimulation), Is.True);
            Assert.That(File.Exists(Path.Combine(directory.DirectoryPath, "new.txt")), Is.False);
            Assert.That(File.ReadAllText(existing), Is.EqualTo("original"));
        }

        /// <summary>
        /// Verifies no-changes failures neither write nor record or notify the offending artefact.
        /// </summary>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task ExpectNoChangesDoesNotRecordRejectedArtefact(bool existing, bool simulation)
        {
            using var directory = new TestDirectory();
            var output = Path.Combine(directory.DirectoryPath, "output");
            var path = Path.Combine(output, "target.txt");
            if (existing)
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(path, "original");
            }

            var generator = await CreateArtefactObserver(output);
            generator.CodeGenArgs.ExpectNoChanges = true;
            generator.CodeGenArgs.IsSimulation = simulation;
            ((ICodeGeneratorRunOptions)generator.CodeGenArgs).ArtefactProcessed = _ => Assert.Fail("Rejected artefacts must not invoke the callback.");
            var statistics = new CodeGenStatistics();

            Assert.Throws<CodeGenChangesFoundException>((System.Action)(() => generator.Process("target.txt", "changed", statistics)));
            Assert.That(statistics.Artefacts, Is.Empty);
            Assert.That(statistics.CreatedCount + statistics.UpdatedCount, Is.Zero);
            Assert.That(generator.Notifications, Is.Empty);
            Assert.That(Directory.Exists(output), Is.EqualTo(existing));
            if (existing)
                Assert.That(File.ReadAllText(path), Is.EqualTo("original"));
        }

        /// <summary>
        /// Verifies recursive opt-in, both separators, relative directories, and deterministic matches.
        /// </summary>
        [TestCase("**/*-create.sql", "archive", true)]
        [TestCase("**\\*-create.sql", "archive", true)]
        [TestCase("*-create.sql", "archive", false)]
        [TestCase("archive/*-create.sql", "archive", true)]
        [TestCase("archive\\*-create.sql", "archive", true)]
        [TestCase("archive/*-create.sql", "archive/deeper", false)]
        [TestCase("**/archive/*-create.sql", "archive/deeper", true)]
        public async Task GenOncePatternsRespectSearchScope(string pattern, string existingDirectory, bool skipped)
        {
            using var directory = new TestDirectory();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            var script = generator.Scripts.Generators[0];
            script.IsGenOnce = true;
            script.GenOncePattern = pattern;
            var archive = Path.Combine(directory.DirectoryPath, existingDirectory.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(archive);
            File.WriteAllText(Path.Combine(archive, "z-create.sql"), "z");
            File.WriteAllText(Path.Combine(archive, "a-create.sql"), "a");
            var statistics = new CodeGenStatistics();

            generator.Process("new.sql", "generated", statistics, pattern);

            var artefact = statistics.Artefacts.Single();
            Assert.That(artefact.Outcome, Is.EqualTo(skipped ? CodeGenOutcome.GenOnceSkipped : CodeGenOutcome.Created));
            Assert.That(artefact.MatchedPath, Is.EqualTo(skipped ? Path.Combine(archive, "a-create.sql") : null));
            Assert.That(statistics.GenOnceSkippedCount, Is.EqualTo(skipped ? 1 : 0));
            Assert.That(File.Exists(artefact.FullPath), Is.EqualTo(!skipped));
        }

        /// <summary>
        /// Verifies unsafe or unsupported patterns fail explicitly before writing or recording output.
        /// </summary>
        [TestCase("../*.sql")]
        [TestCase("archive/../*.sql")]
        [TestCase("..\\*.sql")]
        [TestCase("**/../*.sql")]
        [TestCase("/root/*.sql")]
        [TestCase("\\root\\*.sql")]
        [TestCase("C:\\root\\*.sql")]
        [TestCase("C:/root/*.sql")]
        [TestCase("C:*.sql")]
        [TestCase("\\\\server\\share\\*.sql")]
        [TestCase("**/")]
        [TestCase("archive/*/*.sql")]
        public async Task GenOncePatternsRejectInvalidPaths(string pattern)
        {
            using var directory = new TestDirectory();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            generator.Scripts.Generators[0].IsGenOnce = true;
            generator.Scripts.Generators[0].GenOncePattern = pattern;
            var statistics = new CodeGenStatistics();

            var ex = Assert.Throws<CodeGenException>((System.Action)(() => generator.Process("new.sql", "generated", statistics, pattern)));
            Assert.That(ex.Message, Does.Contain("GenOncePattern"));
            Assert.That(statistics.Artefacts, Is.Empty);
            Assert.That(Directory.GetFileSystemEntries(directory.DirectoryPath), Is.Empty);
        }

        /// <summary>
        /// Verifies rendered patterns are used and simulation handles a missing search directory.
        /// </summary>
        [Test]
        public async Task GenOnceUsesRenderedPatternAndHandlesMissingSimulationDirectory()
        {
            using var directory = new TestDirectory();
            var output = Path.Combine(directory.DirectoryPath, "output");
            var generator = await CreateArtefactObserver(output);
            generator.CodeGenArgs.IsSimulation = true;
            var script = generator.Scripts.Generators[0];
            script.IsGenOnce = true;
            script.File = "new-{{Name}}.sql";
            script.GenOncePattern = "**/*-{{Name}}.sql";

            var simulated = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            Assert.That(simulated.Artefacts.Single().Outcome, Is.EqualTo(CodeGenOutcome.Created));
            Assert.That(Directory.Exists(output), Is.False);

            var archive = Path.Combine(output, "archive");
            Directory.CreateDirectory(archive);
            var matched = Path.Combine(archive, "old-Person.sql");
            File.WriteAllText(matched, "previous migration");
            var skipped = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            Assert.That(skipped.Artefacts.Single().Outcome, Is.EqualTo(CodeGenOutcome.GenOnceSkipped));
            Assert.That(skipped.Artefacts.Single().MatchedPath, Is.EqualTo(matched));
        }

        /// <summary>
        /// Verifies YAML tags remain attached to inherited generator items and are snapshotted immutably.
        /// </summary>
        [Test]
        public async Task InheritedScriptTagsReachArtefactOutcomes()
        {
            using var directory = new TestDirectory();
            var args = new CodeGeneratorArgs("SameNameInheritance.yaml") { OutputDirectory = new DirectoryInfo(directory.DirectoryPath), IsSimulation = true }
                .AddAssembly(typeof(CodeGeneratorLifecycleTest).Assembly, typeof(ScriptFixtureMarker).Assembly)
                .AddParameter("Company", "Test").AddParameter("AppName", "Test");
            var generator = await CodeGenerator.CreateAsync(args);
            var statistics = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            var inherited = statistics.Artefacts[0];

            Assert.That(inherited.Tags, Is.EqualTo(new[] { "migration" }));
            Assert.That(inherited.Tags.Contains("MIGRATION", StringComparer.OrdinalIgnoreCase), Is.True);
            Assert.That(statistics.Artefacts[1].Tags, Is.EqualTo(new[] { "extension" }));
            Assert.That(inherited.Script.Tags, Is.EqualTo(new[] { "migration", "MIGRATION" }));
            inherited.Script.Tags.Add("later");
            Assert.That(inherited.Tags, Is.EqualTo(new[] { "migration" }));
            Assert.Throws<NotSupportedException>((System.Action)(() => ((IList<string>)inherited.Tags).Add("mutable")));
        }

        /// <summary>
        /// Verifies quiet logging defers a single header until a script's first changed artefact.
        /// </summary>
        [Test]
        public async Task QuietLoggingOnlyDescribesChangedScripts()
        {
            using var directory = new TestDirectory();
            var logger = new CapturingLogger();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            generator.CodeGenArgs.Logger = logger;
            const string config = "{\"name\":\"Person\",\"properties\":[{\"name\":\"One\"},{\"name\":\"Two\"},{\"name\":\"Three\"}]}";
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            File.Delete(Path.Combine(directory.DirectoryPath, "Two.txt"));
            File.Delete(Path.Combine(directory.DirectoryPath, "Three.txt"));
            logger.Messages.Clear();

            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            Assert.That(logger.Messages, Is.EqualTo(new[]
            {
                "", "Scripts:", " Template: PropertyExample.hbs (Example context)",
                $"    Created -> {Path.Combine(directory.DirectoryPath, "Two.txt")}",
                $"    Created -> {Path.Combine(directory.DirectoryPath, "Three.txt")}",
                "  [Files: Unchanged = 1, Updated = 0, Created = 2]"
            }));

            logger.Messages.Clear();
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            Assert.That(logger.Messages, Is.EqualTo(new[] { "", "Scripts:" }));

            File.WriteAllText(Path.Combine(directory.DirectoryPath, "Three.txt"), "changed");
            logger.Messages.Clear();
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            Assert.That(logger.Messages, Is.EqualTo(new[]
            {
                "", "Scripts:", " Template: PropertyExample.hbs (Example context)",
                $"    Updated -> {Path.Combine(directory.DirectoryPath, "Three.txt")}",
                "  [Files: Unchanged = 2, Updated = 1, Created = 0]"
            }));
            Assert.That(generator.ScriptStatistics.Count, Is.EqualTo(8));
            Assert.That(generator.AfterScriptCount, Is.EqualTo(8));
        }

        /// <summary>
        /// Verifies verbose logging preserves unchanged script details and adds gen-once skip lines.
        /// </summary>
        [Test]
        public async Task VerboseLoggingIncludesUnchangedScriptsAndGenOnceSkips()
        {
            using var directory = new TestDirectory();
            var logger = new CapturingLogger();
            var generator = await CreateArtefactObserver(directory.DirectoryPath);
            generator.CodeGenArgs.Logger = logger;
            ((ICodeGeneratorRunOptions)generator.CodeGenArgs).IsVerbose = true;
            const string config = "{\"name\":\"Person\",\"properties\":[{\"name\":\"One\"}]}";
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            logger.Messages.Clear();

            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            Assert.That(logger.Messages, Is.EqualTo(new[]
            {
                "", "Scripts:", " Template: EntityExample.hbs ", "  [Files: Unchanged = 1, Updated = 0, Created = 0]",
                " Template: PropertyExample.hbs (Example context)", "  [Files: Unchanged = 1, Updated = 0, Created = 0]"
            }));

            generator.Scripts.Generators[1].IsGenOnce = true;
            logger.Messages.Clear();
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            var path = Path.Combine(directory.DirectoryPath, "One.txt");
            Assert.That(logger.Messages, Is.EqualTo(new[]
            {
                "", "Scripts:", " Template: EntityExample.hbs ", "  [Files: Unchanged = 1, Updated = 0, Created = 0]",
                " Template: PropertyExample.hbs (Example context)", $" Skipped (genOnce) -> {path} (matched {path})",
                "  [Files: Unchanged = 0, Updated = 0, Created = 0, GenOnceSkipped = 1]"
            }));

            ((ICodeGeneratorRunOptions)generator.CodeGenArgs).IsVerbose = false;
            logger.Messages.Clear();
            await generator.GenerateAsync(new StringReader(config), StreamContentType.Json);
            Assert.That(logger.Messages, Is.EqualTo(new[] { "", "Scripts:" }));
        }

        /// <summary>
        /// Verifies existing direct implementations work without the optional run-options contract.
        /// </summary>
        [Test]
        public async Task DirectArgumentImplementationUsesQuietDefaults()
        {
            using var directory = new TestDirectory();
            var logger = new CapturingLogger();
            var args = new LegacyGeneratorArgs { ScriptFileName = "ValidEntity.yaml", OutputDirectory = new DirectoryInfo(directory.DirectoryPath), Logger = logger };
            args.Assemblies.Add(typeof(CodeGeneratorLifecycleTest).Assembly);
            args.Parameters.Add("Directory", directory.DirectoryPath);
            Assert.That(args, Is.Not.InstanceOf<ICodeGeneratorRunOptions>());
            var generator = await CodeGenerator.CreateAsync(args);
            var first = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            Assert.That(first.Artefacts.Single().Outcome, Is.EqualTo(CodeGenOutcome.Created));

            logger.Messages.Clear();
            var second = await generator.GenerateAsync(new StringReader("{\"name\":\"Person\"}"), StreamContentType.Json);
            Assert.That(second.Artefacts.Single().Outcome, Is.EqualTo(CodeGenOutcome.NotChanged));
            Assert.That(logger.Messages, Is.EqualTo(new[] { "", "Scripts:" }));
        }

        /// <summary>
        /// Creates an observing generator with isolated output and the standard test script.
        /// </summary>
        private static Task<ArtefactObserver> CreateArtefactObserver(string output)
        {
            var args = CodeGeneratorArgs.Create<CodeGeneratorLifecycleTest>("ValidEntity.yaml").AddParameter("Directory", output);
            args.OutputDirectory = new DirectoryInfo(output);
            return CodeGenerator.CreateAsync<ArtefactObserver>(args);
        }

        /// <summary>
        /// Captures processing hooks while retaining the existing generation lifecycle.
        /// </summary>
        public sealed class ArtefactObserver : CodeGenerator
        {
            /// <summary>
            /// Initializes the observer using the standard creation contract.
            /// </summary>
            public ArtefactObserver(ICodeGeneratorArgs args, CodeGenScript scripts) : base(args, scripts) { }

            /// <summary>
            /// Gets processing notifications in invocation order.
            /// </summary>
            public List<string> Notifications { get; } = new List<string>();

            /// <summary>
            /// Gets statistics supplied to the unchanged before-script hook.
            /// </summary>
            public List<CodeGenStatistics> ScriptStatistics { get; } = new List<CodeGenStatistics>();

            /// <summary>
            /// Gets the number of after-script hook invocations.
            /// </summary>
            public int AfterScriptCount { get; private set; }

            /// <summary>
            /// Processes explicit output through the existing protected virtual method.
            /// </summary>
            public void Process(string file, string content, CodeGenStatistics statistics, string pattern = null) =>
                OnCodeGenerated(new CodeGenOutputArgs(Scripts.Generators[0], null, file, pattern, content), statistics);

            /// <summary>
            /// Captures statistics even when the default implementation emits no header.
            /// </summary>
            protected override void OnBeforeScript(CodeGenScriptItem script, CodeGenStatistics statistics)
            {
                ScriptStatistics.Add(statistics);
                base.OnBeforeScript(script, statistics);
            }

            /// <summary>
            /// Records that the artefact and its count are available before notifications.
            /// </summary>
            protected override void OnArtefactProcessed(CodeGenArtefact artefact, CodeGenStatistics statistics)
            {
                Assert.That(statistics.Artefacts.Last(), Is.SameAs(artefact));
                Assert.That(statistics.CreatedCount + statistics.UpdatedCount + statistics.NotChangedCount + statistics.GenOnceSkippedCount, Is.EqualTo(statistics.Artefacts.Count));
                Notifications.Add($"hook:{artefact.Outcome}");
            }

            /// <summary>
            /// Counts invocations even when the default implementation emits no statistics.
            /// </summary>
            protected override void OnAfterScript(CodeGenScriptItem script, CodeGenStatistics statistics)
            {
                AfterScriptCount++;
                base.OnAfterScript(script, statistics);
            }
        }

        /// <summary>
        /// Captures formatted log messages without depending on console coloring or elapsed time.
        /// </summary>
        internal sealed class CapturingLogger : ILogger
        {
            /// <summary>
            /// Gets messages in emission order.
            /// </summary>
            internal List<string> Messages { get; } = new List<string>();

            /// <inheritdoc/>
            public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;

            /// <inheritdoc/>
            public bool IsEnabled(LogLevel logLevel) => true;

            /// <inheritdoc/>
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter) =>
                Messages.Add(formatter(state, exception));
        }

        /// <summary>
        /// Represents a third-party argument implementation predating optional run settings.
        /// </summary>
        internal sealed class LegacyGeneratorArgs : ICodeGeneratorArgs
        {
            /// <inheritdoc/>
            public string ScriptFileName { get; set; }
            /// <inheritdoc/>
            public string ConfigFileName { get; set; }
            /// <inheritdoc/>
            public DirectoryInfo OutputDirectory { get; set; }
            /// <inheritdoc/>
            public List<Assembly> Assemblies { get; } = new List<Assembly>();
            /// <inheritdoc/>
            public Dictionary<string, object> Parameters { get; } = new Dictionary<string, object>();
            /// <inheritdoc/>
            public ILogger Logger { get; set; }
            /// <inheritdoc/>
            public bool ExpectNoChanges { get; set; }
            /// <inheritdoc/>
            public bool IsSimulation { get; set; }
            /// <inheritdoc/>
            public string ConnectionString { get; set; }
            /// <inheritdoc/>
            public string ConnectionStringEnvironmentVariableName { get; set; }
            /// <inheritdoc/>
            public Func<ICodeGeneratorDbArgs, string> CreateConnectionStringEnvironmentVariableName { get; set; }
            /// <inheritdoc/>
            public bool HasOverriddenConnectionString { get; private set; }

            /// <inheritdoc/>
            public void OverrideConnectionString(string overrideConnectionString = null)
            {
                ConnectionString = overrideConnectionString;
                HasOverriddenConnectionString = true;
            }

            /// <inheritdoc/>
            public T GetParameter<T>(string key, bool throwWhereNotFound = false)
            {
                if (Parameters.TryGetValue(key, out var value))
                    return value is IConvertible ? (T)Convert.ChangeType(value, typeof(T)) : (T)value;
                if (throwWhereNotFound)
                    throw new CodeGenException($"Parameter '{key}' does not exist.");
                return default;
            }

            /// <inheritdoc/>
            public void CopyFrom(ICodeGeneratorArgs args) => throw new NotSupportedException();

            /// <inheritdoc/>
            public void CopyFrom(ICodeGeneratorDbArgs args) => throw new NotSupportedException();
        }

        /// <summary>
        /// Captures and mutates JSON before the normal configuration deserialization and preparation.
        /// </summary>
        public class ObservingGenerator : CodeGenerator
        {
            /// <summary>
            /// Initializes the generator using the standard creation contract.
            /// </summary>
            public ObservingGenerator(ICodeGeneratorArgs args, CodeGenScript scripts) : base(args, scripts) { }

            /// <summary>
            /// Gets source names supplied to the configuration load hook.
            /// </summary>
            public List<string> LoadedNames { get; } = new List<string>();

            /// <summary>
            /// Changes required values before normal validation and defaulting occur.
            /// </summary>
            protected override void OnConfigurationLoad(CodeGenScript script, string fileName, JsonNode json)
            {
                Assert.That(script, Is.SameAs(Scripts));
                LoadedNames.Add(fileName);
                json["name"] = "edited";
                json["properties"][0]["name"] = "EditedProperty";
            }
        }
    }
}
