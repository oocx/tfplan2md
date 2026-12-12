# Release Notes: 1.54.0 Runtime and SARIF Review Fixes

This release fixes 11 runtime, rendering, and SARIF static-analysis defects identified in the `1.54.0` review. It closes a sensitive-value leak in nested arrays, prevents literal map keys and deposed objects from colliding or crashing, surfaces JSON type-only and identity-import changes accurately, decouples change detection from display options, and tightens SARIF path, rule-level, and validation handling.

## 🔒 Security

- **Nested arrays mask sensitive elements at any depth:** `SensitivityHelper` now enumerates every nested array ancestor (such as `input[0][0]`, `obj.input[0][0]`, and `a[0][0].b`) using structured path parsing, masking marked entries as `(sensitive)` across create, update, and delete actions while keeping unmasked sibling elements visible.

## 🐛 Fixes

- **Literal map keys no longer collide, crash, or lose `(known after apply)`:** Flattening, sensitivity lookup, and `after_unknown` resolution now use structured `AttributePath` segments instead of raw dot-split strings. Literal keys containing `.`, `[`, `]`, or slashes (such as `tags["kubernetes.io/app"]` or `["foo]"].bar`) no longer overwrite nested properties, depend on JSON property order, crash with `ArgumentOutOfRangeException`, or drop computed `(known after apply)` overrides.
- **JSON value-kind scalar changes are preserved and disambiguated:** Scalar diffs that change JSON type without changing text (such as `true` ↔ `"true"`, `42` ↔ `"42"`, or `null` → `"null"`) are now detected as real changes, keep `tfplan2md_haschanges=true`, and disambiguate the string side with quotes.
- **Change-gate and filtering attribution are independent of display options:** `tfplan2md_haschanges` and `FilteredResourceCount` now reflect pre-grouping attribute diffs and actual filter suppressions rather than rendered row counts. `--show-unchanged-values` and SARIF findings no longer flip casing-only updates to actionable, and unfiltered empty `update` resources stay visible without a false casing-filter banner.
- **Identity-based and unknown imports render in summaries and Refactoring Summary:** Terraform `importing.identity` and `importing.unknown` blocks are recognized alongside `importing.id` in action summaries, `<summary>` `📥 Imported` annotations, prior-state notices, and the `Refactoring Summary` table, with sensitive identity values masked as `(sensitive)`.
- **Pending `moved` blocks render neutrally:** A `no-op` resource with `previous_address` now renders neutrally (`🔀 Moved from ...` and `✅ Ready` in `Refactoring Summary`) instead of flagging `⚠️ Already moved`.
- **Current and deposed resource instances no longer collide:** `ResourceChange` preserves `deposed` keys, labels deposed entries distinctly (`(deposed <key>)`) in summaries and per-resource headings, and associates SARIF findings with the live instance first (or the deposed entry when only deposed instances exist) without duplicate-key crashes.
- **Forced-replacement explanations match exact attribute traversals:** `relevant_attributes` correlation now prefers explicit attribute paths (e.g., `source.id`) over companion whole-resource references, preventing unrelated sibling attributes such as `.location` from being cited in `Forced replacement` callouts.
- **Bare SARIF filenames and globs work from the working directory:** `--code-analysis-results scan.sarif` and `--code-analysis-results '*.sarif'` resolve against the current working directory instead of failing with an empty-path error.
- **SARIF `rule.defaultConfiguration.level` is honoured for failure thresholds:** When a SARIF result omits `level` and has an omitted or `fail` `kind`, severity resolves from the rule's `defaultConfiguration.level` (via `ruleIndex` or `ruleId`) before applying `--fail-on-static-code-analysis-errors`. Non-`fail` kinds without an explicit `level` remain `Informational`.
- **Missing or malformed SARIF inputs fail the error gate:** Missing explicit files, nonexistent glob directories, and structurally invalid SARIF JSON documents (`{}`, missing/non-array `runs`, malformed runs) record warnings through `CodeAnalysisLoader` and fail `--fail-on-static-code-analysis-errors` (exit `10`), while valid empty scans and zero-match globs in existing directories still succeed.

## 📚 Docs

- Updated `docs/features.md`, `docs/architecture.md`, and `docs/report-style-guide.md`.

## ▶️ Getting started

No new flags or configuration are required:

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 📸 Screenshots

Literal map keys containing dots, slashes, or trailing brackets render cleanly and preserve `(known after apply)`:

<!-- release-screenshot: target-resource-id="module.f2_literal_map_keys.example_resource.literal_special_keys"; focus="Shows literal map keys with dots, trailing brackets, and computed known-after-apply tags" -->
![Literal map keys with special characters and known-after-apply tags](https://raw.githubusercontent.com/oocx/tfplan2md/v1.54.1/docs/issues/169-runtime-review-fixes/literal-map-keys.png)

JSON scalar type changes (boolean/number/null to or from string) are detected and disambiguated:

<!-- release-screenshot: target-resource-id="module.f3_json_types.example_resource.type_changes"; focus="Shows JSON type-only diffs with disambiguated string quoting" -->
![JSON scalar type changes with quoted string disambiguation](https://raw.githubusercontent.com/oocx/tfplan2md/v1.54.1/docs/issues/169-runtime-review-fixes/json-type-diffs.png)

## 🔗 Commits

- `fix: resolve SARIF wildcards, rule defaults, and input validation`
- `fix: fix nested array sensitivity and use structured attribute paths`
- `fix: detect JSON value kind scalar diffs and disambiguate display`
- `fix: decouple actionability and filtering from presentation state`
- `fix: support identity and unknown imports with masking and treat pending moves neutrally`
- `fix: preserve deposed objects with distinct labels and collision-safe lookups`
- `fix: correlate relevant_attributes by attribute traversal precision`
- `fix: exclude empty update resources from drift relevance and verify literal dotted attributes in acceptance test`
- `fix: respect SARIF result kind for rule defaults and preserve case-distinct paths`
