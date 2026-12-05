# Work Protocol: 162-net11-migration-cleanup

**Work Item:** `docs/features/162-net11-migration-cleanup/`
**Workflow Type:** feature
**Created:** 2026-12-05

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-05
- **Summary:** Specified the .NET 11 migration cleanup: NetAnalyzers 10.0.101 to 11.x, local tools (reportgenerator to a net11.0 build, unused dotnet-coverage removed, Husky as a documented roll-forward exception because no .NET 11 build exists), .NET 10/C# 13 wording in README and current docs, deletion of the stale build log, the Lint_AllTestPlans_PassAllRules timeout, and snapshot-class discovery in update-test-snapshots.sh. Checked the residue on main at 793ff1b5 and NuGet target frameworks. Historical records, ADRs and website/src are out of scope. No HTML mock-up: no trigger applied (no request, no new layout).
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/specification.md, state.json, work-protocol.md
- **Problems Encountered:** The driver's notes missed two items, found while checking: dotnet-coverage is unused and has no .NET 11 build, and website/src/_data/architecturePage.js says C# 13. website/src is Web Designer-owned and fires the UAT gate by path rule, so it is split out as an open question. 7 open questions recorded with assumptions.
- **Cost:** 123k tokens, 6 min

### Architect

- **Date:** 2026-12-05
- **Summary:** Designed the .NET 11 cleanup: NetAnalyzers pinned at 11.0.100 (not the SDK-bundled analyzers), reportgenerator 5.6.2, dotnet-coverage removed, Husky documented as the roll-forward exception. Lint_AllTestPlans_PassAllRules lints all 112 rendered plans in one markdownlint container (read-only temp-dir mount, mode 0755, one shared multi-file parser, a linted-file-count guard against silent passes) instead of 112 sequential containers. update-test-snapshots.sh discovers classes by grepping for SnapshotTestAssertions.AssertMatchesSnapshot (12 classes, including 2 the old list missed) and derives the output dir via msbuild -getProperty:TargetDir. arch_contested=false: batching clearly wins on the time budget. No ADR. UAT N/A, with a contingency if an analyzer fix touches rendering paths.
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/design.md, state.json
- **Problems Encountered:** markdownlint-cli2's exact v0.20.0 output format and stream are unverified; the existing parser expects 'stdin:LINE RULE/name' on stdout and may already miss violations, so Task 5 captures real output first. The update-test-snapshots skill (.agents/, Workflow Engineer-owned) names the removed array; logged as an open question and assigned to the Developer as doc-follows-code. docs/architecture.md calls .NET 10 'Latest LTS'; .NET 11 is STS, flagged in Task 4.
- **Cost:** 120k tokens, 5 min

### Developer

- **Date:** 2026-12-05
- **Summary:** Tasks 1-8 done. NetAnalyzers 11.0.100 (7 lock files regenerated); no new diagnostics, Release build 0 warnings. reportgenerator 5.6.2 (ships net11.0, CI command run locally OK), dotnet-coverage removed, husky listed in a new 'Local tools that roll forward' table in docs/development.md. build-meziantou-baseline.txt deleted. Current docs moved to .NET 11 / C# 15 (architecture.md no longer says LTS; .NET 11 and C# 15 what's-new links checked, HTTP 200). Lint fixture: one internal multi-file parser over stdout+stderr, ParseLintedFileCount, repo .markdownlint.json mounted in both paths, LintFilesAsync batch (0755 dir / 0644 files, read-only mount, finally cleanup). Lint_AllTestPlans_PassAllRules now lints 112 plans (same count on main) in one container, about 6 s instead of a 120 s timeout. update-test-snapshots.sh discovers 12 classes by declaration in files calling SnapshotTestAssertions.AssertMatchesSnapshot and reads TargetDir from MSBuild; skill text updated and .claude/ synced. Verification after the last code commit: SC1 no 10.0.101 in src; SC2 Release --no-incremental 0 warnings / 0 errors; SC3 reportgenerator 5.6.2 has tools/net11.0, husky 0.8.0 tops out at net10.0 (listed exception); SC4 no dotnet-coverage hits; SC5 sdk:11.0 container lists only 11.0.0 runtimes, tool restore OK, husky v0.8.0, reportgenerator runs, commit-msg exit 1 on 'bad message' and 0 on 'docs: good message', ALL-OK; SC7 file gone; SC8 only the allowed hits (run-dotnet-tests skill x2, ADR-003 index row, 3 website/src/_data files); SC9 full suite via scripts/test-with-timeout.sh at default timeout, Docker and image ready: 2070 passed, 0 failed, 0 skipped, 40 s wall; SC10 broken-plan check showed '<plan>.json: N violations' with lines, stale-entry check showed its message (local edits, reverted); SC13 clean run: Found 12, Regenerated 113, no WARN, src/ clean; SC14 throwaway class: Found 13, Regenerated 114, throwaway.md written (removed, not committed); SC15 wrong output path: [ERROR] No snapshots were regenerated, exit 1, tree clean (reverted); SC16 no snapshot diff vs main. UAT not required (workflow-gate.sh uat). Docs updated: development.md, README.md, spec.md, architecture.md, features.md, testing-strategy.md (lint fixture + test table), release-notes-template.md, test-framework-reliability.md; report-style-guide.md skipped (no output change).
- **Artifacts Produced:** src/Directory.Build.props, src/**/packages.lock.json, dotnet-tools.json, src/build-meziantou-baseline.txt (deleted), src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/{MarkdownLintFixture.cs, MarkdownLintIntegrationTests.cs, MarkdownLintFixtureParsingTests.cs, UpdateTestSnapshotsScriptTests.cs, StyleGuideComplianceTests.cs}, scripts/update-test-snapshots.sh, .agents/skills/update-test-snapshots/SKILL.md (+ .claude copy), README.md, docs/{development,architecture,features,spec,testing-strategy,release-notes-template,test-framework-reliability}.md, design.md (ticked)
- **Problems Encountered:** markdownlint-cli2 v0.20.0 has no --stdin flag (stdin is glob '-'), so the existing single-input Docker lint tests linted 0 files and always passed; also no config was applied (defaults fail every report on MD013/MD033). Fixed in the fixture: '-' plus the repo .markdownlint.json, and a linted-count check. Linting for real exposed (a) Bitbucket --output reports missing the final newline (MD047, BitbucketMarkdownPostProcessor TrimEnd) and (b) MD059/MD036/MD024 in three TestData plans. Both change rendered output, so both are logged as open questions and offered as follow-up tasks; the tests use a stdout-newline workaround (a) and a shrink-only s_knownViolationsByPlan baseline (b). This deviates from design D3 ('no config file mounted'), which assumed the stdin path worked. First discovery regex matched 'class' in doc comments; tightened to declarations. Existing markdownlint errors in README/docs (260 across touched files) are pre-existing, same count on main.
- **Cost:** 160k tokens, 28 min

