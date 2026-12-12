# Design: Reduce Binary Size

Specification: [specification.md](specification.md). Its Decisions section is authoritative.
Criterion IDs in the Test Plan (S*, C*, G*, E*, P*, R*, D*) number the success criteria in the
order the specification lists them.

## Architecture & Trade-offs

The architecture choice is **not contested** (`arch_contested = false`). The specification
fixes what is removed. For how to replace it, each decision below has one clearly better
option, backed by throwaway builds. The rule that keeps the three components out reaches
beyond this feature, so it is recorded in
[ADR-015](../../adr-015-size-sensitive-framework-features.md).
[ADR-011](../../adr-011-upx-binary-compression.md) records the LZMA decision.

### Measurements behind the decisions

Static `linux-musl-x64`, Dockerfile toolchain image, demo plan, one machine, median of 30 runs.
"Prototype" is the throwaway binding and regex code from `.tmp/binary-size/`, limited to this
scope (no `Console` and no LINQ replacement). It does **not** track JSON paths. The builds, the NFA
prototype and its comparison program are in `.tmp/binary-size/arch/` (not committed), as reference only.

| Build | Uncompressed | LZMA | Run time unpacked | Run time LZMA |
|---|---:|---:|---:|---:|
| Today (`9ce3cf12`) | 7,984,896 | 2,779,304 | 94 ms | 232 ms |
| Prototype, backtracking matcher | 5,406,144 | 1,881,756 | 55 ms | 150 ms |
| Prototype, every pattern as `[GeneratedRegex]` | 5,491,840 | 1,897,692 | 19 ms | 113 ms |
| **Prototype, NFA matcher (chosen)** | **5,413,408** | **1,882,420** | **23 ms** | **117 ms** |
| Limit | 5,500,000 | 2,000,000 | | 232 ms |

- **The uncompressed limit is tight.** 86 KB are left for path tracking, readable code and
  unminified tables. The LZMA limit has 117 KB to spare.
- The numbers for the final code replace these in `measurements.md` (task 1).

The same prototype with one minimal use of a removed component added back:

| Added back | Uncompressed | LZMA |
|---|---:|---:|
| `new Regex(text)` | +223 KB | +78 KB |
| `JsonSerializer` with a source-generated context for one small record | +576 KB | +201 KB |
| `BrotliStream`, decompress only | +888 KB | +324 KB |
| `generatedRegex.Replace(input, "string")` | +127 KB | +41 KB |

The last row matters: a replacement **string** is parsed at run time, so it links the regex
parser even when the pattern itself is generated.

### Overview

```text
plan JSON ───────► TerraformPlanParser ──► TerraformPlanReader ─┐
mapping JSON ────► AzureMappingFileParser ► PrincipalMappingFileReader ─┤
embedded tables ─► catalogs, icon rules ──► small reader functions ─────┴─► JsonBindingReader
                                                                            (Utf8JsonReader + path)
icon rules / registrations ─► MatchPattern ─► TextPattern (string patterns, NFA)
fixed patterns in code ─────────────────────► [GeneratedRegex], evaluator overloads only
```

### 1. JSON binding: a forward-only reader that tracks the path

**Decision:** hand-written binding over `Utf8JsonReader`, through one shared
`internal ref struct JsonBindingReader` in `Parsing/`. It owns the reader, the path and the
error messages. All bindings use it.

| Option | Verdict |
|---|---|
| **`Utf8JsonReader` with a path stack** | Selected. Reads in document order like `JsonSerializer`, so the first error wins as today. Byte positions are available for every error. |
| `JsonDocument` first, then bind from `JsonElement` (prototype) | Rejected. `JsonElement` has no position, so a wrong type cannot report line and byte. It also reads the whole text before binding, so a later syntax error would hide an earlier type error. |
| Keep `JsonSerializer` metadata and only drop converters | Rejected. The serializer stays linked. |

**Files.** All types are `internal`. Parser and records stay `public` where they are today,
because `TerraformShowRenderer` uses them.

