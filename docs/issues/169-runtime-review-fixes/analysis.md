# Issue: 1.54.0 runtime and SARIF review fixes (11 validated findings)

Source: Maintainer code and architecture review of commit `3ced1afd4e78a1e4eda25d00bb0c271d75ec1e9f` (`v1.54.0`). The Maintainer requested independent validation or rejection of all 11 findings so all valid items can be fixed in one release.

Because `.tmp/review-1.54.0/replay.py` was not present in this checkout, every finding was independently reproduced and verified against `HEAD` (`816a717d`; `src/Oocx.TfPlan2Md/` is unchanged from `v1.54.0` at `3ced1afd`) using the Release binary (`src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md`) and the Release test runner (`src/tests/Oocx.TfPlan2Md.TUnit/bin/Release/net11.0/Oocx.TfPlan2Md.TUnit`). The 34 baseline tests named in the report (`ArchitectureBoundaryTests`, `SensitivityHierarchyTests`, `CodeAnalysisLoaderTests`, `SarifDocumentReaderTests`, `WildcardExpanderTests`) passed (`34/34`).

All 11 findings are **VALID** and reproduced. Synthetic reproduction inputs and outputs used during analysis are in `.tmp/169/` (gitignored).

| # | Finding | Severity | Verdict | Reproduced | Primary `file:line` |
| --- | --- | --- | --- | --- | --- |
| 1 | Nested lists expose sensitive values | Blocker | **VALID** | Yes (AzDO, GitHub, Bitbucket) | `SensitivityHelper.cs:161,174,192` |
| 2 | Literal map keys overwrite changes or crash | High | **VALID** | Yes (collision, reversal, computed tag, exit 1) | `NamedListFlattener.cs:47,64,85`, `SensitivityHelper.cs:174`, `AfterUnknownHelper.cs:142` |
| 3 | Change of JSON type disappears | High | **VALID** | Yes (`bool`/`num` <-> `string`, `haschanges=false`) | `NamedListFlattener.cs:63-75`, `ResourceChangeStage.cs:379` |
| 4 | Presentation controls AzDO change gate | High | **VALID** | Yes (`--show-unchanged-values`, SARIF, empty update) | `AttributeFilteringStage.cs:86`, `DisplayFilteringStage.cs:43`, `ProgramEntry.cs:218` |
| 5 | Identity-based imports disappear | High | **VALID** | Yes (`No changes` for `importing.identity`) | `TerraformPlan.cs:163`, `ResourceChangeStage.cs:199`, `SummaryEnrichmentStage.cs:61` |
| 6 | Pending address move appears complete | Medium | **VALID** | Yes (`Already moved` on `comprehensive-demo`) | `ResourceChangeStage.cs:208`, `docs/features/038-.../specification.md:62` |
| 7 | Current and deposed objects collide | High | **VALID** | Yes (duplicate-key exit 1 with SARIF; unlabeled without) | `TerraformPlan.cs:30`, `ReportModelBuilder.CodeAnalysis.cs:55` |
| 8 | Replacement explanations invent dependencies | High | **VALID** | Yes (`.location` added to forced replacement) | `ReportModelBuilder.PlanContext.cs:227,301` |
| 9 | Bare SARIF filenames and globs fail | Medium | **VALID** | Yes (`scan.sarif` and `*.sarif` exit 1) | `WildcardExpander.cs:55,57` |
| 10 | SARIF rule defaults bypass failure threshold | High | **VALID** | Yes (exit 0 at `high` threshold) | `SarifRuleMetadata.cs:30`, `SarifResultReader.cs:35`, `SeverityMapper.cs:115` |
| 11 | Missing or invalid scan inputs pass gate | High | **VALID** | Yes (`./absent.sarif` and `{}` exit 0) | `CodeAnalysisLoader.cs:43`, `SarifDocumentReader.cs:22` |

---

## Problem Description

### 1. Nested lists expose sensitive values

- **Observed:** When a resource contains nested arrays such as `after.input = [["REVIEW_CANARY"], ["visible"]]` and `after_sensitive.input = [true, []]`, the default report prints `REVIEW_CANARY` in plain text (``| input[0]\[0] | `REVIEW_CANARY` |``) across all three render targets (`azuredevops`, `github`, `bitbucket`). The same leak occurs for nested object-wrapped arrays (`obj.input[0][0]` with `after_sensitive.obj.input = [true, []]`) and for dotted children inside nested arrays (`a[0][0].b` with `after_sensitive.a = true`).
- **Expected:** Every sensitive element or subtree under a marked ancestor at any depth is masked as `(sensitive)` across create, update, and delete actions, while unmasked siblings (`input[1][0]`) remain visible.

### 2. Literal map keys can overwrite another change or crash rendering

- **Observed:**
  - Combining nested objects with a dotted literal key (`{"a": {"b": "old"}, "a.b": "stable"}` -> `{"a": {"b": "new"}, "a.b": "stable"}`) causes `"a.b"` to overwrite `"a"` -> `"b"`, dropping the change completely and emitting a false Azure ID casing filter note.
  - Reversing JSON property order (`"a.b"` before `"a"`) flips which entry survives (`| a.b | old | new |`, dropping `"stable"`).
  - A map key ending in `]` with a child (`{"foo]": {"bar": "val"}}`) crashes with `ArgumentOutOfRangeException` (`exit 1`).
  - A computed map entry with a dotted key (`tags["kubernetes.io/app"]` set to `null` with `after_unknown.tags["kubernetes.io/app"] = true`) renders as removed (`| tags.kubernetes.io/app | v1 | - |`) or disappears when newly added, instead of showing `(known after apply)`.
- **Expected:** Nested properties, list indices, named-list keys, and literal map keys never collide or crash; property iteration order does not alter diff results; computed dotted map keys resolve `(known after apply)`.

### 3. A change of JSON type disappears

- **Observed:** Updating a scalar attribute from boolean to string (`true` -> `"true"`, `"false"` -> `false`) or number to string (`42` -> `"42"`, `"7"` -> `7`) omits those rows completely. When a type change is the resource's only change, the card vanishes with a false casing-filter note and `tfplan2md_haschanges=false`.
- **Expected:** A change in `JsonValueKind` (`string`, `number`, `true`/`false`, `null`) is detected as a real change, keeps the resource actionable, and visually disambiguates equal-looking values (e.g., `` `true` `` vs `` `"true"` ``, `` `42` `` vs `` `"42"` ``, `-` vs `` `"null"` ``).