### Code Reviewer

- **Date:** 2026-12-05
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 2 Blocker, 1 Major, 2 Minor, 1 Suggestion
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/code-review.md
- **Problems Encountered:** None
- **Cost:** 207811 tokens, 306s

### Developer (round 2)

- **Date:** 2026-12-05
- **Summary:** Rework round 1 after code review. Blockers: README.md .NET badge -> 11.0; docs/architecture.md Technology Mapping -> .NET Runtime 11.0 / C# 15 (broader grep of README.md and docs/*.md: remaining .NET 10 / C# 13 hits are only historical ADRs 000/002/003/006, left as records). Major: Release build --no-incremental 0 warnings / 0 errors; dotnet format src/tfplan2md.slnx --verify-no-changes exit 0 (after the final code edit); full suite via test-with-timeout.sh 2078 passed, 0 failed, 0 skipped (21 s, Docker ready). Coverage not re-measured: no production .cs under src/Oocx.TfPlan2Md/ changed; all changes are test-project code. Minors: output parser moved to MarkdownLintOutputParser.cs and records to MarkdownLintResult.cs / MarkdownLintViolation.cs / MarkdownLintBatchResult.cs (MarkdownLintFixture.cs 418 -> 281 lines); new ValidateFileName rejects whitespace, colons and leading dots (red first: CS0117, then green). Suggestions: Lint_AllTestPlans_PassAllRules asserts reports.Count > 0 and compares Summary: N error(s) (new ParseErrorCount, unit-tested) with parsed violations. Docs: docs/testing-strategy.md updated for the parser class and new guards; features.md, report-style-guide.md, README usage skipped (no user-facing change). No snapshot or rendered output change, so no demo/UAT artifacts. markdownlint clean on docs/testing-strategy.md and docs/architecture.md; README.md shows only pre-existing MD031/MD033 at lines 767-837, untouched.
- **Artifacts Produced:** src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/{MarkdownLintFixture.cs, MarkdownLintOutputParser.cs, MarkdownLintResult.cs, MarkdownLintViolation.cs, MarkdownLintBatchResult.cs, MarkdownLintFixtureParsingTests.cs, MarkdownLintIntegrationTests.cs}, README.md, docs/architecture.md, docs/testing-strategy.md
- **Problems Encountered:** SC8 grep regex in specification missed the hyphenated badge and table-separated versions; a broader search was needed. design.md still names MarkdownLintFixture as the parser host (Architect-owned, not edited).
- **Cost:** 86k tokens, 5 min

### Code Reviewer (round 2)

- **Date:** 2026-12-05
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/code-review.md
- **Problems Encountered:** None
- **Cost:** 107422 tokens, 128s

### Release Manager

- **Date:** 2026-12-05
- **Summary:** Wrote release-notes.md, workflow-gate all passed, validate-release-notes passed on committed tree. Created PR #703 (build: finish .NET 11 migration cleanup) unattended (spec approved, UAT not required). PR Validation run 47532350285 green: reportgenerator 5.6.2 restored and Generate coverage report step succeeded (SC6); Docker integration tests job 14 passed, 0 failed (SC11). Not merged; Maintainer merges. No release expected (build/test/docs/chore commits only).
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/release-notes.md, PR #703
- **Problems Encountered:** None

### Retrospective

- **Date:** 2026-12-05
- **Summary:** Reviewed the cycle: one rework round (stale-residue search), reviewer-script unrouted REWORK on empty agy response, double-escaped review report, doc-size-dependent regex flake. 5 improvements with locations and verification; none started.
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/retrospective.md
- **Problems Encountered:** None