| File | Content |
|---|---|
| `Parsing/JsonBindingReader.cs` | Reader wrapper: objects, arrays, maps, scalars, `JsonElement` values, skip, end-of-document check. |
| `Parsing/JsonBindingPath.cs` | Path frames and path text. |
| `Parsing/TerraformPlanReader.cs`, `TerraformPlanReader.Actions.cs` | Plan records. Split so each file stays below 300 lines. |
| `Parsing/AttributePathReader.cs` | Replaces `ReplacePathsConverter` and `RelevantAttributePathConverter`. Their duplicate segment conversion exists once. |
| `Platforms/Azure/PrincipalMappingFileReader.cs` | Nested and flat mapping file. |
| `Platforms/Azure/MappingSectionReader.cs` | Replaces `MappingSectionJsonConverter`, read side only. |

The six context classes (`TfPlanJsonContext`, `AzureRoleDefinitionsJsonContext`,
`MicrosoftGraphAppRolesJsonContext`, `IdentityCatalogJsonContext`,
`AzureApiDocumentationMappingsJsonContext`, `IconRulesJsonContext`), `UnresolvedGuidsJsonContext`,
the three converters and every `JsonPropertyName` attribute are deleted. `Parsing` then no longer
depends on `Platforms`, so the exemption for `TfPlanJsonContext` disappears from
`ArchitectureBoundaryTests` and from `docs/architecture-rules.md`.

**Property dispatch.** `TerraformPlan` has 15 properties, and CA1502 allows a complexity of 15.
Prefer a static table per record (`Dictionary<string, …>` with `StringComparer.OrdinalIgnoreCase`,
from JSON name to a reader delegate that fills a private mutable draft) over long `if` chains.
Avoid LINQ and value-type generics in the new code; both add native code per instantiation.

**Path rules.** They reproduce `ReadStack.JsonPath()` of System.Text.Json and were checked
against the 1.54 binary:

| Frame | Path part | Example |
|---|---|---|
| object | the property name **as written in the file**, only while its value is read; removed afterwards | `{"address":"a",}` in element 0 → `$.resource_changes[0]` |
| map (dictionary) | the last key, which **stays** after its value was read | `{"a":"x",}` → `$.a` |
| array | the number of elements **completed** | error after element 0 → `[1]` |
| leaf: `JsonElement` values, ignored properties, path arrays, mapping sections | nothing below the property | `$.resource_changes[0].change.before` |
| name with special characters | `['…']` with the escaping of System.Text.Json | `$['foo.bar']` |

**Messages.**

- *Syntax errors* come from `Utf8JsonReader`. Insert `Path: <path> |` before the last
  `LineNumber:`, separated by single spaces. Throw a new `JsonException` that carries path, line and byte position, because
  `AzureMappingFileLoader` reads them.
- *Wrong types:* `DeserializeUnableToConvertValue, <type> Path: <path> | LineNumber: <l> | BytePositionInLine: <b>.`
  The text is a literal. Today it is the resource key that the shipped binary prints, because
  `UseSystemResourceKeys` is on. Line and byte come from `BytesConsumed` (count of `\n` before it,
  bytes after the last one); the reader's own counters are internal.
- *Type names* are literals, for example ``System.Nullable`1[System.Int32]`` and
  ``System.Collections.Generic.IReadOnlyList`1[Oocx.TfPlan2Md.Parsing.ResourceChange]``.
  `typeof(T).ToString()` depends on metadata that trimming may remove.
- The two path-array messages (`replace_paths must be an array of arrays.`,
  `relevant_attributes[].attribute must be an array.`) have no path suffix today and keep none.

**Behaviours that are easy to lose:**

- Names compare with `OrdinalIgnoreCase`. The last duplicate wins, also when the spellings differ.
- `null` list elements stay `null`, `null` map values stay `null`, a `JsonElement` map value
  becomes a `JsonElement` of kind `Null`, and other `null` properties become `null`.
