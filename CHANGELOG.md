# Change log

Represents the **NuGet** versions.

## v2.5.1
- *Security:* Updated `YamlDotNet` to `18.1.2` to address [CVE-2026-142212](https://github.com/advisories/GHSA-r5w3-c3gf-w53h) (stack exhaustion during recursive YAML node hashing).
- *Security:* Updated `System.Text.Json` to `10.0.16`, the patched .NET 10 LTS package for [CVE-2026-136570](https://github.com/advisories/GHSA-mr7c-36pq-2g89).

## v2.5.0
- *Security:* Updated `YamlDotNet` to `18.1.1` to address [CVE-2026-142212](https://www.cve.org/CVERecord?id=CVE-2026-142212) (uncontrolled recursion via a self-aliasing mapping key).
- *Maintenance:* Aligned NuGet publishing with DbEx: resolve projects relative to the script, validate remote credentials, and clean matching lowercase local-cache identities with explicit errors for unrecognized package names.
- *Enhancement:* Added immutable `CodeGenArtefact` outcomes, ordered per-file statistics, `GenOnceSkippedCount`, and an `OnArtefactProcessed` hook followed by an optional callback. `ICodeGeneratorRunOptions` supplies callback and verbosity settings without changing the existing argument interfaces.
- *Enhancement:* Gen-once patterns support opt-in recursive `**/` searches and relative directories, reject rooted paths and `..` traversal, and report the ordinal-first matched path. Generator `tags` flow through inherited scripts into artefact outcomes.
- *Enhancement:* **Compatibility:** default logging now shows only changed scripts; use `-v` / `--verbose` or `IsVerbose` for all template headers and statistics, plus gen-once skip lines. The overall console footer remains visible.
- *Enhancement:* Added root-declared `CodeGenReplaceAttribute` mappings to use derived configuration types throughout a configuration graph or for a specific owner property. JSON/YAML loading, JSON Schema and Markdown reference generation use the same effective types.
- *Enhancement:* Added `CodeGenOverridePropertyAttribute` to override inherited property metadata and append allowed string options without redeclaring the property. Runtime validation, schema and documentation use the effective metadata; uniqueness checks honor each item's effective setting regardless of collection or map order.
- *Enhancement:* Declared `DefaultValueAttribute` values and default overrides are applied to unset writable properties before validation and custom preparation, as well as being included in generated references. **Compatibility:** previously, declared defaults affected references only; existing configurations with unset writable properties may now receive those defaults.
- *Enhancement:* Scripts targeting a derived configuration root can inherit scripts targeting the same root or a base root, enabling reuse of base generators.
- *Enhancement:* Same-name script inheritance continues from the next lookup source, enabling local and assembly-embedded overrides to extend the original script. Qualified filesystem roots retain their directory for local continuation, and repeated assemblies are probed only once.
- *Enhancement:* Added the opt-in `PrepareChildAsync` helper for added child configurations, including root/parent context and protection against duplicate helper preparation in the same pass.
- *Enhancement:* A `CodeGenCategoryAttribute` re-declared on a derived type now overrides the inherited category (title/description), keeping its inherited position and canonical name, instead of duplicating its documentation section. **Compatibility:** duplicate category names within a single type, and properties referencing an undeclared category (previously silently omitted from the Markdown), now throw an `InvalidOperationException` during preparation and reference generation.
- *Fixed:* Script inheritance cycles and same-name inheritance without a later source now produce clear errors instead of unbounded recursion.
- *Fixed:* Script schema and Markdown generation now use scalar metadata for `editorType` and explicit boolean metadata for `genOnce`.
- *Fixed:* Markdown property-category links now use GitHub-compatible lowercase heading slugs, including multi-word and punctuated categories, and GitHub's `-1`, `-2` page-order numbering for repeated headings (including ATX and Setext headings within class and example markdown), without changing heading text.
- *Fixed:* Markdown documentation and JSON schema generation now emit LF line endings and a single trailing newline regardless of OS, including carriage returns embedded in metadata. Regenerate committed docs/schemas once after upgrading; the change is whitespace-only.

## v2.4.0
- *Enhancement:* Added explicitly invoked `ConfigBase.RequireText` and `ConfigBase.RejectUnknownProperties` instance guards with qualified diagnostics. Existing mandatory, options, and extension-property behavior is unchanged.
- *Enhancement:* Added `ConfigBase.DefaultWhereNull(long?, Func<long?>)` with the existing lazy factory semantics.
- *Enhancement:* JSON Schema and Markdown reference generation now support inferred `long` and `long?` integer properties without adding JSON null or changing existing reference formatting.
- *Enhancement:* Added `CSharpSource.StringLiteral` to emit complete regular C# literals preserving all UTF-16 code units, including lone surrogates, without a Roslyn dependency.
- *Enhancement:* Added `CodeGenPropertyMapAttribute` and `PrepareMapAsync` for string-keyed configuration maps, including preparation, qualified map-entry diagnostics, uniqueness checks, and JSON Schema/Markdown reference generation.
- *Fixed:* YAML duplicate mapping keys are now rejected by both YAML deserialization and YAML-to-JSON conversion.

## v2.3.1
- *Fixed:* YAML-to-JSON conversion now correctly escapes control characters, including tabs, in both `YamlToJsonNode` and `DeserializeYaml`.

## v2.3.0
- *Maintenance:* Updated the NuGet publishing script from the CoreEx template: build before packing, isolate each run's packages, preserve existing feed contents, check command failures, and clear matching local cache versions by default (opt out with `-DeleteFromlocalCache:$false`).
- *Enhancement:* Schema and Markdown reference generation now follow single-valued configuration children, deduplicate repeated types, handle cycles, and reject conflicting configuration names. Child schema references preserve draft-04 annotations using `allOf`.
- *Enhancement:* Added `CodeGenJsonType`, `CodeGenPropertyAttribute.JsonTypes`, and `CodeGenPropertyCollectionAttribute.ItemJsonTypes` for explicit scalar references, including `JsonElement` values and collection items.
- *Enhancement:* Generated references include typed `DefaultValueAttribute` annotations, including explicit nulls, without constructing or preparing configuration objects.
- *Maintenance:* Updated Handlebars.Net to 2.4.3, YamlDotNet to 18.1.0, NUnit to 4.6.1, and both Coverlet packages to 6.0.4. Updated Microsoft.NET.Test.Sdk to 17.13.0 to retain .NET 6 test compatibility; target frameworks and dependency major versions are unchanged.
- *Fixed:* `StringConverter.ToComments` supports nested generic references without interpreting generated braces as comment delimiters.
- *Fixed:* Stream existence checks use the same content-folder paths as stream readers for qualified file names, including extension probing.
- *Fixed:* JSON Schema generation honors `IsMandatory` for configuration, explicitly typed scalar, and string collections. This requires property presence only; collections still allow null and empty arrays and retain their existing defaults.
- *Fixed:* Handlebars mutation helpers report null contexts explicitly, and formatting helpers report null format arguments instead of throwing null-reference errors.

## v2.2.5
- *Fixed:* The generated schema for arrays has been updated to allow of nulls.
- *Fixed:* All dependencies updated to the latest version where applicable (minimize breaking changes).

## v2.2.4
- *Fixed:* `AddParameter` now correctly accepts a value of any type; not just limited to `string` values.

## v2.2.3
- *Fixed*: Updated `System.Text.Json` package depenedency to latest; resolve [Microsoft Security Advisory CVE-2024-43485](https://github.com/advisories/GHSA-8g4q-xg66-9fp4).

## v2.2.2
- *Fixed:* Corrected the YAML to JSON conversion for `long` vs `string` values.

## v2.2.1
- *Fixed:* All dependencies updated to the latest version.

## v2.2.0
- *Enhancement:* Added `ConeGenerator.OnConfigurationLoad` to enable validation and/or mutation of the configuration (`JsonNode`) before deserialization into the corresponding `ConfigBase` type.

## v2.1.0
- *Enhancement:* Added `CodeGenerator.LoadConfigAsync` to enable the loading of the configuration without having to execute the code generation. This is useful when needing to either further validate the configuration prior to execution, or be able to query the configuration without initiating the code generation.
- *Fixed:* All dependencies updated to the latest version.

## v2.0.0
- *Enhancement:* **Breaking change** - underlying JSON serialization has been changed from `Newtonsoft.Json` to `System.Text.Json`, with new `Utility.JsonSerializer` encapsulating logic to enable. The following steps are required to migrate existing usage:
  - Rename all attribute references from `JsonProperty` to `JsonPropertyName`.
  - Remove all attribute references to `[JsonObject(MemberSerialization = MemberSerialization.OptIn)]`; opt-in is the default behavior when leveraging the `CodeGenClassAttribute` attribute.
- *Fixed:* All dependencies updated to the latest version.

## v1.0.8
- *Fixed:* Added comparison context where reporting a file update as a result of using `ExpectNoChanges`.

## v1.0.7
- *Fixed:* `CodeGenerator` now supports inheritance as intended; new `CreateAsync<TCodeGenerator>` added to enable.
- *Fixed:* The `CodeGeneratorArgsBase.ConfigFileName` per script `IRootConfig` instance included within `CodeGenStatistics` per script item execution to enable access from `CodeGenerator`.

## v1.0.6
- *Enhancement:* Added new `set-value` function to allow a variable to be updated from the template when executed.
- *Enhancement:* Added new `add-value` function to allow a variable to be added to from the template when executed.

## v1.0.5
- *Enhancement:* Changed the project to be .NET Standard 2.1 versus targeting specific framework version. This has had the side-effect of losing the ability to execute directly from the command-line. Given this should typically be inherited and then executed, this functionality loss is considered a minor inconvenience.

## v1.0.4
- [*Issue 12:*](https://github.com/Avanade/OnRamp/issues/12) Added `CodeGenPropertyAttribute.IsUnique` to enable configurable property value uniqueness validation checking.

## v1.0.3
- *Republish:* Version updated and republished NuGet to correct issue.

## V1.0.2
- *Removed:* `Database` and related capabilities have been removed; these capabilities now reside in [DbEx](https://github.com/Avanade/DbEx).
- *New:* The database connection capabilities within `ICodeGeneratorArgs` have been moved into a new `ICodeGeneratorDbArgs` to enable this _base_ functionality to be leveraged without the other properties.
- *Enhancement:* The `RuntimeParameters` have been changed from `IDictionary<string, string?>` to `IDictionary<string, object?>` to improve flexibility.
- *Enhancement:* The code-generation has been updated to support async.
- *Enhancement:* The `CodeGenConsoleBase` has been removed and functionality moved into `CodeGenConsole`.

## v1.0.1
- *New:* Initial publish to GitHub/NuGet. This was originally harvested from, and will replace, the core code-generation within [Beef](https://github.com/Avanade/Beef/tree/master/tools/Beef.CodeGen.Core).