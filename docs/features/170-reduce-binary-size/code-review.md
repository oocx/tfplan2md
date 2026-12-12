# Code Review: 170-reduce-binary-size

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-12

## Summary

Round-4 review of feature 170 (`170-reduce-binary-size`) covering the round-4 rework commit (`8f7bc269`) against `origin/main...HEAD`. Both findings from round-3 review are cleanly resolved in test code and `docs/testing-strategy.md`: `InProcessCli` now renders for GitHub via `InProcessCli.ReportOptions` so it never emits Azure DevOps `##vso` lines to the shared `Console.Out`, verified by a red-green `[NotInParallel]` test in `InProcessCliTests`, and `CliProcess.Kill` guards `InvalidOperationException`/`Win32Exception` with cancellable stdin writing. Production code, binary sizes, regenerated artifacts, and UAT outputs remain untouched since round-2 approval and UAT approval, and all Developer verification gates are complete and green.

## Verification Results

Read-only review pass (build, tests, CoverageEnforcer, and markdownlint were not executed in this pass). Audited Developer-recorded evidence in `docs/features/170-reduce-binary-size/work-protocol.md` and `measurements.md`:

- Developer (round 4, test-only + `docs/testing-strategy.md` rework): Release build `0 warnings`; `dotnet format` clean; full suite `3,705 passed, 0 failed, 0 skipped` (+1 new `InProcessCliTests` test, verified red-green); coverage `95.41%` line, `86.75%` branch, `CoverageEnforcer` passed; `Docker tests: ran, 20 passed`; CI timeout verification with `taskset` and coverage passed `4/4` on 2 cores (43–44 s) and `1/1` on 4 cores without coverage (19 s); `markdownlint` reported 28 pre-existing errors in `docs/testing-strategy.md` (0 new); shared-state checks across console stdout/stderr, stdin, cwd, env vars, and static state documented.
- Developer (round 2, final `src/Oocx.TfPlan2Md/` state `960ad9b0`, unchanged in rounds 3–4): final sizes `5,470,688` B uncompressed / `1,893,844` B LZMA, run time `21.7 ms` unpacked / `114.3 ms` LZMA, `17,940` binary comparison runs with `0` differences; `markdownlint-cli2` 0 errors on all 38 changed artifacts/examples, `uat-plan.md`, work item docs, and ADR-015; `tfplan2md-test:latest` rebuilt with `--force`.
- Directly verified via read-only `git` commands: diff since round-2 approval (`310a5c2b..HEAD`) touches only test files and docs (`src/Oocx.TfPlan2Md/`, `src/tools/`, `.github/`, `artifacts/`, `examples/`, `TestData/Snapshots/`, `CHANGELOG.md`, and `.agents/` untouched); G2, G3, and D1 greps return 0 matches.

## Specification Compliance