- `"attribute": null` in `relevant_attributes` gives `null`, not an empty list: the serializer never
  calls a converter for `null`. The `null` branch in today's converter is dead code.
- After the root value, read once more. This reports trailing text.
- A string with an invalid escape such as `"\ud800"` makes `GetString` throw
  `InvalidOperationException`. Today that becomes the wrong-type error, so every string read must
  convert it. Otherwise the nested mapping attempt no longer falls back to the flat form.
- `MappingSectionReader` takes the **first** matching `id`/`displayName`, unlike everything else.
- A wrong type in a nested mapping file is swallowed and the flat form reports its own error, for
  example `$.users` for `{"users":{"a":1}}`. Keep both attempts.

`ParseAsync` stays, because `TerraformShowRenderer` uses it. It reads the stream to the end,
drops a UTF-8 byte order mark and uses the same binding.

**`--unresolved-guids`:** `Utf8JsonWriter` with `Indented = true` and
`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`, plus the trailing `"\n"`. Leave `NewLine` at its
default: the serializer uses the same platform default today.

### 2. String patterns: a small NFA matcher

63 distinct patterns reach `MatchPattern` as strings: 46 from the icon rules and 17 from provider
registrations. `MatchPattern` only asks "does it match?".

**Decision:** `internal sealed class TextPattern` in `MarkdownGeneration/Services/`, with
`TextPatternParser` beside it. It compiles a documented subset into an NFA and simulates it.

| Option | Verdict |
|---|---|
| **NFA simulation** | Selected. One source of truth (the JSON). Linear time, no recursion over the input, no timeout needed. A throwaway version gave the same result as .NET in 2.58 million checks over all 63 patterns. |
| `[GeneratedRegex]` for every pattern, looked up by pattern string | Rejected. Identical by construction and 4 ms faster, but it leaves 8 KB below the size limit before path tracking is added, and every icon rule pattern has to be repeated in C#. |
| Backtracking matcher (prototype) | Rejected. 32 ms slower, recursion depth grows with the value, and its "a leading `.*` is anchored" shortcut is wrong: .NET matches `(^azurerm$\|.*/azurerm$)` in `"x\n/azurerm"`, because `.` stops at `\n` and the search restarts. |
| Literal comparisons instead of patterns | Rejected. Changes the icon rule format, and `$` also matches before a final `\n`, which a plain comparison misses. |

**Rules:**

