# Code Review: 169-runtime-review-fixes

**Reviewer:** claude (opus) · **Base:** `origin/main` · **Date:** 2026-12-12

## Summary

This is round 2 of the review of fix 169, which covers all 11 findings from the 1.54.0 runtime and SARIF review. I focused on the round-2 commits (fe20faa3 test, 1f565fca fix, 4ee2740b artifacts, fac5b5de docs) and re-checked that the round-1 baseline still holds.

All three round-1 items are resolved:

- **Major: SARIF `result.kind` ignored.** `SarifResultReader.ResolveResultLevel` now applies `rule.defaultConfiguration.level` only when `kind` is absent or `fail`. Other kinds get `none` when they carry no explicit level, and an explicit level still wins. Unit tests and a CLI exit-0 test cover this.
- **Major: no coverage numbers.** The protocol now records them: 91.68% line and 84.99% branch, and CoverageEnforcer passes.
- **Minor: case-insensitive path dedup.** `WildcardExpander.PathComparer` now uses `Ordinal` everywhere except Windows. Tests check that case-distinct files load and that equivalent paths still deduplicate.

The rest of the fix is unchanged since round 1. Demo artifacts, examples and `uat-plan.md` were regenerated at `1f565fc`, which is the last `src/` commit. One Minor finding is left, about case-insensitive macOS filesystems. It does not block release.

I could not write `code-review.md` or append to `work-protocol.md` because this pass is read-only; the orchestrator must record those.

## Verification Results

**Developer evidence (round 2, work-protocol.md):**

- Full Release suite: 2803/2803 passed, 0 skipped.
- Coverage run (`Category!=Docker`): 2783/2783 passed. CoverageEnforcer PASS with line 91.68% (threshold 84.48%) and branch 84.99% (threshold 72.80%).
- Doc/architecture/invariant tests: 32/32.
- markdownlint-cli2: 0 issues on `uat-plan.md` and all 31 artifacts/examples.
- `workflow-gate.sh preflight` passed.
- Docker line present: "Docker tests: NOT RUN LOCALLY (no docker command ...)". That is the accepted form, and no failing Docker-category test is claimed as environmental.

**What I checked myself:**

- Commit history shows red-green order: `test:` fe20faa3 comes before `fix:` 1f565fca, and every round-1 pair was also test-first.
- Artifact headers read `1.54.0 (1f565fc)`, which matches the last `src/` commit. The `chore` commit 4ee2740b and the docs commit fac5b5de touch no `src/` files.
- Snapshot updates come from round-1 commit 5bed4752, which carries `SNAPSHOT_UPDATE_OK` and a justification.
- The only uncommitted change is a Cost line appended to the round-2 protocol entry.

**What I could not do:** run tests, coverage or markdownlint myself. This pass was read-only, so I relied on the recorded evidence above.

## Specification Compliance

Each finding is listed as code, then the tests that prove it.

- **F1, nested-list sensitivity.** Code: `SensitivityHelper.IsMarked(AttributePath)` via `GetAncestors`, plus the rewritten string `GetHierarchicalPaths`. Tests: `SensitivityHierarchyTests` and `SensitiveValueInvariantTests` (create/update/delete across all targets). UAT: `module.f1_nested_sensitivity`.
- **F2, literal map keys.** Code: `AttributePath`, `AttributePathParser` and `TerraformKeyPath.TryUnescapeKey`; structured `NamedListFlattener`, `JsonFlattener` and `PrimitiveCollectionDiffer`; `AfterUnknownHelper` segment navigation. Tests: `NamedListModelTests`, `NamedListRenderingTests`, `AfterUnknownHelperTests`, the unmatched-bracket test, and an acceptance test. UAT: f2.
- **F3, JSON type changes.** Code: `NamedFlatPathEntry.Kind`, `AreScalarEntriesEqual`, `DisambiguateTypedDisplay`. Tests: `ResourceChangeStageTests` and the CLI `haschanges=true` test. UAT: f3.
- **F4, actionability vs presentation.** Code: `AllChangesSuppressedByFilter`, `DisplayFilteringStage.ShouldSuppressFromDisplay`, and `ReportAssemblyStage.HasAnyActionableChanges`, which runs before merging and is consumed in `ProgramEntry`. Tests: the display-filtering, attribute-filtering and ignore-case stage tests, plus 3 CLI tests. UAT: f4.
- **F5, identity/unknown imports.** Code: `Importing.Identity` and `Importing.Unknown`, `ResourceChangeStage.Importing` (with masking), `HasImport` consumers, `FormattedDetails`. Tests: the parser, refactoring, summary-enrichment, display-filtering, imported-prior-state and summary-sensitivity tests. UAT: f5, including the masked identity.
- **F6, pending moves.** Code: `isMoveAlreadyApplied = false`. Tests: `RefactoringOperationTests` and the snapshots. UAT: f6.
- **F7, deposed objects.** Code: `ResourceChange.Deposed`, `ModuleRelativeHeadingScope`, `BuildSummaryPrefix`, `BuildPreferredAddressLookup`. Tests: `CodeAnalysisTests`, `ActionsTests`, the summary-HTML builder tests and the parser tests. UAT: f7, with two deposed objects.
- **F8, attribute-traversal precision.** Code: `PlanContext.Matching`. Tests: `InlineRelevantAttributeTests`. UAT: f8.
- **F9, bare SARIF filenames and globs.** Code: `WildcardExpander` falls back to the current directory. Tests: `WildcardExpanderTests` and `CodeAnalysisWorkingDirectoryTests`.
- **F10, SARIF rule defaults.** Code: `SarifRuleMetadata.DefaultLevel` and `ResolveResultLevel`, now honoring `kind`. Tests: `SarifResultReaderTests` (fail, implicit, the 5 non-fail kinds, explicit override), `SarifDocumentReaderTests`, and two CLI tests (exit 10 for a rule default, exit 0 for `kind=pass`).
- **F11, invalid inputs.** Code: `CodeAnalysisLoader.ResolveInputFiles` and stricter document/run/rule readers. Tests: the loader, document-reader and run-reader tests and a CLI matrix.

