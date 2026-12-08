<br/>

![Logo](./images/Logo256x256.png "OnRamp")

<br/>

## Introduction

Provides extended code-generation capabilities that encapsulates [Handlebars](https://handlebarsjs.com/guide/) as the underlying code generator, or more specifically [Handlebars.Net](https://github.com/Handlebars-Net/Handlebars.Net).

This is intended to provide the base for code-generation tooling enabling a rich and orchestrated code-generation experience in addition to the templating and generation enabled using native _Handlebars_. 

<br/>

## Status

[![CI](https://github.com/Avanade/OnRamp/workflows/CI/badge.svg)](https://github.com/Avanade/OnRamp/actions?query=workflow%3ACI) [![NuGet version](https://badge.fury.io/nu/OnRamp.svg)](https://badge.fury.io/nu/OnRamp)

The included [change log](CHANGELOG.md) details all key changes per published version.

<br/>

## Overview

Code generation can be used to greatly accelerate application development where standard coding patterns can be determined and the opportunity to automate exists.

Code generation can bring many or all of the following benefits:
- **Acceleration** of development;
- **Consistency** of approach;
- **Simplification** of implementation;
- **Reusability** of logic;
- **Evolution** of approach over time;
- **Richness** of capabilities with limited effort.

There are generally two types of code generation:
- **Gen-many** - the ability to consistently generate a code artefact multiple times over its lifetime without unintended breaking side-effects. Considered non-maintainable by the likes of developers as contents may change at any time; however, can offer extensible hooks to enable custom code injection where applicable. This approach offers the greatest long-term benefits.
- **Gen-once** - the ability to generate a code artefact once to effectively start the development process. Considered maintainable, and should not be re-generated as this would override custom coded changes.

The code-generation capabilities within _OnRamp_ support both of the above two types.

<br/>

## Capabilities

_OnRamp_ has been created to provide a rich and standardized foundation for orchestrating [Handlebars](https://handlebarsjs.com/guide/)-based code-generation.

<br/>

### Composition

The _OnRamp_ code-generation tooling is composed of the following:

1. [Configuration](#Configuration) - data used as the input to drive the code-generation via the underlying _templates_.
2. [Templates](#Templates) - [Handlebars](https://handlebarsjs.com/guide/) templates that define a specific artefact's content.
3. [Scripts](#Scripts) - orchestrates one or more _templates_ that are used to generate artefacts for a given _configuration_ input.

<br/>

### Configuration

The code-generation is driven by a configuration data source, in this case a YAML or JSON file. This acts as a type of DSL ([Domain Specific Language](https://en.wikipedia.org/wiki/Domain-specific_language)) to define the key characteristics / properties that will be used to generate the required artefacts.

Configuration consists of the following, which each ultimately inherit from [`ConfigBase`](./src/OnRamp/Config/ConfigBase.cs) for their base capabilities:

- **Root node** - inherits from [`ConfigRootBase`](./src/OnRamp/Config/ConfigRootBase.cs) to enable additional runtime parameters ([`IRootConfig`](./src/OnRamp/Config/IRootConfig.cs)).
- **Child nodes** - zero or more child nodes (hierarchical) that inherit from [`ConfigBase<TRoot, TParent>`](./src/OnRamp/Config/ConfigBaseT.cs) that specify the `Root` and `Parent` hierarchy.

The advantage of using a .NET typed class for the configuration is that additional properties (computed at runtime) can be added to aid the code-generation process. The underlying `Prepare` method provides a consistent means to implement this logic at runtime.

The following attributes should be used when defining the .NET Types, as they enable validation, and corresponding schema/documentation generation (where required):

Attribute | Description
-|-
[`CodeGenClassAttribute`](./src/OnRamp/Config/CodeGenClassAttribute.cs) | Defines the schema/documentation details for the .NET class.
[`CodeGenCategoryAttribute`](./src/OnRamp/Config/CodeGenCategoryAttribute.cs) | Defines one or more documentation categories for a .NET class.
[`CodeGenPropertyAttribute`](./src/OnRamp/Config/CodeGenPropertyAttribute.cs) | Defines validation (`IsMandatory`, `IsUnique` and `Options`) and documentation for a property (non-collection).
[`CodeGenPropertyCollectionAttribute`](./src/OnRamp/Config/CodeGenPropertyCollectionAttribute.cs) | Defines validation (`IsMandatory`) and documentation for a collection property.
[`CodeGenPropertyMapAttribute`](./src/OnRamp/Config/CodeGenPropertyMapAttribute.cs) | Defines mandatory and documentation metadata for a string-keyed map of configuration objects.
[`CodeGenJsonType`](./src/OnRamp/Config/CodeGenJsonType.cs) | Defines explicit non-null scalar types for generated references through `CodeGenPropertyAttribute.JsonTypes` or `CodeGenPropertyCollectionAttribute.ItemJsonTypes`; does not change runtime validation.
[`CodeGenReplaceAttribute`](./src/OnRamp/Config/CodeGenReplaceAttribute.cs) | Declares a derived configuration type to use throughout a root configuration graph or for a specific property.
[`CodeGenOverridePropertyAttribute`](./src/OnRamp/Config/CodeGenOverridePropertyAttribute.cs) | Overrides documentation and validation metadata, or appends valid values to an existing string property's options, without redeclaring it.

Configuration types and their metadata can be extended without redeclaring the hierarchy; see [Personalization](#personalization) for type replacements, overrides, and examples.

Added child configurations must be prepared explicitly. For a single optional child, call the protected `PrepareChildAsync` helper from your configuration's `PrepareAsync` override:

```csharp
protected override async Task PrepareAsync()
{
    await base.PrepareAsync().ConfigureAwait(false);
    Primary = await PrepareChildAsync(Primary).ConfigureAwait(false);
}
```

The helper preserves nulls and supplies the current root and owner as the child's parent. It skips a child already successfully prepared with that same root and parent during the current preparation pass, including one prepared by a base implementation. A later preparation pass validates and prepares the child again; calling the child's public `PrepareAsync` directly also always prepares it. No child properties are traversed automatically. The child configuration's declared root and parent types must accept the current root and owner. Attempting to prepare a child that is already being prepared fails explicitly.

For a map of configuration objects, annotate the property and prepare it from `PrepareAsync`:

```csharp
[JsonPropertyName("types")]
[CodeGenPropertyMap("Primary", Title = "Record definitions.", IsMandatory = true)]
public Dictionary<string, TypeConfig>? Types { get; set; }

protected override async Task PrepareAsync()
{
    Types = await PrepareMapAsync(Types, nameof(Types)).ConfigureAwait(false);
}
```

`PrepareMapAsync` supports `Dictionary<string, TConfig>` where `TConfig` derives from `ConfigBase`. It preserves the dictionary instance and keys, prepares each value with the current root and parent, exposes its key as `MapEntryKey`, and applies `IsUnique` validation across values. The map can be required and is followed by both reference generators. YAML input with duplicate mapping keys is rejected by both YAML reader paths.

The configuration must also use the `System.Text.Json` [serializer attributes](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/customize-properties) as [`System.Text.Json`](https://learn.microsoft.com/en-us/dotnet/standard/serialization/) is used internally to perform all JSON deserialization.

For stricter, opt-in validation inside your configuration's `PrepareAsync`, use:

```csharp
RejectUnknownProperties();
Name = RequireText(nameof(Name), Name);
```

These public instance methods on `ConfigBase` use the current configuration for qualified diagnostics. `RequireText` rejects null, empty, and whitespace-only strings without trimming accepted values. `RejectUnknownProperties` checks only the current object's `ExtraProperties` and reports the first unknown key in ordinal order. Neither guard changes automatic `IsMandatory` or `Options` validation; extension properties remain supported unless explicitly rejected.

`ConfigBase.DefaultWhereNull` supports nullable `long` values alongside the existing overloads. Its factory is evaluated (and required to be non-null) only when the supplied value is null. Scalar `long` and `long?` properties infer JSON Schema `integer` in both reference generators; nullable CLR properties do not implicitly add JSON `null`. Compatible explicit `JsonTypes` declarations remain supported.

For generated C# source, `OnRamp.Utility.CSharpSource.StringLiteral(value)` returns a complete quoted regular string literal, not just escaped content. Output is deterministic and ASCII-only, with non-ASCII UTF-16 code units escaped individually, preserving surrogate pairs and lone surrogates without normalization. Null input throws `ArgumentNullException`. Identifier and namespace validation are not provided.

<br/>

#### Example

An example is as follows:

``` csharp
[CodeGenClass("Entity", Title = "'Entity' object.", Description = "The `Entity` object.", Markdown = "This is a _sample_ markdown.", ExampleMarkdown = "This is an `example` markdown.")]
[CodeGenCategory("Key", Title = "Provides the _Key_ configuration.")]
[CodeGenCategory("Collection", Title = "Provides related child (hierarchical) configuration.")]
public class EntityConfig : ConfigRootBase<EntityConfig>
{
    [JsonPropertyName("name")]
    [CodeGenProperty("Key", Title = "The entity name.", IsMandatory = true)]
    public string? Name { get; set; }

    [JsonPropertyName("properties")]
    [CodeGenPropertyCollection("Collection", Title = "The `Property` collection.", IsImportant = true)]
    public List<PropertyConfig>? Properties { get; set; }

    protected override void Prepare()
    {
        Properties = PrepareCollection(Properties);
    }
}

[CodeGenClass("Property", Title = "'Property' object.", Description = "The `Property` object.")]
[CodeGenCategory("Key", Title = "Provides the _Key_ configuration.")]
public class PropertyConfig : ConfigBase<EntityConfig, EntityConfig>
{
    public override string QualifiedKeyName => BuildQualifiedKeyName("Property", Name);

    [JsonPropertyName("name")]
    [CodeGenProperty("Key", Title = "The property name.", IsMandatory = true, IsUnique = true)]
    public string? Name { get; set; }

    [JsonPropertyName("type")]
    [CodeGenProperty("Key", Title = "The property type.", Description = "This is a more detailed description for the property type.", IsImportant = true, Options = new string[] { "string", "int", "decimal" })]
    public string? Type { get; set; }

    [JsonPropertyName("isNullable")]
    [CodeGenProperty("Key", Title = "Indicates whether the property is nullable.")]
    public bool? IsNullable { get; set; }

    protected override void Prepare()
    {
        Type = DefaultWhereNull(Type, () => "string");
    }
}
```

A corresponding configuration YAML example is as follows:

``` yaml
name: Person
properties:
- { name: Name }
- { name: Age, type: int }
- { name: Salary, type: decimal, isNullable: true }
```

<br/>

### Templates

Once the code-gen configuration data source has been defined, one or more templates will be required to define the artefact output. These templates are defined using [Handlebars](https://handlebarsjs.com/guide/) syntax. Template files can be referenced on the file system or added as embedded resources under `Templates`; file-system matches take precedence.

Additionally, Handlebars has been [extended](./src/OnRamp/Utility/HandlebarsHelpers.cs) to add additional capabilities beyond what is available [natively](https://handlebarsjs.com/guide/builtin-helpers.html) to further enable the required generated output. _Note_ that where any of the following documented functions denote `String.Format` will result in the usage of the .NET [`String.Format`](https://docs.microsoft.com/en-us/dotnet/api/system.string.format) where the first argument is the format, and the remainder are considered the arguments referenced by the format.

<br/>

#### Conditional functions

The following functions represent additional Handlebars conditions:

Function | Description
-|-
`ifeq` | Checks that the first argument equals at least one of the subsequent arguments.
`ifne` | Checks that the first argument does not equal any of the subsequent arguments.
`ifle` | Checks that the first argument is less than or equal to the subsequent arguments.
`ifge` | Checks that the first argument is greater than or equal to the subsequent arguments.
`ifval` | Checks that all of the arguments have a non-`null` value.
`ifnull` | Checks that all of the arguments have a `null` value.
`ifor` | Checks that any of the arguments have a `true` value where `bool`; otherwise, non-`null` value.

<br/>

#### String manipulation functions

The following functions perform the specified string manipulation (generally using [`StringConverter`](./src/OnRamp/Utility/StringConverter.cs)) writing the output to the code-generated aretfact:

Function | Description
-|-
`format` | Writes the arguments using `String.Format.`
`lower` | Converts and writes a value as lower case.
`upper` | Converts and writes a value as upper case.
`camel` | Converts and writes a value as camel case.
`pascal` | Converts and writes a value as pascal case.
`private` | Converts and writes a value as private case.
`sentence` | Converts and writes a value as sentence case.
`past-tense` | Converts and writes a value as past tense.
`pluralize` | Converts and writes a singularized value as the plural.
`singularize` | Converts and writes a pluralized value as the single.
`see-comments` | Converts and writes a value as a C# `<see cref="value"/>` comments equivalent.

<br/>

#### Miscellaneous functions

The following functions perform miscellanous operations:

Function | Description
-|-
`indent` | Inserts indent spaces based on the passed count value.
`add` | Adds all the arguments and writes the sum.
`set-value` | Sets the named property value on the underlying data context. Only accepts two arguments, the first being the property name as a string, and the second being the value. Nothing is output.
`add-value` | Adds all the arguments to the named property value on the underlying data context. Accepts at least a single argument, the first being the property name as a string. Where no further arguments are specified will add 1 by default. Nothing is output.

<br/>

#### Troubleshooting functions

As there is no native integrated means to set a breakpoint and debug the template directly, logging and debugger functions have been added to aid troubleshooting.

Function | Description
-|-
`log-error` | Logs ([`ILogger.LogInformation`](https://docs.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loggerextensions.loginformation)) the arguments using `String.Format`.
`log-warning` | Logs ([`ILogger.LogWarning`](https://docs.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loggerextensions.logwarning)) the arguments using `String.Format`.
`log-error` | Logs Logs ([`ILogger.LogError`](https://docs.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loggerextensions.logerror)) the arguments using `String.Format`.
`log-debug` | Logs ([`Debug.WriteLine`](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.debug.writeline)) the arguments using `String.Format`.
`debug` | Logs ([`Debug.WriteLine`](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.debug.writeline)) the arguments using `String.Format`; then invokes  [`Debugger.Break`](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.debugger.break).

Any functions that denote `String.Format` will result in the usage of the .NET [`String.Format`](https://docs.microsoft.com/en-us/dotnet/api/system.string.format) where the first argument is the format, and the remainder are the arguments.

<br/>

#### Example

Example usage is as follows:

``` handlebars
{{#ifeq Type 'int' 'decimal'}}Is a number.{{/ifeq}}
{{format '{0:yyyy-MM-dd HH:mm:ss}' Order.Date}}
{{camel Name}}
{{log-warn 'The name {0} is not valid.' Name}}
{{set-value 'Check' true}}
```

<br/>

### Scripts

To orchestrate the code generation, in terms of the [Templates](#Templates) to be used, a YAML-based script-like file is used. Script files can be referenced on the file system or added as embedded resources under `Scripts`; file-system matches take precedence.

<br/>

#### Root

The following are the root [`CodeGenScript`](./src/OnRamp/Scripts/CodeGenScript.cs) properties:

Property | Description
-|-
`configType` | The expected .NET [Configuration](#Configuration) root node `Type` name (as used by [`Type.GetType`](https://docs.microsoft.com/en-us/dotnet/api/system.type.gettype#System_Type_GetType_System_String_)). This ensures that the code generator will only be executed with the specified configuration source.
`inherits` | A script file can inherit the script configuration from one or more parent script files specified by a script name array. An inherited script may target the same configuration root or a base type of the inheriting script's root; this allows a derived configuration project to reuse generators authored for its base configuration. A script targeting a derived type cannot be inherited by a base-root script.
`editorType` | The .NET `Type` name (as used by [`Type.GetType`](https://docs.microsoft.com/en-us/dotnet/api/system.type.gettype#System_Type_GetType_System_String_)) that provides an opportunity to modify the loaded configuration. The `Type` must implement [`IConfigEditor`](./src/OnRamp/Config/IConfigEditor.cs). This enables runtime changes to configuration where access to the underlying source code for the configuration is unavailable; see [Personalization](#Personalization).
`generators` | A collection of none of more scripted generators.

For each script filename candidate, OnRamp probes the specified file path, then `{directory}/Scripts/{name}`, then embedded resources in the supplied assembly order, and finally OnRamp's own assembly. A local `Scripts/{name}` therefore takes precedence over every assembly, including an extension assembly. When no extension is supplied, the exact name is tried first, then `.yaml`, `.yml`, `.json`, and `.jsn` in that order; each candidate is checked across the sources before trying the next extension.

An `inherits` entry with the same logical name as its declaring script continues probing **after** the declaring source. For example, an extension assembly's `Scripts/Database.yaml` can specify `inherits: [ Database.yaml ]` to inherit the next assembly's copy; chains across multiple sources are supported. Logical-name comparison is case-insensitive (file-system lookup still follows the file system's case rules), and `Database` matches `Database.yaml` through extension probing. An unqualified name is compared with the declaring script's filename; qualified names are compared as paths. Different-name inheritance starts at the beginning of the probe order. Inherited generators are inserted before the declaring script's generators. If no later source supplies a same-name parent, or an inheritance cycle is encountered, OnRamp throws a `CodeGenException`.

<br/>

#### Generators

The following are the `generators` collection [`CodeGenScriptItem`](./src/OnRamp/Scripts/CodeGenScriptItem.cs) properties:

Attribute | Description
-|-
`type` | The .NET `Type` name (as used by [`Type.GetType`](https://docs.microsoft.com/en-us/dotnet/api/system.type.gettype#System_Type_GetType_System_String_)) that will perform the underlying configuration data selection, where the corresponding `Template` will be invoked per selected item. This `Type` must inherit from either [`CodeGeneratorBase<TRootConfig>`](./src/OnRamp/Generators/CodeGeneratorBaseT.cs) or [`CodeGeneratorBase<TRootConfig, TGenConfig>`](./src/OnRamp/Generators/CodeGeneratorBaseT2.cs). The inherited `SelectGenConfig` method should be overridden where applicable to perform the actual selection.
`template` | The name of the [Handlebars template](https://handlebarsjs.com/guide/) that should be used.
`file` | The name of the file (artefact) that will be generated; this also supports _Handlebars_ syntax to enable runtime computation.
`directory` | This is the sub-directory (path) where the file (artefact) will be generated; this also supports _Handlebars_ syntax to enable runtime computation.
`genOnce` | This boolean (`true`/`false`) indicates whether the file is to be only generated once; i.e. only created where it does not already exist (optional).
`genOncePattern` | The rendered file pattern used to find an existing artefact when `genOnce` is `true`. Defaults to `file`. Existing patterns search only the target directory; prefix with `**/` (or `**\`) to search recursively. A relative directory, such as `archive/*.sql`, searches that directory non-recursively. Both separators are supported; rooted paths and `..` traversal are rejected. The ordinal-first match causes generation to be skipped.
`tags` | An optional collection of free-form, case-insensitive artefact tags. Each generator item keeps its declared tags, including through script inheritance.
`text` | The text written to the log / console to enable additional context (optional).

Any other YAML properties specified will be automatically passed in as runtime parameters (name/value pairs); see [`IRootConfig.RuntimeParameters`](./src/OnRamp/Config/IRootConfig.cs).

For example, a migration generator can avoid recreating a migration after it has been moved into an archive subdirectory:

```yaml
generators:
- { type: '...', template: CreateOutboxTable_sql, file: '{{Timestamp}}-01-create-{{lower OutboxSchema}}-outbox-table.sql', directory: Migrations, genOnce: true, genOncePattern: '**/*-01-create-{{lower OutboxSchema}}-outbox-table.sql', tags: [ migration ] }
```

Only a leading `**/` enables recursion; wildcard directory components elsewhere are not supported. Combining it with a relative directory, such as `**/archive/*.sql`, searches recursively within the target's `archive` directory. A skipped gen-once artefact is neither compared nor rewritten.

<br/>

#### Example

An example of a Script YAML file is as follows:

``` yaml
configType: OnRamp.Test.Config.EntityConfig, OnRamp.Test
generators:
- { type: 'OnRamp.Test.Generators.EntityGenerator, OnRamp.Test', template: EntityExample.hbs, directory: "{{lookup RuntimeParameters 'Directory'}}", file: '{{Name}}.txt', Company: Xxx, AppName: Yyy }
- { type: 'OnRamp.Test.Generators.PropertyGenerator, OnRamo.Test', template: PropertyExample.hbs, directory: "{{lookup Root.RuntimeParameters 'Directory'}}", file: '{{Name}}.txt' }
```

A [`CodeGeneratorBase<TRootConfig, TGenConfig>`](./src/OnRamp/Generators/CodeGeneratorBaseT2.cs) example is as follows:

``` csharp
// A generator that is targeted at the Root (EntityConfig); pre-selects automatically.
public class EntityGenerator : CodeGeneratorBase<EntityConfig> { }

// A generator that targets a Child (PropertyConfig); requires selection from the Root config (EntityConfig).
public class PropertyGenerator : CodeGeneratorBase<EntityConfig, PropertyConfig>
{
    protected override IEnumerable<PropertyConfig> SelectGenConfig(EntityConfig config) => config.Properties!;
}
```

<br/>

## Code-generation

To enable code-generation, create a [`CodeGenerator`](./src/OnRamp/CodeGenerator.cs) using `CreateAsync` and [`CodeGeneratorArgs`](./src/OnRamp/CodeGeneratorArgs.cs), including the [script](#Scripts) file name. Creation loads and validates the script configuration.

To perform code-generation, invoke `GenerateAsync` with the [configuration](#Configuration) file input. The configuration is initially parsed and validated, then each of the _generators_ described within the corresponding _script_ file are instantiated, the configuration data selected and iterated, then passed into the [`HandlebarsCodeGenerator`](./src/OnRamp/Utility/HandlebarsCodeGenerator.cs) to perform the code-generation proper against the scripted _template_. A [`CodeGenStatistics`](./src/OnRamp/CodeGenStatistics.cs) is returned providing counts and per-artefact outcomes from the code-generation execution.

The `CodeGenerator` can be inherited to further customize; `OnConfigurationLoad`, `OnBeforeScript`, `OnCodeGenerated`, `OnArtefactProcessed`, and `OnAfterScript` are available for override. Existing overrides of `OnCodeGenerated` should call the base implementation to retain built-in writing, statistics, and outcome notifications.

An example is as follows:

``` csharp
var args = new CodeGeneratorArgs("Script.yaml").AddAssembly(typeof(Program).Assembly);
var cg = await CodeGenerator.CreateAsync(args);
var stats = await cg.GenerateAsync("Configuration.yaml");
```

### Artefact outcomes and run options

`CodeGenStatistics.Artefacts` lists every processed artefact in generation order. Each immutable `CodeGenArtefact` exposes its `Script`, target `FullPath`, `Outcome` (`NotChanged`, `Created`, `Updated`, or `GenOnceSkipped`), `IsGenOnce`, `IsSimulation`, and a read-only snapshot of its `Tags`; generated content is not retained. Tags are deduplicated using ordinal case-insensitive comparison. Use the same comparer when filtering them:

```csharp
var createdMigrations = stats.Artefacts
    .Where(a => a.Outcome == CodeGenOutcome.Created && !a.IsSimulation
        && a.Tags.Contains("migration", StringComparer.OrdinalIgnoreCase))
    .Select(a => a.FullPath)
    .ToList();
```

For `GenOnceSkipped`, `MatchedPath` identifies the existing file that prevented generation; `FullPath` remains the path that would have been written. `GenOnceSkippedCount` is included in formatted statistics only when nonzero. `Add` combines both counts and artefacts. Simulation reports the would-be outcomes with `IsSimulation = true` but writes nothing. `ExpectNoChanges` still throws before writing a changed artefact and does not record or notify that offending artefact.

`CodeGeneratorArgsBase` implements the optional `ICodeGeneratorRunOptions` interface:

```csharp
args.IsVerbose = true;
args.ArtefactProcessed = artefact => Console.WriteLine($"{artefact.Outcome}: {artefact.FullPath}");
```

After recording an artefact and its count in the script's statistics, OnRamp calls the protected virtual `OnArtefactProcessed(CodeGenArtefact, CodeGenStatistics)` hook, then the optional `ArtefactProcessed` callback. This is a callback property, not an event. Exceptions from either notification propagate to the caller.

The existing `ICodeGeneratorArgs` and `ICodeGeneratorDbArgs` contracts are unchanged. Direct third-party implementations need not implement the new interface; absent options mean quiet logging and no callback. Copying arguments copies optional settings when present and resets them to those defaults otherwise.

<br/>

## Console application

[`OnRamp`](./src/OnRamp/Console/CodeGenConsole.cs) has been optimized so that a new console application can reference and inherit the underlying capabilities.

Where executing directly the default command-line options are as follows.

```
Xxx Code Generator.

Usage: Xxx [options]

Options:
  -?|-h|--help              Show help information.
  -s|--script               Script orchestration file/resource name.
  -c|--config               Configuration data file name.
  -o|--output               Output directory path.
  -a|--assembly             Assembly containing embedded resources (multiple can be specified in probing order).
  -p|--param                Parameter expressed as a 'Name=Value' pair (multiple can be specified).
  -cs|--connection-string   Database connection string.
  -cv|--connection-varname  Database connection string environment variable name.
  -enc|--expect-no-changes  Indicates to expect _no_ changes in the artefact output (e.g. error within build pipeline).
  -sim|--simulation         Indicates whether the code-generation is a simulation (i.e. does not create/update any artefacts).
  -v|--verbose              Indicates verbose logging; lists all templates/artefacts, including those unchanged or skipped.
```

By default, a template header is logged once, immediately before its first `Created` or `Updated` line, and its statistics are logged only if it created or updated something. Scripts that only leave files unchanged or skip gen-once files produce no per-script output. The console's overall summary/footer is always logged. Enable `-v` / `--verbose` (or `ICodeGeneratorRunOptions.IsVerbose`) for every template header and statistics line, plus `Skipped (genOnce)` lines identifying both the target and matched file. Existing `OnBeforeScript` and `OnAfterScript` overrides are still invoked for every script.

The recommended approach is to [invoke](#Invoke) the _OnRamp_ capabilities directly and include the required _Scripts_ and _Templates_ as embedded resources to be easily referenced at runtime. Otherwise, the capabilities can be [inherited](#Inherit) and overridden to enhance the experience.

<br/>

### Invoke

Where the out-of-the-box capabiltity of _OnRamp_ is acceptable, then simply invoking the [`CodeGenConsole`](./src/OnRamp/Console/CodeGenConsole.cs) will perform the code-generation using the embedded resources. The command-line arguments need to be passed through to support the standard options. Additional methods exist to specify defaults or change behaviour as required. An example `Program.cs` is as follows.

``` csharp
using OnRamp;
using System.Threading.Tasks;

namespace My.Application
{
    public class Program
    {
        static Task<int> Main(string[] args) => CodeGenConsole.Create<Program>().RunAsync(args);
    }
}
```

<br/>

### Inherit

The [`CodeGenConsoleBase`](./src/OnRamp/Console/CodeGenConsoleBase.cs) is designed to be inherited, with opportunities within to tailor the console application experience via the following key overrideable methods:

Method | Description
-|-
`OnBeforeExecute` | Invoked before the underlying console execution occurs. This provides an opportunity to remove or add to the command-line commands and options. The command-line capabilities are enabled using [`CommandLineUtils`](https://github.com/natemcmaster/CommandLineUtils).
`OnValidation` | Invoked after command parsing is complete and before the underlying code-generation. This provides an opportunity to perform additional validation on the command-line commands and options.
`OnCodeGeneration` | Invoked to instantiate and run a [`CodeGenerator`](./src/OnRamp/CodeGenerator.cs) using the [`CodeGeneratorArgs`](./src/OnRamp/CodeGeneratorArgs.cs) returning the corresponding [`CodeGenStatistics`](./src/OnRamp/CodeGenStatistics.cs). This provides an opportunity to fully manage / orchestrate the code-generation.

For an example of advanced usage, see [`CoreEx.CodeGen`](https://github.com/Avanade/CoreEx/blob/main/src/CoreEx.CodeGen/CodeGenConsole.cs), which uses this capability for its code-generation.


<br/>

## Personalization

Consumers can extend a generator from another project without cloning it. Choose the mechanism that fits:

| Need | Mechanism |
|---|---|
| Add typed configuration properties or specialize a child type | Derive the types and declare `CodeGenReplace` on the derived root. |
| Change inherited metadata, defaults, or allowed options | Use `CodeGenOverrideProperty` on the derived configuration type. |
| Change an inherited category's title or description | Re-declare the same `CodeGenCategory` name on the derived type. |
| Reuse or customize generators and templates | Inherit a base script or override its script/template resources. |
| Add untyped input or computed values | Use `ExtraProperties`, `CustomProperties`, or an `IConfigEditor`. |

### Extend typed configuration

Suppose a base project defines `EntityConfig` with `List<PropertyConfig> Properties`, as in [`OnRamp.Test`](./tests/OnRamp.Test/Config/EntityConfig.cs). In a project referencing it, derive the nested type and root:

```csharp
[CodeGenClass("DatabaseProperty", Title = "Database property.")]
[CodeGenOverrideProperty(nameof(PropertyConfig.Type),
    Description = "The database property type.",
    AppendOptions = new[] { "datetime" },
    DefaultValue = "datetime")]
public class DatabasePropertyConfig : PropertyConfig
{
    [JsonPropertyName("columnName")]
    [CodeGenProperty("Key", Title = "The database column name.")]
    public string? ColumnName { get; set; }
}

[CodeGenReplace(typeof(PropertyConfig), typeof(DatabasePropertyConfig))]
public class DatabaseEntityConfig : EntityConfig
{
}
```

Inheriting `PropertyConfig` alone does not change `List<PropertyConfig>`: the replacement declaration tells OnRamp which concrete type to create. It applies to direct child properties, collection items, and map values declared as `PropertyConfig`. Declarations are gathered from the root class hierarchy; replacements can be chained, but conflicting sibling replacements are rejected. Replacement types must be concrete derived `ConfigBase` types with public parameterless constructors. Select the root through the script's `configType`; the root itself cannot be replaced.

For example, the derived root can load this YAML; the item is a `DatabasePropertyConfig`, and its `Type` defaults to `datetime`:

```yaml
name: Person
properties:
  - name: Created
    columnName: created_at
```

The base property and collection declarations remain unchanged. Consequently, C# code accessing a replacement-specific member through a base-typed property needs a cast or pattern match. Similarly, `Root` and `Parent` retain their declared generic types. Handlebars sees runtime objects, so a template operating on an entity can use:

```handlebars
{{#each Properties}}{{Name}}: {{ColumnName}}{{/each}}
```

Existing templates and generators do not automatically implement behavior for new properties or option values; update or override them where needed.

### Scope a replacement to one property

When the same child type is used in several places, add both `OwnerType` and the CLR `PropertyName` to restrict the mapping:

```csharp
[CodeGenReplace(typeof(PropertyConfig), typeof(DatabasePropertyConfig),
    OwnerType = typeof(EntityConfig),
    PropertyName = nameof(EntityConfig.Properties))]
public class DatabaseEntityConfig : EntityConfig
{
}
```

The scope identifies an owner type and property, not a JSON path; it applies to every instance of that owner and its derived types. It supports direct children, collection items, and string-keyed map values. For the same source type, a scoped mapping wins over a root-wide mapping, and a more-derived owner scope wins over a base-owner scope. Scoped and root-wide mappings can participate in the same replacement chain.

The property must have a `JsonPropertyName` and exactly one code-generation property shape attribute. It cannot be ignored or use a custom converter on the owner, property, property type, or child/item/value type. When different effective types coexist in generated references, give them distinct `CodeGenClass.Name` values to avoid schema and Markdown name collisions.

### Override metadata and defaults

Place `CodeGenOverrideProperty` on the derived configuration class, using the existing CLR property name. It supports `Title`, `Description`, and `Markdown` (collection/map properties), `IsMandatory` and `IsImportant`, and scalar-property `IsUnique`. Boolean overrides use `CodeGenBooleanOverride.Enabled`, `Disabled`, or `Unchanged`. Overrides are applied from base to derived types; use one declaration per property on each class.

For example, `[CodeGenOverrideProperty(nameof(PropertyConfig.Name), IsMandatory = CodeGenBooleanOverride.Disabled)]` makes that inherited property optional on the derived type without redeclaring it.

`AppendOptions` extends a readable string property's existing non-empty `Options` list without overriding the property. Original options come first, then additions from base to derived; duplicates are removed using case-sensitive comparison. It does not replace or remove existing options.

`DefaultValue` replaces the property's declared [`DefaultValueAttribute`](https://learn.microsoft.com/dotnet/api/system.componentmodel.defaultvalueattribute), including an explicit `null`. During preparation, non-null defaults are applied only to writable properties whose current value is null, before mandatory/options validation and the protected `PrepareAsync` override. Existing values, non-nullable value types, and read-only properties are not replaced. An explicit null suppresses an inherited declared default but does not stop custom preparation code from setting a value. Collection/map uniqueness checks also see the effective defaults. Starting with v2.5.0, declared defaults affect runtime preparation as well as references; review existing defaults if that changes your configuration's behavior.

Runtime validation, JSON Schema, Markdown, and Markdown property callbacks use the effective metadata. The generators describe metadata, not arbitrary behavior implemented in `PrepareAsync`.

### Categories

`CodeGenCategory` declarations are inherited, so a derived type documents its base categories plus any it adds, most-derived first. To change an inherited category's `Title` or `Description`, re-declare the same name on the derived type; the derived declaration replaces the inherited one, keeping the inherited category's position, rather than producing a second section. Category names are compared case-insensitively for this, and declaring the same name twice on one type is an error. Every documented property must reference a declared category by its exact (case-sensitive) name; otherwise, preparation and the JSON Schema/Markdown generators throw an `InvalidOperationException` instead of silently omitting the property from the documentation.

### Use the extended root

Choose the derived root in a new script and inherit the base script by name:

```yaml
configType: Example.Extensions.DatabaseEntityConfig, Example.Extensions
inherits: [ BaseEntity.yaml ]
```

The inherited script's `configType` must be the same as, or a base type of, the new root; the reverse and unrelated types are rejected. Base-root generators can run with the derived root. Add any new generators to the new script as needed.

Configure resource lookup with the extension assembly before the base assembly:

```csharp
var args = new CodeGeneratorArgs("DatabaseEntity.yaml", "person.yaml")
    .AddAssembly(typeof(DatabaseEntityConfig).Assembly, typeof(EntityConfig).Assembly);
var generator = await CodeGenerator.CreateAsync(args);
await generator.GenerateAsync();
```

Place embedded scripts and templates under `Scripts` and `Templates`, respectively. An extension can instead name its script `DatabaseEntity.yaml` and specify `inherits: [ DatabaseEntity.yaml ]` to inherit the next copy from the base assembly. Local files take precedence, so check for a local `Scripts/DatabaseEntity.yaml` if a different override loads than expected. See [Scripts](#scripts) for the full probe and inheritance rules.

Generate references from the derived root to include its effective replacement types and metadata:

```csharp
JsonSchemaGenerator.Generate<DatabaseEntityConfig>("database-entity.schema.json");
MarkdownDocumentationGenerator.Generate<DatabaseEntityConfig>(directory: "docs");
```

Create the documentation directory first. Reference generation does not construct or prepare configuration objects. `CodeGenerator` applies replacements when loading JSON or YAML. For direct `System.Text.Json` deserialization, use `OnRamp.Utility.JsonSerializer.CreateOptions(typeof(DatabaseEntityConfig))`; the default serializer options alone do not apply the root's mappings.

Added child objects still require explicit preparation. Use [`PrepareChildAsync`](#configuration) for a single child or the existing collection/map helpers in your `PrepareAsync` override; do not assume that properties are traversed automatically.

### Untyped and runtime personalization

`ConfigBase.ExtraProperties` captures unknown JSON/YAML input on each configuration object as `JsonElement` values. Use `GetExtraProperty<T>` or `TryGetExtraProperty<T>` from C# when typed deserialization is useful. These additions do not become declared typed properties or automatically appear in generated schema and documentation; `RejectUnknownProperties` explicitly rejects them.

`ConfigBase.CustomProperties` is a runtime dictionary for values supplied by code, including editors, and can be accessed by templates. An [`IConfigEditor`](./src/OnRamp/Config/IConfigEditor.cs) can modify the root or its children before or after preparation; specify its assembly-qualified type as `editorType` in a script. Editors need a public parameterless constructor. `BeforePrepareAsync` runs before defaults and validation, while `AfterPrepareAsync` runs after preparation and does not automatically revalidate changes.

For example, an editor can turn an untyped input into a runtime template value:

```csharp
public class EntityEditor : IConfigEditor
{
    public Task BeforePrepareAsync(IRootConfig config)
    {
        var entity = (EntityConfig)config;
        entity.CustomProperties["schema"] = entity.GetExtraProperty("schema", "dbo") ?? "dbo";
        return Task.CompletedTask;
    }
}
```

Register it with `editorType: Example.Extensions.EntityEditor, Example.Extensions`. A template whose context is the entity can read the value using `{{lookup CustomProperties 'schema'}}`.

For earlier access to the parsed input, a derived `CodeGenerator` can override `OnConfigurationLoad` to validate or change the `JsonNode` before deserialization. Runtime and untyped changes do not alter the type-based reference generators.

<br/>

## Utility

Some additional utility capabilites have been provided:

Class | Description
-|-
[`JsonSchemaGenerator`](./src/OnRamp/Utility/JsonSchemaGenerator.cs) | Provides the capability to generate a [JSON Schema](https://json-schema.org/) from the [configuration](#Configuration). This can then be published to the likes of the [JSON Schema Store](https://www.schemastore.org/) so that it can be used in Visual Studio and Visual Studio Code (or other editor of choice) to provide editor intellisense and basic validation.
[`MarkdownDocumentationGenerator`](./src/OnRamp/Utility/MarkdownDocumentationGenerator.cs) | Provides the capability to generate [markdown](https://en.wikipedia.org/wiki/Markdown) documentation files from the [configuration](#Configuration). These can then be published within the owning source code repository or to a wiki to provide corresponding documentation.
[`CSharpSource`](./src/OnRamp/Utility/CSharpSource.cs) | Emits complete quoted C# string literals while preserving every UTF-16 code unit.
[`StringConverter`](./src/OnRamp/Utility/StringConverter.cs) | Provides additional string conversions that are useful where generating code; for example: `ToCamelCase`, `ToPascalCase`, `ToPrivateCase`, `ToSentenceCase`, `ToSnakeCase`, `ToKebabCase`, `ToPastTense`, `ToPlural`, `ToSingle`, `ToComments` and `ToSeeComments`.

<br/>

### Configuration reference generation

The built-in generators follow both single-valued configuration children and collections of configuration children. Each child derives from `ConfigBase` and declares its own `CodeGenClass` and documentation categories:

```csharp
[JsonPropertyName("source")]
[CodeGenProperty("Primary", Title = "Interface source.", IsMandatory = true)]
public SourceConfig? Source { get; set; }
```

`JsonSchemaGenerator` emits an object reference, not an array. It uses `allOf` around child references so property-specific titles, descriptions, and defaults work with JSON Schema draft-04 (siblings of a direct `$ref` would be ignored). `IsMandatory` puts a single child in the containing object's `required` array; an optional child can be omitted but does not automatically accept an explicit JSON null. String-keyed maps use an object schema with `additionalProperties` referencing the value configuration.

`MarkdownDocumentationGenerator` links the property to the child's page and distinguishes objects from collections. Both generators visit each configuration type once per invocation and support repeated and cyclic references. Different CLR types claiming the same `CodeGenClass.Name` fail with a generation error rather than producing ambiguous definitions or pages. Markdown retains custom filenames and callbacks: `fileCreation` runs once per generated page, and `propertyData` runs for every documented property on that page.

#### Explicit scalar types

Use `JsonTypes` for a property's value or `ItemJsonTypes` for collection items. These declarations are required for `JsonElement`, which otherwise could represent any JSON shape:

```csharp
[JsonPropertyName("min")]
[CodeGenProperty("Primary", Title = "Inclusive minimum value.",
    JsonTypes = new[] { CodeGenJsonType.String, CodeGenJsonType.Number })]
public JsonElement Min { get; set; }

[JsonPropertyName("options")]
[CodeGenPropertyCollection("Primary", Title = "Allowed values.",
    ItemJsonTypes = new[] {
        CodeGenJsonType.String, CodeGenJsonType.Number, CodeGenJsonType.Boolean })]
public List<JsonElement>? Options { get; set; }
```

The generated schema for these properties includes:

```json
"min": {
  "type": ["string", "number"],
  "title": "Inclusive minimum value."
},
"options": {
  "type": ["array", "null"],
  "default": [],
  "title": "Allowed values.",
  "items": { "type": ["string", "number", "boolean"] }
}
```

Collections retain OnRamp's existing array-or-null type and implicit empty-array default. Their individual scalar items do **not** accept null, objects, or arrays. Explicit scalar items are documented as scalar types, without linked configuration pages or `CodeGenClass` requirements.

CLR type | Permitted explicit JSON types
-|-
`JsonElement` | Any union of `String`, `Number`, `Integer`, `Boolean`
`string` | `String` only
`bool` | `Boolean` only
`byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | `Integer`, `Number`, or both
`decimal`, `float`, `double` | `Number` only

Nullable CLR types follow the underlying type without adding JSON null. `Number` already includes integers; specifying both `Number` and `Integer` is valid but redundant. Duplicate types are removed and emitted in this fixed order: `String`, `Number`, `Integer`, `Boolean`. One remaining type is emitted as a string rather than a union array.

A null declaration retains existing inference (`string`, `bool?`, `int?`, `decimal?`, string collections, and configuration children/collections). An explicitly empty declaration, undefined enum value, incompatible CLR declaration, unsupported inferred type, or scalar declaration on configuration objects/items fails clearly in **both** generators. These options affect generated references only, not configuration deserialization, preparation, or runtime validation.

#### Declared defaults

Both generators read `System.ComponentModel.DefaultValueAttribute`:

```csharp
[DefaultValue("AzureServiceBus")]
[JsonPropertyName("type")]
[CodeGenProperty("Primary", Title = "Source type.",
    Options = new[] { "AzureServiceBus" })]
public string? Type { get; set; }
```

The schema includes `"default": "AzureServiceBus"` and Markdown shows `Default: "AzureServiceBus"`. Defaults preserve string casing and JSON value types, including Boolean/numeric values and explicit `[DefaultValue(null)]`. A declared collection default replaces the implicit `[]` annotation. A value that cannot be serialized as JSON causes a contextual generation error; it is never quietly converted to a string.

Generation reads metadata only: it does not construct configuration objects, invoke their getters, or call preparation logic. Defaults are annotations, not applied values; consumers remain responsible for their own preparation/defaulting logic.

<br/>

## Other repos

These other _Avanade_ repositories leverage _OnRamp_ to provide code-generation capabilities:
- [CoreEx](https://github.com/Avanade/CoreEx) - .NET framework for enterprise back-end services.
- [DbEx](https://github.com/Avanade/DbEx) - Database and DbUp extensions.
- [NTangle](https://github.com/Avanade/NTangle) - Change Data Capture (CDC) code generation tool and runtime.

<br/>

## License

_OnRamp_ is open source under the [MIT license](./LICENSE) and is free for commercial use.

<br/>

## Contributing

One of the easiest ways to contribute is to participate in discussions on GitHub issues. You can also contribute by submitting pull requests (PR) with code changes. Contributions are welcome. See information on [contributing](./CONTRIBUTING.md), as well as our [code of conduct](https://avanade.github.io/code-of-conduct/).

<br/>

## Security

See our [security disclosure](./SECURITY.md) policy.

<br/>

## Who is Avanade?

[Avanade](https://www.avanade.com) is the leading provider of innovative digital and cloud services, business solutions and design-led experiences on the Microsoft ecosystem, and the power behind the Accenture Microsoft Business Group.