- *Subset:* `(?i)` at the start, literals, `\` before punctuation, `\d`, `.`, `[...]` and `[^...]`
  with ranges, `^`, `$`, `|`, `(...)`, `(?:...)`, `(?!...)`, `?`, `*`, `+`, `{n}`, `{n,}`, `{n,m}`.
  Everything else throws `ArgumentException`, which `MatchPattern` turns into today's
  `ServiceRegistrationException`. This includes lazy quantifiers, a quantifier without an operand,
  `\s`, `\b`, backreferences and unbalanced brackets. Silently misreading a pattern is the main risk.
- *Meaning:* as .NET with `CultureInvariant | ExplicitCapture`. `$` matches at the end and before a
  final `\n`. `.` excludes only `\n`. `\d` is `char.IsDigit` (all Unicode digits).
- *Ignore case:* fold `A-Z` to `a-z` and U+212A (Kelvin sign) to `k`, in the pattern and the value.
  This equals .NET for all ASCII letters over the whole BMP. Do not use `ToLowerInvariant` or
  `ToUpperInvariant`. Reject non-ASCII letters in an ignore-case pattern.
- *Start positions:* compute once whether every path from the start begins with `^`. If so, try
  position 0 only and stop when no state is left. Otherwise add the start state at every position.
  This avoids the measured pitfall: the prototype without it was three times slower.
- *Memory:* `stackalloc` for up to 256 states, arrays above that. Tests build long patterns.

### 3. Fixed patterns in code: `[GeneratedRegex]`

The remaining 20 run-time regular expressions are constants in `MarkdownWriter`,
`SensitiveValueTokens`, `BitbucketMarkdownPostProcessor`, `SemanticFormatting.Identity`,
`AzureAdGroupSummaryRebuilder` and the two `*CaseChangeFilter` classes. They become
`[GeneratedRegex]` methods with the same pattern, options (without `Compiled`) and timeout.

**Every `Replace` uses a `MatchEvaluator`**, also in `IdentityMarkers`, which is generated already
but passes strings. Replacement groups become `match.Groups[1].Value`. Static `Regex` methods that
take a pattern are not allowed.

One entry named `RegexParser` stays in the linker map: `RegexParser.GroupNameFromNumber`, a
144-byte number formatter reached from `Match.Groups`. It is not the parser. The map check names
it as the only allowed exception.

### 4. Embedded tables

The generator emits the UTF-8 bytes of the source file unchanged, as one
`ReadOnlySpan<byte> Utf8` property over constant data. `GetString`, `GetBytes`, `OpenStream` and
the reflection that finds the codec are removed. `EmbeddedJsonPayloads` passes the spans on without
a copy. `GetIconRulesPayload` becomes `TryGetIconRulesPayload(string, out ReadOnlySpan<byte>)`.

*Rejected:* minifying the JSON. It saves 8.7 KB uncompressed and almost nothing packed. With the
bytes unchanged, "same entries as the source file" is a byte comparison. It is the first reserve if
the limit is missed (see Risks).

### 5. Plans without `resource_changes`

**Decision:** `TerraformPlanReader` applies the rule after the root object was read without an
error, so syntax and type errors still come first.

- While reading, it records which of the 11 plan-only sections have a value other than `null`. The
  last duplicate wins here too. `planned_values` is recorded and skipped.
- `resource_changes` missing or `null`: if `format_version` and `terraform_version` are non-empty
  and at least one section is recorded, `ResourceChanges` is an empty list. Otherwise the reader
  throws `TerraformPlanParseException` with the text from the specification.

`ProgramEntry` already prints that exception as `Error: …` with exit code 1, before it writes the
unresolved GUIDs file or the report. Nothing else changes there.

*Rejected:* a `?? []` in `PlanIdentityIndex`. It repairs one reader and leaves the next one exposed,
which is how 1.54.0 broke the 1.37.3 fix. With the parser guaranteeing a list, the guards in
`ResourceChangeStage` and `ReportModelBuilder.Outputs` are dead and are removed.

A resource change without `actions` stays `null` in the model and fails later, as today.

### 6. LZMA for release binaries

`upx --best --lzma --all-filters`, for all five platforms in the existing step.

`--all-filters` removes the filter lottery from the measurements (`--best` alone sometimes skipped
the x86 filter, which moved packed sizes by up to 180 KB). It changed nothing on the three builds
measured here and never makes a file larger. *Rejected:* `--ultra-brute`, as in the Docker image: it
was 6 KB larger on today's binary and is much slower to pack.

### 7. Checking every release binary before upload

Today's check runs `--help` only. A new script `scripts/verify-release-binary.sh <command...>`
converts the demo plan with the demo principal mapping and `--hide-metadata --output <file>`,
removes `\r`, and compares the result with a committed report. A new step in `release.yml` runs it
on every platform after packing and before anything is uploaded; the musl platforms run it in their
container. It writes to a file, because Windows consoles re-encode standard output.

The committed report is a new snapshot, `Snapshots/cli-comprehensive-demo.md`, written by a test that
runs the complete command. PR Validation therefore keeps it current. All platforms equal the same
file, so they equal each other. Existing snapshots do not fit: they come from the report builder and
differ from the command's output.

*Rejected:* upload every platform's report and compare in a later job. The binaries are already
published by then.

### 8. CI size limit

The check stays in `validate-arm64-native`. The number moves into one `MAX_IMAGE_BYTES` variable,
and the error names size, limit, likely cause and ADR-015.

**Choosing the limit:** measure the final native ARM64 image and three trial images, each with one
minimal use of a removed component (as in the table above). The limit is the final size plus half of
the smallest increase, rounded down to 10,000. On x64 that would give 1,920,000 for 1,882,420.

ARM64 images cannot be built locally, because the AOT compiler fails under QEMU. Use a throwaway
branch `size-trial/170` with a temporary workflow that runs on push to that branch only. The same
workflow builds every release platform before and after, packs them and runs the release check.
Delete the branch afterwards. The temporary workflow never reaches this branch.

*Rejected:* scanning the source or the linker map in CI. The size check covers all three components,
and the specification asks for nothing more.

### Risks

| Risk | Mitigation |
|---|---|
| The uncompressed limit is missed | Build and record the size after tasks 2, 4, 6 and 8. Reserves that change no behaviour: minify the tables in the generator (8.7 KB), reduce generic instantiations in the new binding. If it is still missed, stop and report; the Maintainer decides. |
| An error message differs in a rare case | Expected results recorded from the old binary, plus a comparison that damages plans systematically (Test Plan). |
| UPX versions differ per runner (Ubuntu package, Chocolatey) | The release check runs the packed binary on every platform. |

## Test Plan

Test names follow `MethodName_Scenario_ExpectedResult`. Two new helpers:

- **`CliProcess`** starts `dotnet tfplan2md.dll` from the test output folder, with optional standard
  input. This is the complete command, including `runtimeconfig.json`, so its messages equal the
  shipped ones. In-process tests see the long framework texts instead.
- **`TestData/JsonCompatibility/*.json`** holds input cases with the exit code, standard error and,
  for mapping files, the debug details, **recorded from the old binary**. Never edit expected values
  by hand. Each case runs in-process (path, line and byte of the `JsonException`) and through
  `CliProcess` (exact text).

### Coverage matrix

| Criterion | Test or check | Type |
|---|---|---|
| S1 size limits, S2 before/after sizes, S4 run time | Builds and timings in `measurements.md` | Measurement |
| S3 smaller on every platform | Trial workflow, before and after | Measurement |
| C1 limit, C2 trial builds | Trial workflow; sizes and limit in `measurements.md` | Measurement |
| C3 failure message | Run the check step once with a limit below the size | Manual |
| G1 linker map | Build with `IlcGenerateMapFile=true`; search for `Brotli`, `JsonSerializer`, `RegexInterpreter`, `RegexParser`, `SymbolicRegex`, `NonBacktracking`. Only `GroupNameFromNumber` is allowed. | Check |
| G2, G3 searches | The two `git grep` commands of the specification. Comments count, for example in `ValueFormatting.cs`. | Check |
| E1 old and new binaries agree | Comparison script, see below | Comparison |
| E2 unresolved GUIDs file | `Serialize_QuotesAndNonAsciiText_MatchesRecordedBytes`, `Serialize_NoEntries_MatchesRecordedBytes`; also in the comparison | Unit |
| E3 accepted and rejected input | `Parse_CompatibilityCase_MatchesRecordedResult`, `TryParse_MappingCompatibilityCase_MatchesRecordedResult` | Data-driven |
| E4 error messages | `Run_InvalidPlan_WritesRecordedError`, `Run_InvalidMappingFile_WritesRecordedWarningAndDebugDetails` | CLI process |
| E5 patterns | `IsMatch_EveryRegisteredPattern_EqualsDotNetRegex`, `IsMatch_IgnoreCaseLetter_EqualsDotNetRegexForAllChars`, `Constructor_UnsupportedSyntax_Throws`, `IsMatch_VeryLongValue_Completes`, `Build_TextCorpus_EqualsReferenceRegexes`, `Process_HtmlCorpus_EqualsReferenceRegexes`, and one test per other converted pattern | Unit |
| E6 embedded tables | `Utf8_EveryEmbeddedTable_EqualsSourceFile`, `Load_EveryTable_HasAllSourceEntries` | Unit |
| E7, E8 snapshots and full suite | `git diff` shows no change to existing snapshots; the full suite passes | Suite |
| P1–P3, P5 plans without a list | `Run_PlanWithoutResourceChanges_EqualsPlanWithEmptyList`, `Run_PlanWithNullResourceChanges_EqualsPlanWithEmptyList`, `Run_ErroredPlanWithoutResourceChanges_ShowsWarning`; from file and standard input | CLI process |
| P4 not a plan | `Run_NotAPlan_WritesErrorAndLeavesOutputFilesUntouched`, one case per table row plus `null` sections | CLI process |
| P6 missing `actions` | `Run_ResourceChangeWithoutActions_FailsWithoutReport` | CLI process |
| R1, R2 release | `release.yml` review; trial workflow runs the release check on all six platforms | Workflow |
| R3 Docker | `scripts/smoke-container-platforms.sh` and `validate-arm64-native` already cover it | Existing |
| D1, D2 documentation | `git grep -nE '~5 ?MB' -- docs/architecture.md docs/features.md` is empty; review | Check |

`IsMatch_EveryRegisteredPattern_EqualsDotNetRegex` collects the patterns from all provider
registrations and icon rule files, so a pattern added later is covered without a test change. The
reference is `new Regex(pattern, CultureInvariant | ExplicitCapture)`. Values: each literal
alternative, with upper case, prefixes, suffixes and leading or trailing `\n`, with U+212A, U+0130,
U+0131 and U+017F substituted, Arabic digits for `\d`, and random edits with a fixed seed.

The reference tests for the fixed patterns keep the **old** pattern, options and replacement string
in the test and compare whole results on all snapshot files and crafted edge cases.

### Compatibility cases to record

- **Documents:** empty, only spaces, plain text, `null`, `[]`, `"x"`, trailing text, a second
  document on a new line, comments, byte order mark.
- **Structure:** truncated after a value, inside a string, inside an ignored property and inside
  `before`; trailing comma in an object, a map, an array and the root; missing comma; nesting depth
  64 and 65 in a kept and in an ignored property.
- **Wrong types:** each distinct type the plan binding reads (string, list, map, each record,
  nullable boolean, nullable integer with a fraction and with overflow), both path arrays, and an
  error on line 3 of a formatted file.
- **Names:** other case, escaped characters in the name, a name that needs `['…']`, duplicates in
  both spellings.
- **Values:** `null` for every optional property, `null` in lists and maps, `"\ud800"`, an invalid
  escape, non-ASCII text before the error position.
- **Mapping files:** both forms, both section shapes, `null` display names, incomplete entries,
  duplicate keys that differ in case, wrong types in each section kind, a broken nested file.

### Comparison of old and new binaries

A script in `.tmp/` runs the native builds of `9ce3cf12` and of the final commit on every JSON file
in the repository, as the specification describes, and reports the three groups. It also damages a
set of small plans and mapping files systematically: cut at every byte, replace every value with
every other JSON type, duplicate and re-case every name. Standard output, standard error and exit
code must be equal. Runs per group, files in the second group and differences go into
`measurements.md`.

### Existing tests

- Tests that call `JsonSerializer` with a removed context or converter call the new reader and keep
  their assertions: `ReplacePathsConverterTests`, `Terraform114RecordsParserTests`,
  `PrincipalMappingFileTests`, `PrincipalMappingIdentitySectionsTests`, `NullPrincipalMapperTests`.
- Two tests cover `ReplacePathsConverter.Write`, which production code never calls. They become
  read tests for the same segment kinds.
- `ResourceChangeStage_Build_NullResourceChanges_ReturnsEmptyList` becomes
  `Parse_PlanWithoutResourceChanges_ReturnsEmptyList`.
- The word in G2 must not appear in test code either.

## UAT Plan

**What to validate:** one report that changes, and one that must not.

`uat-plan.json` is an output-only plan **without** `resource_changes`:

- `format_version` `1.2`, `terraform_version` `1.14.0`, `planned_values`, and `configuration` with
  `root_module.outputs` that give two outputs a description.
- `output_changes` with a created string, an updated string, an updated object with one nested change,
  a deleted string and a created sensitive string.
- No `resource_changes`, no resources, no drift. `complete` and `applyable` are `true`.

`uat-plan.md` is rendered from it as usual. The comprehensive demo is the second artifact.

**Validation steps:**

1. Output-only plan: the report shows "No changes" in the summary and the `📤 Outputs` table with all
   five rows, the right symbols and descriptions, and the sensitive value hidden. Tables render on
   GitHub and Azure DevOps. The same file fails with `Unexpected error` in 1.54.1; show that message
   in the UAT description.
2. Comprehensive demo: `git diff` of the regenerated `artifacts/*.md` shows only the version, commit
   and time line. Spot-check icons in Azure and Azure DevOps rows, because all of them now go through
   the new matcher.

## Ordered Tasks

Build the static `linux-musl-x64` binary and record its size after tasks 2, 4, 6 and 8.

- [ ] **Task 1: Baseline** (high, no deps). Build `9ce3cf12` natively. Record sizes, run times and the
      Docker image size in `measurements.md` in this folder. Write the comparison script in `.tmp/`.
      Record the compatibility cases from the old binary and add `CliProcess`. The recorded cases pass
      against the unchanged code. (S2, S4, E3, E4)
- [ ] **Task 2: Plain embedded tables** (high, 1). Change the generator and `EmbeddedJsonPayloads`
      (section 4). Table tests pass. (E6, G2)
- [ ] **Task 3: `TextPattern`** (high, 1). Parser, matcher and comparison tests; `MatchPattern` uses it.
      Invalid patterns still give `ServiceRegistrationException`. (E5)
- [ ] **Task 4: Generated patterns** (high, 1). Convert the 20 fixed patterns, use evaluators
      everywhere, add the reference tests. (E5)
- [ ] **Task 5: JSON reader with path** (high, 1). `JsonBindingReader`, `JsonBindingPath` and their unit
      tests for every path rule and message form. (E3, E4)
- [ ] **Task 6: Plan binding** (high, 5). `TerraformPlanReader` and `AttributePathReader`; `Parse` and
      `ParseAsync` use them; remove context, converters, attributes and the architecture exemption.
      Adapt the existing tests. All recorded plan cases pass. (E3, E4, E8)
- [ ] **Task 7: Plans without `resource_changes`** (high, 6). First write the CLI tests and see them fail
      with `Unexpected error`. Then add the rule (section 5) and remove the two dead guards. Commit as
      `fix:`. (P1–P6)
- [ ] **Task 8: Remaining JSON** (high, 5). Mapping file, catalogs, app roles, role definitions, AzApi
      mappings, icon rules and the unresolved GUIDs writer. Remove the remaining contexts. Check the
      linker map and both searches. (E2, E3, E4, E6, G1–G3)
- [ ] **Task 9: Release binaries** (medium, 8). LZMA in `release.yml`, `verify-release-binary.sh`, the CLI
      snapshot test and the new release step. Adding the snapshot needs `SNAPSHOT_UPDATE_OK`; no existing
      snapshot changes. (R1, R2, E7)
- [ ] **Task 10: Trial builds and CI limit** (medium, 8, 9). Run the trial workflow (section 8), record all
      sizes, set the limit and the message in `pr-validation.yml`, delete the trial branch.
      (S3, C1–C3, R2)
- [ ] **Task 11: Full comparison** (high, 8). Run the comparison script on the final commit, record the
      groups, sizes and run times. Fix every difference. (S1, S2, S4, E1)
- [ ] **Task 12: Documentation and UAT artifacts** (medium, 10, 11).
      `docs/architecture.md`: the two size figures, the file tree and the parser section that name the
      removed contexts, rows for ADR-011 and ADR-015. `docs/features.md`: size and "Terraform Compatibility".
      `docs/architecture-rules.md`: the `JsonSerializer` example and the removed exemption. Fill the final
      sizes into the "Measured" table of ADR-011. Create `uat-plan.json` and `uat-plan.md`, regenerate the
      demo artifacts. (D1, D2)