### 4. Presentation controls the Azure DevOps change gate

- **Observed:**
  - Passing `--show-unchanged-values` on an Azure ID casing-only `update` that also has an unchanged attribute (e.g. `name`) keeps the unchanged row in `AttributeChanges`, prevents filtering, and flips `tfplan2md_haschanges` from `false` to `true`.
  - Attaching a SARIF finding to a casing-only `update` keeps the resource card visible and flips `tfplan2md_haschanges` to `true`.
  - Conversely, a generic `update` whose `before` and `after` have no attribute diffs (`AttributeChanges` empty, zero attributes suppressed by filters) is hidden under default options (`--ignore-azure-id-case-changes` on by default), emits `tfplan2md_haschanges=false`, and prints `1 resource with only filtered changes (e.g. Azure resource ID casing differences) is not shown`.
- **Expected:** Actionability (`tfplan2md_haschanges`) and suppression attribution (`FilteredResourceCount`) are determined from actual pre-grouping changes and filter suppressions, independent of `--show-unchanged-values`, card visibility, SARIF annotations, and parent-child merging; unfiltered updates with no attribute rows remain visible without false casing-filter notices.

### 5. Identity-based imports disappear

- **Observed:** A `no-op` resource with `change.importing.identity` (Terraform 1.12+/1.14+ identity-based import, without `importing.id`) disappears completely, producing `No changes` instead of 1 import, no `<summary>` `📥 Imported` annotation, and no Refactoring Summary table.
- **Expected:** Any valid `importing` block (`id`, `identity`, or `unknown`) is recognized as an import across filtering, summaries, `<summary>` annotations, prior-state notes, and the Refactoring Summary table, with identity values subject to sensitivity masking.

### 6. A pending address move appears complete

- **Observed:** A resource with `previous_address` and `actions: ["no-op"]` renders `(⚠️ *already moved*)` on the summary line and `⚠️ Already moved` in the Refactoring Summary table, and `docs/features/038-terraform-import-moved-blocks/specification.md:62` says the `moved` block can be removed.
- **Expected:** Terraform emits `previous_address` with `actions: ["no-op"]` for a **pending** address move without attribute changes (Terraform `plans.ResourceInstanceChangeSrc.NoOp()` counts `MovedFromAddress != nil` as a change). Pending moves should render neutrally (`✅ Ready` / `🔀 Moved from ...` without `⚠️ already moved`) unless explicit plan metadata proves completion, and spec guidance should be updated to match.

### 7. Current and deposed objects collide

- **Observed:** When a plan has both a live `no-op` resource and a deleted `deposed` predecessor at the same `address`:
  - With `--code-analysis-results`, the CLI crashes with `Unexpected error: Argument_AddingDuplicateWithKey, <address>` (`exit 1`) and outputs no report.
  - Without SARIF, the deleted deposed instance has no deposed label to distinguish it from destroying the live resource.
- **Expected:** Both current and deposed instances retain distinct identities (`Deposed` preserved), deposed instances are clearly labeled in summaries and headings, SARIF findings for an address associate with the current instance when present (or the deposed entry in a deposed-only case) without duplicate-key failures regardless of `resource_changes` ordering.

### 8. Replacement explanations invent dependencies

- **Observed:** On `relevant-attrs-forced-replacement-upstream-static-plan.json`, adding `{"resource": "example_resource.source", "attribute": ["location"]}` to `relevant_attributes` causes `example_resource.web` (`replace_paths: [["source_id"]]`, `source_id.references: ["example_resource.source.id"]`) to render two forced-replacement lines, falsely claiming `source_id` reads `example_resource.source.location` and removing `.location` from "Other plan inputs".
- **Expected:** Correlation matches the explicit attribute traversal (`example_resource.source.id`), prefers precise references over Terraform's companion whole-resource references (`example_resource.source`), and leaves unreferenced or ambiguous attributes in the fallback section.

### 9. Bare SARIF filenames and globs fail

- **Observed:** Running `--code-analysis-results scan.sarif` or `--code-analysis-results '*.sarif'` crashes with `Unexpected error: Argument_EmptyString Arg_ParamName_Name, path` (`exit 1`), whereas `--code-analysis-results ./scan.sarif` succeeds and enforces the gate (`exit 10`).
- **Expected:** Bare filenames and globs without a directory component resolve against the current working directory.

### 10. SARIF rule defaults can bypass the failure threshold

- **Observed:** A SARIF result with no local `level` referencing a rule whose `defaultConfiguration.level` is `"error"` is classified as `Informational` and exits `0` under `--fail-on-static-code-analysis-errors high`. Repeating `"level": "error"` on the result exits `10`.
- **Expected:** Rule `defaultConfiguration.level` is resolved by `ruleIndex` or `ruleId` (with explicit `result.level` overriding) before mapping severity for both display and gate enforcement.

### 11. Missing or structurally invalid scan inputs can pass the gate

- **Observed:** Under `--fail-on-static-code-analysis-errors high`, both a missing explicit file (`./absent.sarif`) and a structurally invalid JSON file (`{}`) return exit `0` with no warnings, while a glob under a missing directory (`./absent-dir/*.sarif`) throws an unhandled `DirectoryNotFoundException` (`exit 1`).
- **Expected:** Missing explicit files, invalid directory paths, and structurally invalid SARIF JSON documents (`{}`, missing/non-array `runs`, malformed run objects) emit warnings through `CodeAnalysisLoader` and fail the gate (`exit 10`) when `--fail-on-static-code-analysis-errors` is set, while valid empty scans (`runs: []` or empty `results: []`) and zero-match wildcards in existing directories succeed (`exit 0`).

---

## Steps to Reproduce

All CLI reproductions below use `DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md` (built from `3ced1afd`, v1.54.0).

### 1. Nested lists expose sensitive values

