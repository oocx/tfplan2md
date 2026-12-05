# Code Review: 162-net11-migration-cleanup

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-05

## Summary

Reviewed the 30-file diff for feature 162 (.NET 11 Migration Cleanup): NetAnalyzers 11.0.100 bump, local tool updates, stale build-log removal, documentation updates, batched Docker markdownlint execution with shared multi-file parser, and dynamic snapshot discovery in `scripts/update-test-snapshots.sh`. The code, test, and tooling changes are well-engineered — including the Developer's catch that the previous `--stdin` markdownlint invocation linted zero files and the clean handling of the newly exposed output issues via open questions and a shrink-only baseline. However, three stale `.NET 10` / `C# 13` statements remain in `README.md:5` and `docs/architecture.md:136-137` (missed by the narrow SC8 regex), and `work-protocol.md` does not explicitly record `dotnet format --verify-no-changes` or coverage applicability, requiring a small rework pass before release.

## Verification Results

Read-only review pass (no build, test, or lint commands executed directly). Developer evidence recorded in `docs/features/162-net11-migration-cleanup/work-protocol.md` after the last code commit: Release build (`--no-incremental`) 0 warnings / 0 errors; full TUnit suite via `scripts/test-with-timeout.sh` at default 120 s timeout with Docker and lint image ready: 2070 passed, 0 failed, 0 skipped in 40 s wall time (~6 s for `Lint_AllTestPlans_PassAllRules`, 112 plans); `.NET 11`-only SDK container check (`mcr.microsoft.com/dotnet/sdk:11.0`) passed end-to-end (`ALL-OK`); `reportgenerator` 5.6.2 verified to ship `tools/net11.0` and run locally with CI arguments; `scripts/update-test-snapshots.sh` verified on clean tree (`Found 12`, `Regenerated 113`, `src/` clean), throwaway class (`Found 13`, `Regenerated 114`), and wrong output path (`exit 1`, tree clean). Gaps in recorded evidence: `dotnet format src/tfplan2md.slnx --verify-no-changes` was not explicitly recorded in `work-protocol.md` (and code coverage applicability was not stated, though no production `.cs` files under `src/Oocx.TfPlan2Md/` changed). Could not execute `dotnet test`, `dotnet format`, or `markdownlint-cli2` in this read-only pass; verified git diffs, grep searches, lock files, snapshot count, class discovery matches, and file sync directly.

## Specification Compliance

