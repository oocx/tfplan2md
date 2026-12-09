# Code Review: 167-rendering-fixes

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-10

## Summary

Round-7 review of fix/167-rendering-fixes covering commit 4540d147 (exact .NET SDK 11.0.100 pin via src/global.json rollForward: disable, workflow/action SDK verification updates, and docs/testing-strategy.md + docs/architecture.md updates) plus the post-round-6 UAT cycle 2 report and rewritten release-notes.md. Zero C#, csproj, snapshot, or rendering files changed since round-6 approval (f13bc69b), and the exact SDK pin correctly addresses the PR #717 NU1004 locked-mode restore failure caused by actions/setup-dotnet widening latestFeature to 11.0.101. No Blockers found; two Majors are flagged on the new Verify .NET SDK selection snippet (Windows CRLF handling in release.yml and checking cd src instead of the repo root where restore/build/publish execute) alongside three Minors (one new doc note and two carried over from round 6). Verdict: APPROVED.

## Verification Results

Recorded in docs/issues/167-rendering-fixes/work-protocol.md:

- Round 7 (commit 4540d147, toolchain/workflow/docs only; no C# or rendering changes): locked-mode restore OK with SDK 11.0.100; verified pinned mcr.microsoft.com/dotnet/sdk:11.0-alpine digest ships 11.0.100; full solution suite 2373 passed, 0 failed, 0 skipped; Docker tests: ran, 18 passed.
- Round 6 (final C# src/ commit f13bc69b, unchanged since): full solution suite (Debug) 2373 passed, 0 failed, 0 skipped; Release non-Docker suite with coverage 2355 passed, 0 failed, 0 skipped; CoverageEnforcer line 92.13% / branch 85.71% vs thresholds 84.48% / 72.80% (PASS); dotnet format --verify-no-changes exit 0; Release build --no-incremental 0 warnings, 0 errors; Docker tests: ran, 18 passed; markdownlint-cli2 clean on uat-plan.md and 31 changed artifacts/examples.
- Verified directly in this read-only pass via git diff/show/grep/ls-files: zero C#/csproj/test/snapshot changes between f13bc69b and HEAD (4540d147); scripts/uat-helpers.sh check_artifact_freshness ignores src/global.json so f13bc69 artifacts stay fresh; CHANGELOG.md, .agents/, and scripts/ are untouched; commit 4540d147 uses non-bumping build: type.
- Not executed directly in this read-only review pass: dotnet restore/build/test, CoverageEnforcer, dotnet format, Docker tests, markdownlint-cli2, and Windows/macOS execution of .github/workflows/release.yml.

## Specification Compliance

- #715 (musl NativeAOT stack-guard crash): Implemented in src/Oocx.TfPlan2Md/Program.cs:15 and ProgramEntry.cs:24-67 (16 MB dedicated worker thread); proved by DockerIntegrationTests.Docker_BuildDefinitionUpdate_RendersOnEveryRun and ProgramEntryWorkerThreadTests. Unchanged since round 6.
- #716 (AzDO variable summaries under list-level sensitivity): Implemented in AzureDevOpsVariableSummary.cs, VariableSummaryFactories.cs, NamedElementSummaryNames.cs; proved by 7 tests in AzureDevOpsBuildDefinitionTests and AzureDevOpsVariableGroupTests. Unchanged since round 6.
- #706 (module-relative address suffix on all per-resource headings): Implemented in MarkdownWriter.cs, ResourceChangeModel.cs, ReportRenderer.cs, MarkdownRenderer.cs, and all 10 renderers; proved by SiblingHeadingInvariantTests and MarkdownLintIntegrationTests. Unchanged since round 6.
- Scope D (D1-D8 and Maintainer Decisions 4-5): Implemented across SensitiveStateMasker/SensitiveStateMaskWriter/MaskedStates/SensitiveValueTokens/AttributeChangeDetection, ResourceChangeModel.Sensitivity.cs, VariableSensitivity.cs, VariableExtrasMasking.cs, AzApi, AzureRM, AzureAD, AzureDevOps, and Outputs; proved by SensitiveValueInvariantTests, ProviderSensitivityTests, SensitiveChangeDetectionTests, SummarySensitivityTests, OutputSensitivityTests, AzureDevOpsVariableSensitivityTests, and AzureRMApimNamedValueFactoryTests. Unchanged since round 6.
- Round-7 CI/toolchain fix (PR #717 NU1004 / SDK 11.0.101 drift): Implemented in src/global.json:4 (rollForward: disable), .github/actions/dotnet-restore/action.yml:22-28, .github/workflows/coverage-data.yml:37-40, .github/workflows/release.yml:334,340-343, docs/testing-strategy.md:15-24, and docs/architecture.md:54; verified locally with locked-mode restore on SDK 11.0.100, full test suite (2373 passed), and Docker tests (18 passed), with two Major hardening findings in the new Verify .NET SDK selection snippet (Windows CRLF in release.yml and cd src vs repo root check).
- UAT, release notes, and artifacts: UAT cycle 2 completed and approved (gates.uat: approved in state.json; uat-report.md updated in 839b19cc); release-notes.md updated for scope D and decisions 1-5 in c6a63518; demo artifacts and uat-plan.md remain fresh at final C# commit f13bc69.

## What I Tried To Break

1. Audited commit 4540d147 (round-7 SDK pin fix) across src/global.json, .github/actions/dotnet-restore/action.yml, .github/workflows/coverage-data.yml, .github/workflows/release.yml, docs/testing-strategy.md, and docs/architecture.md.
2. Searched all .github/ workflows and actions plus src/Dockerfile for setup-dotnet, global.json, dotnet --version, jq, and 11.x SDK references to verify no other workflow still floats the SDK version (ci.yml already used global-json-file: src/global.json; pr-validation.yml delegates to .github/actions/dotnet-restore; Dockerfile and release.yml musl builds both pin mcr.microsoft.com/dotnet/sdk:11.0-alpine@sha256:52556c0fb9d0f609ae9aeab9efeeba96f4acc2f7038f7696f2235ccbdbb8e290).
3. Traced Windows Git Bash (windows-latest, shell: bash) execution of release.yml:340-343 for jq and dotnet.exe line endings (found Major CRLF hazard on windows-x64).
4. Traced working-directory resolution of src/global.json between Verify .NET SDK selection (cd src && dotnet --version) and downstream repo-root dotnet restore/format/build/publish steps against the issue 153 root-level SDK isolation requirement (found Major weakened guard).
5. Checked scripts/uat-helpers.sh:304-305 (check_artifact_freshness) to confirm src/global.json does not match .(cs|sbn|csproj)$ and therefore does not invalidate the f13bc69 demo artifacts or UAT plan; confirmed via git diff --name-only f13bc69b..HEAD that zero C#, csproj, test, or snapshot files changed since round-6 approval.
6. Checked process and guardrail compliance: verified CHANGELOG.md, .agents/, and scripts/ are untouched; verified commit 4540d147 uses non-version-bumping build: type; verified release-notes.md (rewritten in c6a63518) and uat-report.md (UAT cycle 2 in 839b19cc) resolved round-6's stale-artifact Minor; confirmed unstaged work-protocol.md diff is only the driver-appended Cost line for round 7.

## Issues Found

### Majors

- **Windows CRLF hazard in release.yml Verify .NET SDK selection** — `.github/workflows/release.yml:340`
  On the windows-x64 release matrix leg (runs-on: windows-latest, shell: bash), dotnet.exe --version is a native Windows executable that writes CRLF (11.0.100\r\n). Bash command substitution $(...) strips only trailing \n, leaving a trailing \r in actual. That always embeds a stray carriage return in echo "SDK: $actual (pinned: $expected)" (mangling the log line), and if jq emits LF instead of CRLF (for example under MSYS2 jq or a future jq binary-stdout default), test "$actual" = "$expected" fails the windows-x64 release job and aborts consolidate-checksums after merge, where PR Validation does not cover release.yml. Strip CR on both values (e.g., | tr -d '\r') in .github/workflows/release.yml:340-341.
- **Verify .NET SDK selection checks inside src/ instead of the repo root where restore/build/publish run** — `.github/actions/dotnet-restore/action.yml:26`
  .github/actions/dotnet-restore/action.yml:26, .github/workflows/coverage-data.yml:38, and .github/workflows/release.yml:341 check actual="$(cd src && dotnet --version)", whereas the subsequent dotnet restore, dotnet format, dotnet build, and dotnet publish commands execute from the repository root where src/global.json does not apply. Issue 153 specifically introduced DOTNET_INSTALL_DIR isolation and a root-level SDK assertion because root-level dotnet bypassed src/global.json and selected a preinstalled runner SDK. Checking only inside src/ passes even if DOTNET_INSTALL_DIR isolation regresses and a second SDK is active at the repo root. Run dotnet --version at the repository root (or verify both root and src/) so the guard covers the exact invocation context used by restore/build/publish.

### Minors

- **testing-strategy.md omits release.yml's duplicated musl SDK digest from the upgrade checklist** — `docs/testing-strategy.md:18`
  docs/testing-strategy.md:18-24 states that musl release builds use the SDK image pinned by digest in src/Dockerfile and instructs maintainers to raise the SDK by updating src/global.json, the Dockerfile image digest, and the lock files together. In fact, .github/workflows/release.yml:382 duplicates the mcr.microsoft.com/dotnet/sdk:11.0-alpine@sha256:... digest (and line 467 duplicates runtime-deps). Mentioning .github/workflows/release.yml in the SDK upgrade note avoids leaving musl release binaries on an older SDK digest on the next upgrade.
- **One-sided sensitivity mark on an absent/empty AzDO extra attribute is not propagated by ShareMasks** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/VariableGroupExtractors.cs:183`
  Carried over from round 6: in VariableGroupExtractors.cs:183 and BuildDefinitionExtractors.cs:93, MaskedFields is computed from VariableColumnKeys.Concat(extras.Keys). If an uncolumned extra attribute is absent or empty on the side that marks it sensitive while the other side sets a non-empty value without a sensitivity mark, the key is absent from extras.Keys on the sensitive side and ShareMasks does not carry it to the other side. Narrow edge case because Terraform schema-sensitive attributes are marked on both sides in real plans.
- **Pre-existing modified files exceed the ~300-line guideline** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/VariableGroupFormatters.cs:1`
  Carried over from round 6: VariableGroupFormatters.cs (358 lines), BuildDefinitionFormatters.cs (484), BuildDefinitionBlockExtractors.cs (372), BuildDefinitionRenderer.cs (444), MarkdownWriter.cs (333), and ReportModelBuilder.ParentChildMerging.cs (1085) exceed the ~300-line guideline in AGENTS.md. Non-blocking.

## Decision

`VERDICT: APPROVED`