Input `.tmp/169/f1-nested-list.json` (`actions: ["create"]`, `after: {"input": [["REVIEW_CANARY"], ["visible"]]}`, `after_sensitive: {"input": [true, []]}`), plus `.tmp/169/f1-extra.json` (`obj.input[0][0]` and `a[0][0].b` with `after_sensitive.a = true`):

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f1-nested-list.json --render-target azuredevops | grep REVIEW_CANARY
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f1-nested-list.json --render-target github | grep REVIEW_CANARY
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f1-nested-list.json --render-target bitbucket | grep REVIEW_CANARY
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f1-extra.json | grep CANARY
```

Observed: all three render targets print ``| input[0]\[0] | `REVIEW_CANARY` |``; `f1-extra.json` prints ``| a[0]\[0].b | `CANARY_ROOT_OUTER_SENSITIVE` |`` and ``| obj.input[0]\[0] | `CANARY_OBJ_NESTED` |``.

### 2. Literal map keys

- Collision (`.tmp/169/f2-collision-1.json` with `before: {"a":{"b":"old"},"a.b":"stable"}`, `after: {"a":{"b":"new"},"a.b":"stable"}`) and reversed order (`.tmp/169/f2-collision-2.json`):
  - `f2-collision-1.json` hides the resource completely and emits `> ℹ️ 1 resource with only filtered changes...`.
  - `f2-collision-2.json` prints `| a.b | old | new |` and drops `"stable"`.
- Trailing-bracket key crash (`.tmp/169/f2-bracket-crash.json` with `after: {"foo]":{"bar":"val"}}`):
  - Exits `1`: `Unexpected error: ArgumentOutOfRange_Generic_MustBeNonNegative, length, -1`.
- Computed dotted tag (`.tmp/169/f2-computed-tag.json` with `before.tags["kubernetes.io/app"] = "v1"`, `after.tags["kubernetes.io/app"] = null`, `after_unknown.tags["kubernetes.io/app"] = true`):
  - Prints ``| tags.kubernetes.io/app | `v1` | - |`` instead of `(known after apply)`.

### 3. JSON type change

Input `.tmp/169/f3-type-change.json` (`bool_to_str: true -> "true"`, `str_to_bool: "false" -> false`, `num_to_str: 42 -> "42"`, `str_to_num: "7" -> 7`, `null_to_str: null -> "null"`) and `.tmp/169/f3-only-bool-to-str.json` (`flag: true -> "true"`):

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f3-type-change.json
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f3-only-bool-to-str.json --render-target azuredevops --output .tmp/169/f3-out.md
```

Observed: `f3-type-change.json` shows only `null_to_str` (`-` -> `` `null` ``); all four boolean/numeric <-> string changes vanish. `f3-only-bool-to-str.json` emits `##vso[task.setvariable variable=tfplan2md_haschanges]false` and the false casing-filter banner.

### 4. Presentation controls Azure DevOps change gate

Input `.tmp/169/f4-casing-with-name.json` (`azurerm_role_assignment`, `name` unchanged, `scope` casing-only diff), `.tmp/169/f4-sarif.sarif` (finding on `azurerm_role_assignment.casing_with_name`), and `.tmp/169/f4-empty-update.json` (`null_resource`, `actions: ["update"]`, `before == after`):

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f4-casing-with-name.json --output .tmp/169/f4-a.md
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f4-casing-with-name.json --show-unchanged-values --output .tmp/169/f4-b.md
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f4-casing-with-name.json --code-analysis-results .tmp/169/f4-sarif.sarif --output .tmp/169/f4-c.md
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f4-empty-update.json --output .tmp/169/f4-d.md
```

Observed: `f4-a.md` emits `tfplan2md_haschanges=false`; `f4-b.md` (`--show-unchanged-values`) emits `tfplan2md_haschanges=true` and renders the card; `f4-c.md` (with SARIF) emits `tfplan2md_haschanges=true`; `f4-d.md` (empty `null_resource` update with no filter running) emits `tfplan2md_haschanges=false` and prints the Azure ID casing-filter notice.

### 5. Identity-based imports disappear

Input `.tmp/169/f5-import-id.json` (`importing: {"id": "my-bucket"}`) vs `.tmp/169/f5-import-identity.json` (`importing: {"identity": {"bucket": "my-bucket", "account_id": "123456789012"}}`) on a `no-op` resource:

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f5-import-id.json
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f5-import-identity.json
```

Observed: `f5-import-id.json` shows `📥 Import: 1`, `<summary> ... 📥 *Imported*</summary>`, and `## Refactoring Summary`; `f5-import-identity.json` prints `## Summary` -> `No changes`.

### 6. Pending address move appears complete

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md examples/comprehensive-demo/plan.json | grep -E "migrated|Already moved|already moved"
```

Observed: `azurerm_virtual_network.migrated` (`previous_address: "module.legacy.azurerm_virtual_network.main"`, `actions: ["no-op"]`) renders `(⚠️ *already moved*)` in `<summary>` and `⚠️ Already moved` in `Refactoring Summary`.

### 7. Current and deposed objects collide

Input `.tmp/169/f7-deposed.json` (one `no-op` live entry and one `delete` entry with `"deposed": "1a2b3c4d"`, both `"address": "aws_instance.web"`):

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f7-deposed.json
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f7-deposed.json --code-analysis-results src/tests/Oocx.TfPlan2Md.TUnit/TestData/valid-sarif.sarif
```

Observed: without SARIF, renders `<summary>❌ aws_instance <b><code>web</code></b></summary>` with no deposed label; with SARIF, exits `1` with `Unexpected error: Argument_AddingDuplicateWithKey, aws_instance.web`.

### 8. Replacement explanations invent dependencies