Every finding has both code and tests. Docs are updated (`features.md`, `architecture.md`, `report-style-guide.md`, and the 038 spec and architecture). README and testing-strategy were skipped with stated reasons. `CHANGELOG` is untouched, and no `.agents/` or `scripts/` changes are bundled.

## What I Tried To Break

- **`ResolveResultLevel` edge cases.** A whitespace `kind` counts as omitted. `kind` `"fail"` matches case-insensitively. An explicit level wins over a non-fail `kind`. A non-fail `kind` maps to `none` (Informational), so it cannot trip the gate.
- **`ruleIndex` vs `ruleId` precedence.** Index is tried first and falls back to the id; an out-of-range index is guarded.
- **Explicit-file vs wildcard dedup consistency.** Both paths go through `Path.GetFullPath` and the same `PathComparer`.
- **Case-distinct test on case-insensitive filesystems.** The test asserts one finding there. That holds on Windows (`OrdinalIgnoreCase`) but not on macOS; see Minor.
- **Artifact freshness.** The header commit matches the last `src/` commit.
- **The new `azurerm_role_management_policy` cards in demo artifacts.** I confirmed in round 1 that they are genuine unfiltered empty updates.
- **Ordering of actionability vs parent-child merging in `ReportModelBuilder.Build`.**
- **Deposed lookup.** It prefers the live instance in either `resource_changes` order.
- **`uat-plan.md` re-render.** It covers F1–F8, including the masked identity, the unknown import, deposed headings and the fallback inputs.
- **Uncommitted working-tree change.** It is only the protocol Cost line.

## Issues Found

### Minors

- **PathComparer treats macOS (case-insensitive by default) as case-sensitive** — `src/Oocx.TfPlan2Md/CodeAnalysis/WildcardExpander.cs:18`
  `WildcardExpander.PathComparer` uses `OrdinalIgnoreCase` only when `OperatingSystem.IsWindows()`. On a default case-insensitive APFS volume, explicit inputs `scan.sarif` and `Scan.sarif` name the same file, but both pass `File.Exists` and both survive dedup, so findings are duplicated. `Load_CaseDistinctFilesOnCaseSensitiveFilesystem_LoadsAllFiles` assumes the other branch: when `Scan.sarif` already exists it expects one finding, which would fail on macOS. Not blocking today because CI and release target Linux and Windows only. A follow-up could dedup on file identity (canonical path via `FileSystemInfo.LinkTarget`/`ResolveLinkTarget`, or inode) or treat macOS like Windows.

### Suggestions

- **Remaining string-keyed JsonFlattener consumers (carried over from round 1)** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/JsonFlattener.cs:34`
  `DriftJson` (its fallback path), `MsGraphResourceViewModelFactory`, the AzApi helpers and the summary builders still call `ConvertToFlatDictionary` with dot-joined keys. None of these is a masking path. The Developer deferred this to a follow-up, which is acceptable.

## Decision

`VERDICT: APPROVED`