SC1 (NetAnalyzers 11.x in Directory.Build.props and all 7 lock files, no 10.x): Met — `src/Directory.Build.props:14` and all 7 `packages.lock.json` files reference `11.0.100`, verified via `git grep`.
SC2 (Release build 0 warnings, reasoned suppressions): Met — no new suppressions added; Developer recorded `Release --no-incremental 0 warnings / 0 errors` in `work-protocol.md`.
SC3 (Every dotnet-tools.json tool ships net11.0 or is listed exception in docs/development.md): Met — `dotnet-tools.json:5-17` pins `dotnet-reportgenerator-globaltool` 5.6.2 (`net11.0` verified in `work-protocol.md`) and `husky` 0.8.0 (`rollForward: true`), documented in `docs/development.md:377-386`.
SC4 (`dotnet-coverage` removed, nothing breaks): Met locally — removed from `dotnet-tools.json`, 0 remaining references via `git grep`; CI verification belongs to Release Manager.
SC5 (.NET 11-only container check): Met — Developer recorded full `mcr.microsoft.com/dotnet/sdk:11.0` check ending `ALL-OK` in `work-protocol.md`.
SC6 (PR Validation passes with `reportgenerator`): Local `reportgenerator` invocation recorded in `work-protocol.md`; CI run belongs to Release Manager.
SC7 (`src/build-meziantou-baseline.txt` deleted): Met — removed in `1cd0c4b2`.
SC8 &amp; Scope item 3 (no .NET 10 / C# 13-14 residue in current docs): PARTIALLY MET (Blocker) — the literal SC8 `git grep` returns only the 6 allowed lines (`run-dotnet-tests` skill x2, `docs/architecture.md:1601` ADR-003 title, 3 `website/src/_data/` files), and `StyleGuideComplianceTests.cs`, `docs/spec.md`, `docs/features.md`, `docs/development.md`, `docs/testing-strategy.md`, `docs/release-notes-template.md`, `docs/test-framework-reliability.md` were updated. However, `README.md:5` (`.NET-10.0` badge) and `docs/architecture.md:136-137` (`.NET Runtime | 10.0` and `C# | 13`) still state .NET 10 / C# 13, missing Scope item 3.
SC9 (Full TUnit suite finishes inside 120 s default timeout with Docker): Met — `MarkdownLintFixture.cs:136-181` + `MarkdownLintIntegrationTests.cs:89-179`; Developer recorded 2070 passed, 0 failed, 0 skipped in 40 s wall time (~6 s for `Lint_AllTestPlans_PassAllRules`).
SC10 (Same plan set; failures name plan and violations): Met — `Lint_AllTestPlans_PassAllRules` keeps identical 112-plan selection, asserts `LintedFileCount == reports.Count`, and is proven by 4 unit tests in `MarkdownLintFixtureParsingTests.cs`, `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly` (`MarkdownLintIntegrationTests.cs:187-207`), plus Developer's recorded broken-plan and stale-entry checks.
SC11 (`docker-tests` job still runs `Lint_AllTestPlans_PassAllRules`): Code retains `[Category("Docker")]` and `[Timeout(120_000)]` (`MarkdownLintIntegrationTests.cs:24-25`); CI verification belongs to Release Manager.
SC12 (`scripts/update-test-snapshots.sh` has no hard-coded class list or target framework): Met — `scripts/update-test-snapshots.sh:58-77`, proven by `UpdateTestSnapshotsScriptTests.UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework` (`UpdateTestSnapshotsScriptTests.cs:21-32`).
SC13 (Clean-tree run leaves `src/` clean and reports every snapshot): Met — `scripts/update-test-snapshots.sh:58-138`; Developer recorded `Found 12, Regenerated 113, no WARN, src/ clean`.
SC14 (New snapshot class discovered without script edit): Met — `scripts/update-test-snapshots.sh:58-69`; Developer recorded throwaway-class check (`Found 13, Regenerated 114`).
SC15 (Zero regenerated snapshots exits non-zero with error and restores snapshots): Met — `scripts/update-test-snapshots.sh:104-112`; Developer recorded wrong-path check (`exit 1`, tree clean).
SC16 (No snapshot or rendered output change): Met — `git diff --stat origin/main...HEAD -- src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/` is empty and zero files under `src/Oocx.TfPlan2Md/**/*.cs` changed.

## What I Tried To Break

Actively checked: (1) Broader .NET 10 / 10.0 / C# 13-14 search across README.md, root docs, and docs/*.md beyond the narrow SC8 regex — uncovered three missed references at README.md:5 (`.NET-10.0` badge) and docs/architecture.md:136-137 (`.NET Runtime | 10.0` and `C# | 13`). (2) All 7 packages.lock.json files and src/Directory.Build.props for any remaining 10.0.101 or non-11.x NetAnalyzers entries (all clean at 11.0.100; TUnit lockfile's `tfplan2md` project reference updated cleanly to match `Oocx.TfPlan2Md.csproj` version 1.51.0). (3) `dotnet-coverage` removal across workflows, scripts, and docs (0 active references). (4) `src/build-meziantou-baseline.txt` deletion (only historical feature 031 docs/chat logs mention it). (5) `MarkdownLintFixture` stdin (`-`) and batch (`LintFilesAsync`) paths: temp-dir `0755`/file `0644` permissions, `:ro` bind mount, `finally` cleanup, concurrent stdout/stderr reads against pipe deadlock, regex handling of CRLF, column numbers, multi-alias rule names, header/summary lines, empty dictionary, dotfiles, filenames with spaces/colons, and `LintedFileCount` guards. (6) `MarkdownLintIntegrationTests` known-violations baseline (`s_knownViolationsByPlan`) shrink-only enforcement, masking of new rules on known-failing plans (verified new rules still fail), and Bitbucket `TrimEnd()` root cause in `BitbucketMarkdownPostProcessor.cs:89`. (7) `scripts/update-test-snapshots.sh` discovery regex against all 12 files calling `SnapshotTestAssertions.AssertMatchesSnapshot(` (verified exact 12-class match, 113 tracked snapshots, failure/restore paths on build failure and 0 regenerated snapshots, exit code 8 handling, `cd "$REPO_ROOT/src"` for MTP runner, `git -C "$REPO_ROOT"` relative paths). (8) Process guardrails: commit types (zero `feat`/`fix`/`perf`), `CHANGELOG.md` untouched, no premature `release-notes.md`, `.agents/` and `.claude/` `update-test-snapshots/SKILL.md` byte-identical with no unrelated workflow changes, `uat_trigger_paths` unaffected, zero snapshot diffs.

## Issues Found

### Blockers

- **Stale .NET 10.0 badge left in README.md** — `README.md:5`
  Line 5 of README.md still displays the shields.io `.NET 10.0` badge (`[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)`). Specification Scope item 3 requires every .NET 10 SDK/runtime statement in `README.md` and current `docs/*.md` to describe .NET 11 instead; this badge bypassed the SC8 `git grep` regex because of the hyphen (`.NET-10.0` vs `.NET 10`). Update the badge URL to `.NET-11.0`.
- **Technology Mapping table in docs/architecture.md still states .NET 10.0 and C# 13** — `docs/architecture.md:136`
  The Technology Mapping table in `docs/architecture.md` still lists `| **Runtime** | .NET Runtime | 10.0 | Execute compiled application |` (line 136) and `| **Language** | C# | 13 | Implementation language |` (line 137). This violates Specification Scope item 3 and contradicts lines 54-55 (`.NET 11` / `C# 15`) and line 155 (`C# 15`) of the same document; both rows bypassed the SC8 `git grep` regex because table pipes separate the technology name from the version. Update them to `11.0` and `15`.

### Majors

- **Developer verification log omits dotnet format check and coverage note** — `docs/features/162-net11-migration-cleanup/work-protocol.md:30`
  The Developer work-protocol entry records the Release build (`0 warnings / 0 errors`) and full TUnit test run (`2070 passed, 0 failed, 0 skipped, 40 s wall`), but omits explicit evidence of running `dotnet format src/tfplan2md.slnx --verify-no-changes` (which runs as its own PR Validation job) and does not state why code coverage was not re-measured (no production `.cs` files under `src/Oocx.TfPlan2Md/` changed). Run `dotnet format src/tfplan2md.slnx --verify-no-changes` after the rework edits and record both it and the coverage note in `work-protocol.md`.

### Minors

- **MarkdownLintFixture.cs exceeds the ~300-line file-size guideline (418 lines)** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintFixture.cs:19`
  `MarkdownLintFixture.cs` grew from ~211 lines to 418 lines, exceeding the AGENTS.md ~300-line guideline, because `MarkdownLintFixture` (lines 19-346) is bundled in the same file as three separate public records (`MarkdownLintResult`, `MarkdownLintViolation`, `MarkdownLintBatchResult`, lines 348-418). Moving the three result records (or the output parser) to a dedicated file would bring `MarkdownLintFixture.cs` near or below 300 lines. (`MarkdownLintIntegrationTests.cs` is also 329 lines, though mostly XML doc comments and test methods.)
- **ViolationPattern and LintFilesAsync filename validation diverge for spaces, colons, and dotfiles** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintFixture.cs:41`
  `LintFilesAsync` (line 147) validates only `!fileName.EndsWith(".md", StringComparison.Ordinal) || Path.GetFileName(fileName) != fileName`, which allows filenames containing whitespace, colons, or a leading dot (e.g., `my plan.md` or `.hidden.md`). However, `ViolationPattern` (`^(?&lt;file&gt;[^\s:]+):...`, line 41) will not match violations from filenames containing spaces or colons, and `*.md` ignores dotfiles. None of the current `TestData/*.json` files trigger this, so it does not break existing tests, but rejecting whitespace/colons/leading dots in `LintFilesAsync` (or widening `ViolationPattern` to `^(?&lt;file&gt;.+?):(?&lt;line&gt;\d+)...`) keeps the contract consistent.

### Suggestions

- **Add non-empty reports assertion and Summary error-count check in Lint_AllTestPlans_PassAllRules** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintIntegrationTests.cs:136`
  In `Lint_AllTestPlans_PassAllRules`, `result.LintedFileCount != reports.Count` would pass if `reports` were ever empty (`0 == 0`) once `s_knownViolationsByPlan` is emptied; asserting `reports.Count &gt; 0` prevents an empty-directory false positive. In addition, while `s_knownViolationsByPlan` keeps `ExitCode != 0` and `ViolationsByFile.Count &gt;= 3`, the `ExitCode != 0 &amp;&amp; ViolationsByFile.Count == 0` guard (line 141) only catches total parser failure rather than a single unparsed line; parsing `Summary: N error(s)` and asserting it matches the total parsed violations would catch partial parser drops too.

## Decision

`VERDICT: REWORK`
