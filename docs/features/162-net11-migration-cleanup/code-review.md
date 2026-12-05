# Code Review: 162-net11-migration-cleanup

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-05

## Summary

Reviewed the complete 35-file branch diff for feature 162 (.NET 11 Migration Cleanup) after round 2 rework. Every finding from round 1 has been cleanly resolved: the stale .NET 10.0 badge in README.md and the .NET 10.0 / C# 13 Technology Mapping rows in docs/architecture.md are updated, work-protocol.md records complete post-edit verification including dotnet format --verify-no-changes and coverage applicability, MarkdownLintFixture.cs is refactored below 300 lines (281 lines) with MarkdownLintOutputParser and result records extracted, batch file names are strictly validated to match the parser and glob contract, and Lint_AllTestPlans_PassAllRules now guards against both empty plan sets and partial parser drops via Summary error-count matching. All specification criteria, documentation updates, and process guardrails are satisfied.

## Verification Results

Read-only review pass (no build, test, or lint commands executed directly). Developer evidence recorded in docs/features/162-net11-migration-cleanup/work-protocol.md after the final code commit (813ea214): Release build (--no-incremental) 0 warnings / 0 errors; dotnet format src/tfplan2md.slnx --verify-no-changes exit 0; full TUnit test suite via scripts/test-with-timeout.sh at default 120 s timeout with Docker ready: 2078 passed, 0 failed, 0 skipped in 21 s wall time (matching the +8 delta from round 1's 2070 tests for the 8 new parser/validation test cases); coverage applicability explicitly noted (no production .cs files under src/Oocx.TfPlan2Md/ changed); markdownlint clean on docs/testing-strategy.md and docs/architecture.md (README.md has only pre-existing MD031/MD033 at untouched lines 767-837). Round 1 also recorded the .NET 11-only SDK container check (ALL-OK), reportgenerator 5.6.2 net11.0 verification and local CI-args run, broken-plan and stale-entry lint checks, and update-test-snapshots.sh checks (SC13/SC14/SC15). Directly verified via read-only git and file tools: commit history and types, SC8 and broader .NET 10 / C# 13-14 greps, all 7 lock files, zero snapshot or production .cs diffs, file line counts, and full code inspection of all changed C# and shell files. Could not run dotnet test, dotnet format, or markdownlint-cli2 directly in this read-only pass.

## Specification Compliance

SC1 (NetAnalyzers 11.x in Directory.Build.props and all 7 lock files, no 10.x): Met — src/Directory.Build.props:14 and all 7 packages.lock.json reference 11.0.100 (verified via git grep).
SC2 (Release build 0 warnings, reasoned suppressions): Met — zero new suppressions; Developer recorded Release --no-incremental 0 warnings / 0 errors after final code commit in work-protocol.md:46.
SC3 (Every dotnet-tools.json tool ships net11.0 or is listed exception in docs/development.md): Met — dotnet-tools.json:5-17 pins dotnet-reportgenerator-globaltool 5.6.2 (tools/net11.0 verified) and husky 0.8.0 (rollForward: true), documented in docs/development.md:377-386.
SC4 (dotnet-coverage removed, nothing breaks): Met locally — removed from dotnet-tools.json, zero references outside historical docs (verified via git grep); CI verification belongs to Release Manager.
SC5 (.NET 11-only container check): Met — Developer recorded mcr.microsoft.com/dotnet/sdk:11.0 check passing end-to-end (ALL-OK) in work-protocol.md:30.
SC6 (PR Validation passes with reportgenerator): Local reportgenerator run with CI args recorded in work-protocol.md:30; CI run belongs to Release Manager.
SC7 (src/build-meziantou-baseline.txt deleted): Met — deleted in commit 1cd0c4b2.
SC8 &amp; Scope item 3 (no .NET 10 / C# 13-14 residue in current docs or StyleGuideComplianceTests.cs): Met — exact SC8 git grep returns only the 6 allowed hits (run-dotnet-tests skill x2, docs/architecture.md:1601 ADR-003 index row, 3 website/src/_data/ files); broader grep confirms README.md:5, docs/architecture.md:136-137, and all other current docs are updated to .NET 11 / C# 15.
SC9 (Full TUnit suite finishes inside 120 s default timeout with Docker): Met — MarkdownLintFixture.cs:117-158 and MarkdownLintIntegrationTests.cs:89-188; Developer recorded 2078 passed, 0 failed, 0 skipped in 21 s wall time via scripts/test-with-timeout.sh at default timeout.
SC10 (Same plan set; failures name plan and violations): Met — Lint_AllTestPlans_PassAllRules preserves the 112-plan selection, asserts reports.Count &gt; 0, LintedFileCount == reports.Count, and ParseErrorCount == parsedViolationCount; proven by 11 test cases in MarkdownLintFixtureParsingTests.cs, LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly (MarkdownLintIntegrationTests.cs:196-216), and Developer's broken-plan/stale-entry checks.
SC11 (docker-tests CI job still runs Lint_AllTestPlans_PassAllRules): Code retains [Category("Docker")] and [Timeout(120_000)] (MarkdownLintIntegrationTests.cs:24-25); CI verification belongs to Release Manager.
SC12 (scripts/update-test-snapshots.sh has no hard-coded class list or target framework): Met — scripts/update-test-snapshots.sh:58-77, proven by UpdateTestSnapshotsScriptTests.UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework (UpdateTestSnapshotsScriptTests.cs:21-32).
SC13 (Clean-tree run leaves src/ clean and reports every snapshot): Met — scripts/update-test-snapshots.sh:58-138; Developer recorded Found 12, Regenerated 113, no WARN, src/ clean.
SC14 (New snapshot class discovered without script edit): Met — scripts/update-test-snapshots.sh:58-69; Developer recorded throwaway-class check (Found 13, Regenerated 114).
SC15 (Zero regenerated snapshots exits non-zero with error and restores snapshots): Met — scripts/update-test-snapshots.sh:104-112; Developer recorded wrong-path check (exit 1, tree clean).
SC16 (No snapshot or rendered output change): Met — zero diff under src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/ and zero .cs changes under src/Oocx.TfPlan2Md/.

## What I Tried To Break

Actively checked: (1) All round 1 findings and their fixes — verified README.md:5 badge updated to .NET-11.0, docs/architecture.md:136-137 Technology Mapping updated to 11.0 / 15, work-protocol.md round 2 entry explicitly logs Release build, dotnet format --verify-no-changes exit 0, full TUnit suite (2078 passed, exact +8 delta for the 8 new test cases), and coverage applicability. (2) Exhaustive SC8 regex and broader .NET 10 / 10.0 / net10 / C# 13-14 grep across README.md, current docs/*.md, src/, scripts/, and .github/ — confirmed zero remaining stale references outside Out of Scope items (the only net10 mention in current docs is docs/development.md:384 explaining why Husky 0.9.1 rolls forward). (3) NetAnalyzers 11.0.100 in src/Directory.Build.props and all 7 packages.lock.json files, zero 10.0.101 hits, zero dotnet-coverage hits, src/build-meziantou-baseline.txt removed. (4) Extracted MarkdownLintOutputParser.cs (113 lines) and record files (MarkdownLintResult.cs 45 lines, MarkdownLintViolation.cs 16 lines, MarkdownLintBatchResult.cs 16 lines), bringing MarkdownLintFixture.cs down from 418 to 281 lines. (5) Probed ValidateFileName edge cases (empty string, .md, leading dot, whitespace, colons, path separator, non-.md extension) and verified consistency with ViolationPattern and the *.md glob. (6) Traced all branches of Lint_AllTestPlans_PassAllRules: reports.Count &gt; 0 guard, LintedFileCount == reports.Count guard, non-zero exit with zero parsed violations guard, Summary: N error(s) vs parsedViolationCount guard, shrink-only s_knownViolationsByPlan enforcement, and Bitbucket stdout-newline workaround. (7) Verified XML doc comments on all new/modified members, access modifiers, zero snapshot or src/Oocx.TfPlan2Md/*.cs changes, CHANGELOG.md untouched, no premature release-notes.md, .agents/ and .claude/ update-test-snapshots/SKILL.md byte-identical, and all commit types obey the no-release version-bump guardrail (docs/build/chore/test only).

## Issues Found

None.

## Decision

`VERDICT: APPROVED`