- S1–S4 (Size & start-up): Production code (`src/Oocx.TfPlan2Md/`), `src/tools/`, and `.github/` untouched since round-2 approval (`960ad9b0`). Proved in `docs/features/170-reduce-binary-size/measurements.md` (`5,470,688` B uncompressed \<= `5,500,000`; `1,893,844` B LZMA \<= `2,000,000`; `21.7 ms` unpacked / `114.3 ms` LZMA \<= `229.0 ms`; all 6 release platforms smaller in Actions run `49014364754`).
- C1–C3 (CI size limit): Implemented in `.github/workflows/pr-validation.yml` (`MAX_IMAGE_BYTES: "1760000"`, actionable message referencing ADR-015); proved by trial builds in `measurements.md` and green on PR Validation run `49028124212` per Release Manager log.
- G1–G3 (Code removed): Linker map recorded in `measurements.md` (only allowed `RegexParser.GroupNameFromNumber`); G2 (`brotli` in `src`) and G3 (serializer/converter/property-name symbols in `src/Oocx.TfPlan2Md`) re-verified directly with 0 hits.
- E1–E8 (Behavioural equivalence & snapshots): E1 recorded in `measurements.md` (`17,940` runs, 0 differences); E2–E6 proved by `UnresolvedGuidCollectorTests`, `JsonCompatibilityTests`, `JsonBindingReaderTests`, `TextPatternTests`, `GeneratedRegexReferenceTests`, and `EmbeddedTablesTests`; E7 verified (`TestData/Snapshots/` only adds `cli-comprehensive-demo.md` with `SNAPSHOT_UPDATE_OK` in `72dfb5a1`); E8 proved by full suite (`3,705 passed, 0 failed, 0 skipped`) plus new `InProcessCliTests.CreateReport_ValidPlan_WritesNothingToTheSharedConsole` guaranteeing shared-console isolation.
- P1–P6 (Plans without `resource_changes`): Implemented in `TerraformPlanRecognizer.cs`, `TerraformPlanReader.cs`, `TerraformPlanParser.cs` with red-green commits (`c198085c` -> `600e5307`). Proved in `PlanWithoutResourceChangesTests.cs` (all 3 repo fixtures, `NoChangePlan`, all 11 plan sections, errored warning, missing/null/empty via file and stdin, all 12 non-plan rows + untouched `--output` and `--unresolved-guids`, wrong-type `resource_changes`, missing `actions`), using `InProcessCli.ReportOptions` consistently for file-vs-stdin comparisons.
- R1–R3 (Release binaries & Docker): `.github/workflows/release.yml` (`upx --best --lzma --all-filters`, `macos-arm64` unpacked, `scripts/verify-release-binary.sh` on all 6 platforms), `CliComprehensiveDemoSnapshotTests.cs` (`CliProcessLimit`, 60 s timeout), and Docker tests (`20 passed`).
- D1–D2 (Documentation): Updated `docs/adr-011-upx-binary-compression.md`, `docs/adr-015-size-sensitive-framework-features.md`, `docs/architecture.md`, `docs/architecture-rules.md`, `docs/features.md`, `docs/adr-007-architecture-boundary-enforcement.md`, and `docs/testing-strategy.md` (including round-4 `InProcessCli.ReportOptions` and shared-console guidance). D1 `~5MB` grep verified empty.

## What I Tried To Break

Actively probed in this round-4 read-only review pass:

1. Console output/error isolation for InProcessCli: audited every `Console.*` call across `src/Oocx.TfPlan2Md/` (25 call sites) and inspected `ProgramEntry.cs` end-to-end; confirmed that with `InProcessCli.ReportOptions` (`--hide-metadata --render-target github`) and `--output <file>`, `ProgramEntry.RunWorkflow` never writes `##vso[task.setvariable ...]` or markdown to `Console.Out`, and no warning/error is emitted on valid inputs.
2. Compatibility data safety for in-process runs: inspected all `equivalentTo` entries in `TestData/JsonCompatibility/mapping-cases.json` and `plan-cases.json` (plus `PlanWithoutResourceChangesTests` inputs); confirmed none use unknown actions (which would trigger `ResourceChangeStage.Helpers.cs:140` `Console.Error`) or malformed mappings.
3. Paired option consistency: verified every `InProcessCli.CreateReport` and `CliProcess.RunAsync` comparison site (`PlanWithoutResourceChangesTests.cs:56-58`, `JsonCompatibilityTests.cs:50-61`, `JsonCompatibilityTests.cs:103-116`) passes the same `InProcessCli.ReportOptions` to both sides so stdout (`+ Environment.NewLine`) and file output match identically.
4. `InProcessCliTests.cs` isolation and cleanup: verified `[NotInParallel]` prevents overlap with all other tests while redirecting `Console.Out`/`Console.Error`, and `try/finally` restores both streams unconditionally.
5. `CliProcess.cs` timeout cancellation and disposal ordering: verified `using var process` is declared before `using var killOnTimeout`, so C# reverse disposal order disposes `killOnTimeout` (draining any in-flight `Kill(process)` callback) before `process.Dispose()`, preventing `ObjectDisposedException`; verified `Kill(Process)` catches `InvalidOperationException` and `Win32Exception`; verified `standardInput.AsMemory()` safely handles `null` and honors `cancellationToken`.
6. Scope and artifact integrity since round-2 approval (`git diff 310a5c2b..HEAD --stat`): confirmed zero changes under `src/Oocx.TfPlan2Md/`, `src/tools/`, `.github/`, `artifacts/`, `examples/`, `TestData/Snapshots/`, `CHANGELOG.md`, or `.agents/`. Re-ran spec G2, G3, and D1 greps (all 0 matches) and verified round-4 commit `8f7bc269` uses `test:` (obeying the version-bump guardrail).

## Issues Found

None.

## Decision

`VERDICT: APPROVED`