Clone `src/tests/Oocx.TfPlan2Md.TUnit/TestData/tf114/relevant-attrs-forced-replacement-upstream-static-plan.json` into `.tmp/169/f8-invented-dep.json` and append `{"resource": "example_resource.source", "attribute": ["location"]}` to `relevant_attributes`:

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md .tmp/169/f8-invented-dep.json | grep -A 5 "Forced replacement"
```

Observed: outputs both `> ⚠️ Forced replacement — source_id reads example_resource.source.id.` and `> ⚠️ Forced replacement — source_id reads example_resource.source.location.`.

### 9. Bare SARIF filenames and globs fail

From `.tmp/169/` containing `scan.sarif` (copy of `TestData/valid-sarif.sarif`):

```bash
(cd .tmp/169 && DOTNET_ROOT="$HOME/.dotnet" ../../src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md ../../src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results ./scan.sarif --fail-on-static-code-analysis-errors high)
(cd .tmp/169 && DOTNET_ROOT="$HOME/.dotnet" ../../src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md ../../src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results scan.sarif --fail-on-static-code-analysis-errors high)
(cd .tmp/169 && DOTNET_ROOT="$HOME/.dotnet" ../../src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md ../../src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results '*.sarif' --fail-on-static-code-analysis-errors high)
```

Observed: `./scan.sarif` exits `10`; `scan.sarif` and `'*.sarif'` both print `Unexpected error: Argument_EmptyString Arg_ParamName_Name, path` and exit `1`.

### 10. SARIF rule defaults bypass failure threshold

Input `.tmp/169/f10-rule-default.sarif` (`rules[0].defaultConfiguration.level = "error"`, `results[0]` omits `level`) vs `.tmp/169/f10-explicit-level.sarif` (`results[0].level = "error"`):

```bash
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results .tmp/169/f10-rule-default.sarif --fail-on-static-code-analysis-errors high
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results .tmp/169/f10-explicit-level.sarif --fail-on-static-code-analysis-errors high
```

Observed: `f10-rule-default.sarif` exits `0` (report omits the finding under `high` gate because severity evaluated to `Informational`); `f10-explicit-level.sarif` exits `10`.

### 11. Missing or structurally invalid scan inputs pass the gate

```bash
(cd .tmp/169 && DOTNET_ROOT="$HOME/.dotnet" ../../src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md ../../src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results ./absent.sarif --fail-on-static-code-analysis-errors high)
DOTNET_ROOT="$HOME/.dotnet" src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results .tmp/169/f11-empty-obj.sarif --fail-on-static-code-analysis-errors high
(cd .tmp/169 && DOTNET_ROOT="$HOME/.dotnet" ../../src/Oocx.TfPlan2Md/bin/Release/net11.0/tfplan2md ../../src/tests/Oocx.TfPlan2Md.TUnit/TestData/minimal-plan.json --code-analysis-results './absent-dir/*.sarif' --fail-on-static-code-analysis-errors high)
```

Observed: `./absent.sarif` exits `0` with no warnings; `f11-empty-obj.sarif` (`{}`) exits `0` with no warnings; `./absent-dir/*.sarif` exits `1` (`IO_PathNotFound_Path`); `f11-malformed.sarif` (`not-json`) exits `10` with warning output.

---

## Root Cause

All production paths below are under `src/Oocx.TfPlan2Md/` unless noted otherwise.

### 1. Incomplete ancestor enumeration in `SensitivityHelper.GetHierarchicalPaths` (verified)

- `MarkdownGeneration/Stages/ResourceChangeStage.cs:376` checks scalar attribute sensitivity per side via `SensitivityHelper.IsSensitiveAttribute(beforePath, afterPath, beforeSensitiveDict, afterSensitiveDict)`, which calls `IsMarked` (`MarkdownGeneration/Helpers/SensitivityHelper.cs:91-92`) -> `GetHierarchicalPaths(key)` (`SensitivityHelper.cs:138-198`).
- `GetHierarchicalPaths` splits on `'.'` (`:147`) and assumes at most one `[index]` at the end of a segment:
  - At `:190-196` (`parts.Length == 1 && key.Contains('[')`), `:192` slices `key[..key.IndexOf('[')]`, jumping directly from `"input[0][0]"` to `"input"` and skipping `"input[0]"`.
  - At `:159-167`, for `"obj.input[0][0]"`, `:161` slices `removedSegment[..removedSegment.IndexOf('[')]`, yielding `"obj.input"` and skipping `"obj.input[0]"`.
  - At `:172-179`, for `"a[0][0].b"`, `:174` slices `parentPath[..parentPath.LastIndexOf('[')]` (`"a[0]"`), then yields `parentPath` (`"a[0][0]"`), and the loop exits at `i = 0`, skipping `"a"`.
- Other callers of `SensitivityHelper.GetHierarchicalPaths` (`Providers/AzApi/Helpers/AzApiSensitivityHelper.cs:42`, `ResourceChangeStage.CollectionSensitivity.cs:46`, `NamedListQualifier.cs:107,116`) share the same gap. (`SensitiveStateMaskWriter.cs:43-54` already masks nested arrays recursively, which is why summary/tag helpers did not leak.)

### 2. Flat string-concatenated paths conflate structural segments with literal map keys (verified)

- `MarkdownGeneration/Helpers/NamedListFlattener.cs:47,64,85` (as well as `JsonFlattener.cs:43`, `NamedListAlignment.Walk.cs:55,225`, and `PrimitiveCollectionDiffer.cs:82,128`) joins object property names with `'.'` (`$"{prefix}.{name}"`). Nested property `a -> b` and literal key `"a.b"` share key `"a.b"`, so whichever appears later overwrites `result[keyed]` (`NamedListFlattener.cs:64`).
- `SensitivityHelper.cs:147,161,174,192` splits strings on `'.'` and assumes any segment ending in `']'` contains `'['`: for `"foo].bar"`, `parentPath` is `"foo]"`, `parentPath.LastIndexOf('[')` is `-1`, and `parentPath[..-1]` (`:174`) throws `ArgumentOutOfRangeException`.
- `MarkdownGeneration/Helpers/AfterUnknownHelper.cs:142` (`TryParseFlattenedKey`) splits `flattenedKey` on `'.'` and parses `[n]` tokens (`:172-276`), turning `"tags.kubernetes.io/app"` into `["tags", "kubernetes", "io/app"]` instead of `["tags", "kubernetes.io/app"]`, so `IsAttributeUnknownAfterApply` returns `false` and `ApplyComputedKnownAfterApplyOverride` (`ResourceChangeStage.cs:383`) leaves `afterDisplay` as `null` (`-`).
- `NamedListAlignment.cs:150` (`ElementOf`), `ResourceChangeStage.Helpers.cs:60-79` (`GetTopLevelAttributeName`), `:109-133` (`IsUnderCollection`), `ResourceChangeStage.CollectionSensitivity.cs:62` (`ReadEntryMarks`), and `AttributePathComparer.cs:40` also inspect flattened strings using raw `.`, `[`, `]`, and `"]` delimiters.

### 3. `NamedFlatEntry` discards `JsonValueKind` (verified)

- `MarkdownGeneration/Helpers/NamedListFlattener.cs:63-75` converts strings, numbers, and booleans into `string?` inside `NamedFlatEntry(string SourcePath, string? Value)` (`NamedListAlignment.cs:12`). String `"true"` and boolean `true` both become `"true"`; `"42"` and `42` both become `"42"`.
- `MarkdownGeneration/Stages/ResourceChangeStage.cs:379` sets `valuesEqual = string.Equals(beforeValue, afterValue, StringComparison.Ordinal)`, so `BuildScalarAttribute` returns `null` at `:393-396`, dropping the change. (By contrast, primitive collections already retain `JsonValueKind` in `CollectionElementKey` and disambiguate mixed kinds via `CollectionValues.ElementDisplayText(..., quoteAmbiguous: true)`.)

### 4. `DisplayFilteringStage` and `ProgramEntry` infer filter state from presentation `AttributeChanges` (verified)

- `MarkdownGeneration/Stages/AttributeFilteringStage.cs:86-92` removes suppressed rows from `resourceChange.AttributeChanges` without recording whether any rows were suppressed or whether any genuine changed rows remained.
- `MarkdownGeneration/Stages/DisplayFilteringStage.cs:43-54` treats any `update`/`unknown` resource with `c.AttributeChanges.Count == 0` (when `_ignoreAzureIdCaseChanges` is true and no SARIF/import/move/child override applies) as suppressed by Azure ID case filtering:
  - `--show-unchanged-values` leaves `IsUnchanged` rows in `c.AttributeChanges`, making `c.AttributeChanges.Count > 0` even when all changes were casing-only (violating `docs/features/107-azure-id-case-insensitive-filter/specification.md:89` and `ReportModelBuilderIgnoreCaseChangesTests` TC-07 whenever a resource also has an unchanged attribute).
  - SARIF findings keep the card in `DisplayChanges` (`c.CodeAnalysisFindings.Count > 0`), leaving `FilteredResourceCount` at `0`.
  - Unfiltered `update` resources with zero attribute changes (`before == after`) are falsely hidden and counted in `FilteredResourceCount`, triggering the Azure ID casing note in `ReportRenderer.cs:549-558`.
  - Additionally, `MergeParentChildRelationships` (`ReportModelBuilder.ParentChildMerging.cs:81,465`) and `MsGraphResourceViewModelFactory.cs:83-88` mutate `AttributeChanges` / `allChanges` before `DisplayFilteringStage` runs.
- `ProgramEntry.cs:218` derives `tfplan2md_haschanges` from `model.Summary.Total - model.FilteredResourceCount > 0`, making CI pipeline gating depend on display card filtering, unchanged rows, and SARIF attachment.

### 5. `Importing` model and downstream consumers only check `importing.id` (verified)

- `Parsing/TerraformPlan.cs:163-171` defines `Importing` with only `[JsonPropertyName("id")] string? Id`, ignoring Terraform's `identity` (`JsonElement?`) and `unknown` (`bool?`) fields (`internal/command/jsonplan/plan.go#L528-L548`).
- `MarkdownGeneration/Stages/ResourceChangeStage.cs:199,237-239` derives `ImportId` solely from `Importing?.Id` and gates `IsImportedWithEmptyPriorState` on `importId is not null`.
- All downstream consumers check `ImportId is not null` instead of a dedicated import-presence flag: `SummaryEnrichmentStage.cs:61`, `DisplayFilteringStage.cs:36,48`, `ReportAssemblyStage.cs:168-179`, `ResourceSummaryHtmlBuilder.cs:201,208`, `MsGraphResourceViewModelFactory.cs:44`, and `ReportRenderer.cs:524-525` (`ID: ...`).

### 6. `ResourceChangeStage` equates `no-op` + `previous_address` with "Already moved" (verified)

- `MarkdownGeneration/Stages/ResourceChangeStage.cs:208` sets `isMoveAlreadyApplied = action == NoOpAction && movedFromAddress is not null;` directly beneath line `:207`, where `isImportAlreadyApplied` was already fixed to `false` (issue 123).
- In Terraform (`internal/plans/changes_src.go#L49-L54`), `actions: ["no-op"]` paired with `previous_address` represents a **pending** address move with no attribute diff; Terraform stops emitting `previous_address` once the move is recorded in state.
- `docs/features/038-terraform-import-moved-blocks/specification.md:62` and `architecture.md:111` still document the incorrect `no-op` -> `Already moved` rule.

### 7. `ResourceChange` drops `deposed` and `CodeAnalysis` keys strictly by `Address` (verified)

- `Parsing/TerraformPlan.cs:30-40` omits `[property: JsonPropertyName("deposed")] string? Deposed = null` from `ResourceChange`, and `ResourceChangeModel` has no deposed identifier.
- `MarkdownGeneration/ReportModelBuilder.CodeAnalysis.cs:55` executes `allChanges.ToDictionary(c => c.Address, StringComparer.Ordinal)`, which throws `ArgumentException` when a live resource and one or more deposed predecessors share `Address`.
- Secondary address-keyed site: `ReportModelBuilder.Actions.cs:36-43` uses `byAddress[change.Address] = change` (last-write-wins, which can attach lifecycle actions to a deposed entry if it follows the current one), and `MarkdownWriter.BeginResource(change.ModuleRelativeAddress)` (`ReportRenderer.cs:222`) scopes headings using only `ModuleRelativeAddress`.

### 8. `PlanContext` upstream lookup discards `AttributePath` (verified)

- `MarkdownGeneration/ReportModelBuilder.PlanContext.cs:137-153` (`BuildUpstreamLookup`) indexes `relevant_attributes` exclusively by `ra.Resource`.
- `TryResolveRelevantAttributesForReference` (`PlanContext.cs:286-317`, specifically `:301`) strips dot segments from `reference` (`"example_resource.source.id"` -> `"example_resource.source"`) until `byUpstream.TryGetValue` succeeds, returning **all** `RelevantAttributeModel`s at that address.
- `BuildCorrelatedSet` (`:162-182`) and `BuildForcedAnnotations` (`:227-243`) consume every entry in that list, inventing `Forced replacement` / `Depends on` links for unreferenced attributes on the same upstream resource.

### 9. `WildcardExpander` checks only for `null` directory (verified)

- `CodeAnalysis/WildcardExpander.cs:55-58` calls `Path.GetDirectoryName(pattern)` and `var root = directory ?? Directory.GetCurrentDirectory();`. For bare filenames (`scan.sarif`) and globs (`*.sarif`), `Path.GetDirectoryName` returns `""` (not `null`), so `Directory.EnumerateFiles("", ...)` throws `ArgumentException`.

### 10. SARIF reader ignores `rule.defaultConfiguration.level` (verified)

- `CodeAnalysis/SarifRuleMetadata.cs:13,20-34` (`:30`) extracts only `id` and `helpUri` from `driver.rules[]`, ignoring `defaultConfiguration.level`.
- `CodeAnalysis/SarifResultReader.cs:20-41` (`:35`) reads only `result.level`, never resolving rule defaults by `ruleIndex` or `ruleId`.
- `CodeAnalysis/SeverityMapper.cs:113-118` (`:115`) maps `null`/whitespace `Level` to `Informational` when `security-severity` and `rank` are absent, allowing `error`-level rules without a repeated `result.level` to bypass `--fail-on-static-code-analysis-errors`.

### 11. `CodeAnalysisLoader` and `SarifDocumentReader` swallow missing/invalid inputs (verified)

- `CodeAnalysis/CodeAnalysisLoader.cs:43` passes all patterns (explicit file paths and globs) through `WildcardExpander.Expand(patterns)` outside the `try/catch` block. An explicit missing file (`./absent.sarif`) returns `[]` with zero warnings (gate passes with exit `0`); a glob under a missing directory (`./absent-dir/*.sarif`) throws `DirectoryNotFoundException` (`exit 1`).
- `CodeAnalysis/SarifDocumentReader.cs:22-25` returns an empty `CodeAnalysisModel` without throwing when `runs` is missing or non-array (so `{}` or `[]` returns `0` warnings and exit `0`). `SarifRunReader.cs:20-23` likewise silently ignores runs lacking `tool.driver`.

---

## Suggested Fix Approach

Respect layer boundaries verified by `ArchitectureBoundaryTests`: `Parsing` must not depend on `MarkdownGeneration`; `MarkdownGeneration` may depend on `Parsing` and must not depend on `Providers`; `CodeAnalysis` must not depend on `MarkdownGeneration`.

1. **Structured attribute paths & hierarchical sensitivity (Findings 1 & 2):**
   - Introduce an immutable structured path representation (distinguishing **property** `Name`, **list index** `Index`, and **named element** `Name` segments — e.g. in `Parsing/` alongside `TerraformKeyPath` so both `Parsing` and `MarkdownGeneration` can share it) rather than parsing concatenated strings with `.` / `[` / `]`.
   - Use the structured path as the dictionary key in `NamedListFlattener`, `NamedListAlignment`, `PrimitiveCollectionDiffer`, and sensitivity flattening (`JsonFlattener` or structured sensitivity walk) so nested objects (`a -> b`) and literal keys (`a.b`, `foo]`, `["x"]`) never collide or fail regardless of JSON property order.
   - Update `SensitivityHelper` to walk every ancestor prefix segment-by-segment (fixing multi-dimensional arrays `input[0][0]`, `obj.input[0][0]`, `a[0][0].b` for Finding 1 and avoiding `LastIndexOf('[')` crashes on `foo]` for Finding 2). Keep string-based `GetHierarchicalPaths(string)` / `IsSensitiveAttribute(string, ...)` accurate for nested arrays (`a[0][1]` -> `a[0]`, `a`) and guarded against unmatched `]` for callers/unit tests.
   - Update `AfterUnknownHelper` to navigate `JsonElement` directly from structured segments without `Split('.')` so computed keys like `tags.kubernetes.io/app` resolve `(known after apply)`. Keep the string-key overload for flat/constant paths (`MsGraphResourceViewModelFactory`).
   - Render literal property names containing `.`, `[`, `]`, quotes, or whitespace/control characters as quoted key segments (`TerraformKeyPath.FormatKey`) **only on display**, leaving plain keys like `tags.env` unchanged.
2. **Preserve `JsonValueKind` in scalar diffing (Finding 3):**
   - Add `JsonValueKind Kind` to `NamedFlatEntry` in `NamedListFlattener` / `NamedListAlignment`.
   - In `ResourceChangeStage.BuildScalarAttribute`, treat attributes as equal only when values match AND kinds match (preserving existing absent-vs-null equivalence when both `Value`s are `null` and neither is a `"null"` string, so unset optional null fields on `create` stay suppressed).
   - When `before` and `after` differ in `JsonValueKind` and would look identical (e.g., `true` vs `"true"`, `false` vs `"false"`, `42` vs `"42"`, `null` vs `"null"`), quote the string value on display (matching `CollectionValues.ElementDisplayText(..., quoteAmbiguous: true)`).
3. **Decouple actionability & suppression tracking from presentation (Finding 4):**
   - In `ResourceChangeStage`, record pre-grouping actual changed attribute paths/count (excluding `IsUnchanged` rows).
   - In `AttributeFilteringStage`, explicitly track on `ResourceChangeModel` which/how many changed rows were suppressed by attribute filters (and whether all genuine changed rows were suppressed).
   - In `DisplayFilteringStage`, suppress an `update`/`unknown` card as casing-filtered **only** when `AllChangesSuppressedByFilter` is true (never when an unfiltered `update` simply had zero changed attributes — keep generic empty updates visible without incrementing `FilteredResourceCount` or showing the casing-filter note). Keep casing-only resources hidden even under `--show-unchanged-values` when no SARIF/import/move/child changes keep them visible.
   - Compute `HasActionableChanges` (or `ActionableResourceCount`) on `ReportModel` from pre-grouping change and filter-suppression state — independent of `DisplayChanges` card visibility, `--show-unchanged-values`, `MergeParentChildRelationships`, and SARIF findings — and consume it in `ProgramEntry.cs:218` for `tfplan2md_haschanges`.
4. **Support `importing.identity` and `importing.unknown` with masking (Finding 5):**
   - Extend `Importing` (`Parsing/TerraformPlan.cs:163`) with `[JsonPropertyName("identity")] JsonElement? Identity` and `[JsonPropertyName("unknown")] bool? Unknown` (source-generated via `TfPlanJsonContext`).
   - Add `IsImported` (and optional `ImportIdentity` / `IsImportUnknown`) on `ResourceChangeModel` and `RefactoringOperationModel`; update `ResourceChangeStage`, `SummaryEnrichmentStage`, `DisplayFilteringStage`, `ReportAssemblyStage`, `ResourceSummaryHtmlBuilder`, `MsGraphResourceViewModelFactory`, and `ReportRenderer.RenderRefactoring` to use `IsImported` and render `Identity: ...` / `(known after apply)` when `ImportId` is null.
   - Mask identity data to `(sensitive)` when `!_showSensitive` and whole-resource sensitivity or matching `before_sensitive`/`after_sensitive` marks apply.
5. **Treat `no-op` + `previous_address` as a neutral planned move (Finding 6):**
   - Set `isMoveAlreadyApplied = false` in `ResourceChangeStage.cs:208` (unless explicit plan evidence proves completion), matching `isImportAlreadyApplied = false` on `:207`.
   - Update `docs/features/038-terraform-import-moved-blocks/specification.md:62` (and `architecture.md:111`), update affected unit expectations, and regenerate snapshots with `SNAPSHOT_UPDATE_OK`.
6. **Preserve and label deposed objects without address collisions (Finding 7):**
   - Add `[property: JsonPropertyName("deposed")] string? Deposed = null` to `ResourceChange` (`Parsing/TerraformPlan.cs:30`) and `ResourceChangeModel`.
   - Label deposed instances in `ResourceSummaryHtmlBuilder`, `ResourceSummaryBuilder`, and resource heading scopes (`ModuleRelativeAddress` or deposed suffix) so live vs deposed instances are distinguishable.
   - In `ReportModelBuilder.CodeAnalysis.cs:55` (and `ReportModelBuilder.Actions.cs:36-43`), build collision-safe address lookups that prefer the current object (`Deposed is null`) when present and fall back to a deposed object only when no current object exists (handling both orderings, multiple deposed objects, and deposed-only groups).
7. **Precision matching for `relevant_attributes` (Finding 8):**
   - Parse each `configuration` reference into `(UpstreamResource, AttributeTraversal)` using longest/known resource key match in `byUpstream`.
   - Within a reference list, suppress/ignore whole-resource references (`example_resource.source`) when a more specific attribute reference for the same resource (`example_resource.source.id`) is present.
   - Match explicit attribute traversals only against compatible `AttributePath` entries (exact match, ancestor/descendant along the traversal, or whole-object `""`), never unrelated sibling attributes (`.location`). For standalone whole-resource references with multiple candidate `relevant_attributes`, keep ambiguous entries in the fallback section (while retaining unambiguous single-attribute / whole-object matches).
8. **Current-directory fallback in `WildcardExpander` (Finding 9):**
   - Change `WildcardExpander.cs:57` to `var root = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : directory;`.
9. **Resolve SARIF rule `defaultConfiguration.level` (Finding 10):**
   - Parse `defaultConfiguration.level` into `SarifRuleMetadata` (`SarifRuleMetadata.cs:13,30`), resolve `ruleIndex` or `ruleId` in `SarifResultReader.ParseFinding` (`SarifResultReader.cs:35`) while honoring explicit `result.level` overrides, and feed the effective level into `SeverityMapper.DeriveSeverity`.
10. **Validate SARIF documents and missing explicit inputs (Finding 11):**
    - In `CodeAnalysisLoader.Load`, handle pattern expansion inside a `try/catch` and distinguish explicit file patterns (no `*`, `?`, `**`) from wildcard patterns: missing explicit files and invalid base directories emit `CodeAnalysisWarning`s (which `ProgramEntry.HandleCodeAnalysisFailure` turns into exit `10` under `--fail-on-static-code-analysis-errors`), while valid wildcard globs matching zero files in an existing directory remain non-fatal.
    - In `SarifDocumentReader.Parse` (`SarifDocumentReader.cs:22`) and `SarifRunReader.ParseRun` (`SarifRunReader.cs:20,36`), require a JSON object with a `runs` array and valid `tool.driver` / `results` structure (throwing `JsonException` on structurally invalid documents such as `{}` while still accepting valid empty scans like `{"version":"2.1.0","runs":[]}`).

### UAT

Findings 1–8 modify `MarkdownGeneration/` and markdown snapshots (`uat_trigger_paths` in `.agents/workflow.json`), so UAT on GitHub and Azure DevOps applies.

---

## Related Tests

Per `AGENTS.md`, each fix must start with a failing test before implementation.

1. **Nested list sensitivity (Finding 1):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/SensitivityHierarchyTests.cs` (only tests single-level `secrets[0]` and `a[0].b[1]` — add `input[0][0]`, `obj.input[0][0]`, `a[0][0].b`, 3D arrays).
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Stages/ResourceChangeStageTests.cs` & `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Sensitivity/SensitiveValueInvariantTests.cs` (add end-to-end create/update/delete tests with adjacent indices, marked inner list, marked outer list, visible sibling, asserting against the entire rendered report across targets including summaries).
2. **Literal map keys (Finding 2):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/NamedLists/NamedListModelTests.cs` / `NamedListAlignmentTests.cs` / `NamedListRenderingTests.cs` (add tests for `{"a":{"b":"old"},"a.b":"stable"}` in both property orders, `foo]` with child, computed `tags["kubernetes.io/app"]`, literal keys containing `[` / `"`).
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/AfterUnknownHelperTests.cs` & `SensitivityHierarchyTests.cs` (dotted and bracketed property segment lookup/escaping).
3. **JSON type changes (Finding 3):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Stages/ResourceChangeStageTests.cs` & `NamedListModelTests.cs` (add `true` <-> `"true"`, `false` <-> `"false"`, `42` <-> `"42"`, `null` <-> `"null"` in both directions and disambiguated display).
   - `src/tests/Oocx.TfPlan2Md.TUnit/CLI/ProgramMainTests.cs` (assert `tfplan2md_haschanges=true` when the sole change is a JSON type change).
4. **Actionability vs presentation (Finding 4):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Stages/AttributeFilteringStageTests.cs`, `DisplayFilteringStageTests.cs`, `ReportModelBuilderIgnoreCaseChangesTests.cs`, and `CLI/ProgramMainTests.cs`: existing `TC-07` (`Build_IgnoreAzureIdCaseChangesTrue_AndShowUnchangedValues_CasingRowsStillSuppressed`) missed this because its fixture had no unchanged attributes; `DisplayFilteringStageTests` TC-02/TC-03 checked `attributeChanges: []` directly. Add tests for: casing-only update + stable attribute + `--show-unchanged-values` (`tfplan2md_haschanges=false` and card hidden), casing-only update + SARIF finding (card shown, `tfplan2md_haschanges=false`), and unfiltered empty `update` (card kept visible, no casing-filter note, `tfplan2md_haschanges=true`).
5. **Identity-based imports (Finding 5):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/Parsing/TerraformPlanParserTests.cs` (parse `importing.identity` and `importing.unknown`).
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ReportModelBuilderRefactoringOperationTests.cs`, `ResourceSummaryHtmlBuilderRefactoringTests.cs`, `Stages/SummaryEnrichmentStageTests.cs`, `Stages/DisplayFilteringStageTests.cs`, `Sensitivity/SensitiveValueInvariantTests.cs` (cover `no-op` with `importing.identity`, summary/filtering/refactoring table, and sensitivity masking of identity data).
6. **Pending moved blocks (Finding 6):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ReportModelBuilderRefactoringOperationTests.cs` (update `:100` `Move:AlreadyApplied` expectation to `Move:Ready`, add rendering assertion for neutral planned-move status) and regenerate affected snapshots under `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/` (`comprehensive-demo*.md`, `summary-template.md`).
7. **Deposed objects (Finding 7):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/Parsing/TerraformPlanParserTests.cs` (parse `deposed` field).
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ReportModelBuilderCodeAnalysisTests.cs` & `ResourceInstanceSuffixTests.cs` (or `ReportModelBuilderTests.cs`): test `[current, deposed]`, `[deposed, current]`, multiple deposed objects, and deposed-only with and without SARIF, verifying deposed labeling and current-object SARIF association.
8. **Relevant attributes precision (Finding 8):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ReportModelBuilderInlineRelevantAttributeTests.cs`: add case with `source_id` referencing `["example_resource.source.id", "example_resource.source"]` plus unrelated `relevant_attributes` (`.location`), verifying `.location` stays in fallback `Model.RelevantAttributes` and is not invented as a forced replacement; also cover ambiguous whole-resource reference staying in fallback.
9. **Bare SARIF paths (Finding 9):**
   - `src/tests/Oocx.TfPlan2Md.TUnit/CodeAnalysis/WildcardExpanderTests.cs` (existing tests only used `Path.Combine(testDir, ...)` — add `"scan.sarif"`, `"*.sarif"`, `"./scan.sarif"` with relative CWD) and `CLI/ProgramMainTests.cs`.
10. **SARIF rule defaults (Finding 10):**
    - `src/tests/Oocx.TfPlan2Md.TUnit/CodeAnalysis/SarifRuleMetadataTests.cs`, `SarifResultReaderTests.cs`, `SeverityMapperTests.cs`, and `CLI/ProgramMainTests.cs` (rule `defaultConfiguration.level` resolved via `ruleIndex` and via `ruleId`, explicit `result.level` override, and `--fail-on-static-code-analysis-errors high` exiting `10`).
11. **Missing/invalid SARIF inputs (Finding 11):**
    - `src/tests/Oocx.TfPlan2Md.TUnit/CodeAnalysis/CodeAnalysisLoaderTests.cs`, `SarifDocumentReaderTests.cs` (revise `Parse_NoRuns_ReturnsEmptyModel` at `:19`), `SarifRunReaderTests.cs` (revise `ParseRun_MissingDriver_IgnoresRun` at `:19`), and `CLI/ProgramMainTests.cs` (missing explicit file -> exit 10, `{}` -> exit 10, valid empty scan `runs: []` -> exit 0, empty existing wildcard -> exit 0, mixed valid + invalid files -> exit 10 with warnings).

---

## Open Questions

Recorded in `state.json` via `scripts/wp-append.sh` with the assumptions the Developer should proceed on:

1. **(visible)** Literal map-key display (Finding 2): quote literal property segments on display using `TerraformKeyPath.FormatKey` only when the key contains `.`, `[`, `]`, `"`, `\`, or whitespace/control characters (e.g. `tags["kubernetes.io/app"]`, `["a.b"]`), leaving plain keys like `tags.env` unquoted so existing snapshots stay unchanged.
2. **(visible)** JSON type-change disambiguation (Finding 3): quote string values on display when `before` and `after` have different `JsonValueKind`s and equal-looking text (`"true"` vs `true`, `"42"` vs `42`, `"null"` vs `null`), matching `CollectionValues.ElementDisplayText(..., quoteAmbiguous: true)`.
3. **(visible)** Identity-based import display & masking (Finding 5): show `Identity: ...` in the Refactoring Summary `Details` cell when `importing.identity` is present (and `(known after apply)` when `importing.unknown` is true without `id`/`identity`), masking identity values as `(sensitive)` when `!ShowSensitive` and sensitivity marks apply.
4. **(visible)** Pending move actionability (Finding 6): keep `Summary.Total` and `tfplan2md_haschanges` scoped to CRUD infrastructure actions (`Add + Change + Destroy + Replace + Forget`), while changing `no-op` + `previous_address` status from `Already moved` to neutral `Ready`.
5. **(visible)** Deposed predecessor label (Finding 7): label deposed instances with their deposed key (e.g. `(deposed <code>{key}</code>)` in `<summary>` and `(deposed {key})` in heading scope) to distinguish them from live instances and avoid duplicate headings.
6. Unspecified SARIF result level (Finding 10): when neither `result.level` nor `rule.defaultConfiguration.level` (nor `security-severity` / `rank`) is present, preserve existing `Informational` fallback (`docs/features/037-static-analysis-integration/architecture.md:115`).
7. Nonexistent glob directory (Finding 11): treat a wildcard pattern under a nonexistent directory (`absent-dir/*.sarif`) as a `CodeAnalysisWarning` (failing the error gate with exit `10`) while keeping zero-match globs in existing directories valid (`exit 0`).
