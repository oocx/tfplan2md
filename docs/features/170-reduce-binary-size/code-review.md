# Code Review: 170-reduce-binary-size

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-12

## Summary

Round-3 review of feature 170 (`170-reduce-binary-size`) covering the post-PR-validation test rework (`6d53033f`, `2a764172`) against `origin/main...HEAD`. Production code, binary sizes, artifacts, and UAT outputs are untouched since round-2 approval, and the `CliProcessLimit` / 60 s timeout changes directly address the CI timeout failures. However, moving report comparisons into `InProcessCli.CreateReport` introduces a Blocker parallel race condition: every call invokes `ProgramEntry` with the default `AzureDevOps` render target and `--output`, writing `##vso[task.setvariable variable=tfplan2md_haschanges]...` to shared `Console.Out` concurrently with `[NotInParallel("CLI")]` tests in `ProgramMainTests` that capture `Console.Out` and assert that exact string is absent. Returning REWORK to fix this concurrency bug (plus one minor timeout-kill guard in `CliProcess.cs`).

## Verification Results

Read-only review pass (build, tests, CoverageEnforcer, and markdownlint were not executed in this pass). Audited Developer-recorded evidence in `docs/features/170-reduce-binary-size/work-protocol.md` and `measurements.md`:

- Developer (round 3, test-only + `docs/testing-strategy.md` rework): Release build `0 warnings`; `dotnet format` clean; full suite `3,704 passed, 0 failed, 0 skipped`; `Docker tests: ran, 20 passed`; CI timeout reproduction with `taskset` before fix (`12` failures on 4 cores, `3` on 2 cores) and after fix (`4/4` passed on 2 cores in 43–44 s, `4/4` on 4 cores in 35–37 s); started CLI processes reduced from `506` to `377`.
- Developer (round 2, final `src/Oocx.TfPlan2Md/` state `960ad9b0`, unchanged in round 3): coverage excluding Docker category `95.41%` line (threshold `84.48%`), `86.75%` branch (threshold `72.80%`), `CoverageEnforcer` passed; `markdownlint-cli2` 0 errors on all 38 changed artifacts/examples, `uat-plan.md`, work item docs, and ADR-015; rebuilt `tfplan2md-test:latest` with `--force`; final size/timing/comparison (`5,470,688` B uncompressed, `1,893,844` B LZMA, `17,940` runs / 0 diffs).
- Evidence gaps noted: Developer (round 3) did not re-record `CoverageEnforcer` or `markdownlint-cli2` on the edited `docs/testing-strategy.md` (inspected manually: clean markdown; `src/Oocx.TfPlan2Md/` unchanged so coverage baseline from round 2 still applies, though `CoverageEnforcer` should be noted if re-run after rework).
- Directly verified via read-only `git` commands: diff since round-2 approval touches only test files and docs (`src/Oocx.TfPlan2Md/` untouched), G2/G3/D1 greps all return 0 matches, `TestData/Snapshots/` only adds `cli-comprehensive-demo.md`, `CHANGELOG.md` and `.agents/` untouched.

## Specification Compliance

- **S1–S4 (Size & start-up):** Unchanged since round-2 approval; `src/Oocx.TfPlan2Md/`, `src/tools/`, and `.github/` were not touched in round 3. Proved by `docs/features/170-reduce-binary-size/measurements.md` (`5,470,688` B uncompressed \<= `5,500,000`, `1,893,844` B LZMA \<= `2,000,000`, `21.7 ms` unpacked / `114.3 ms` LZMA \<= `229.0 ms`, all 6 release platforms smaller in Actions run `49014364754`).
- **C1–C3 (CI size limit):** Unchanged in `.github/workflows/pr-validation.yml` (`MAX_IMAGE_BYTES: "1760000"` + actionable error message referencing ADR-015); proved by trial builds in `measurements.md` and confirmed green on PR Validation run `49028124212` per Release Manager log.
- **G1–G3 (Code removed):** Linker map recorded in `measurements.md` (only allowed `RegexParser.GroupNameFromNumber`); G2 and G3 greps re-verified directly with 0 matches.
- **E1–E8 (Behavioural equivalence & snapshots):** Unchanged production code; E1 recorded in `measurements.md` (`17,940` runs, 0 differences); E2–E6 proved by `UnresolvedGuidCollectorTests`, `JsonCompatibilityTests`, `JsonBindingReaderTests`, `TextPatternTests`, `GeneratedRegexReferenceTests`, and `EmbeddedTablesTests`; E7 verified (`TestData/Snapshots/` only adds `cli-comprehensive-demo.md` with `SNAPSHOT_UPDATE_OK` in `72dfb5a1`); E8 proved by full suite (`3,704 passed, 0 failed, 0 skipped`). However, the round-3 `InProcessCli` refactor in `JsonCompatibilityTests` introduces a parallel `Console.Out` race with `ProgramMainTests` (Blocker).
- **P1–P6 (Plans without `resource_changes`):** Implemented in `TerraformPlanRecognizer.cs`, `TerraformPlanReader.cs`, `TerraformPlanParser.cs` with red-green commits (`c198085c` -> `600e5307`). Proved in `PlanWithoutResourceChangesTests.cs` (all 3 repo fixtures, `NoChangePlan`, all 11 plan sections, errored warning, missing/null/empty via file and stdin, all 12 non-plan rows + untouched `--output` and `--unresolved-guids`, wrong-type `resource_changes`, missing `actions`). `InProcessCli.CreateReport` runs the complete command via `ProgramEntry.RunOnWorkerThread`, satisfying P1, but causes the `Console.Out` race with `ProgramMainTests` (Blocker).
- **R1–R3 (Release binaries & Docker):** Unchanged `.github/workflows/release.yml` and `scripts/verify-release-binary.sh`; `CliComprehensiveDemoSnapshotTests.cs` updated with `CliProcessLimit` and 60 s timeout; Docker tests (`20 passed`) recorded.
- **D1–D2 (Documentation):** `docs/adr-011-upx-binary-compression.md`, `docs/adr-015-size-sensitive-framework-features.md`, `docs/architecture.md`, `docs/architecture-rules.md`, `docs/features.md`, `docs/adr-007-architecture-boundary-enforcement.md`, and `docs/testing-strategy.md` updated; D1 `~5MB` grep verified empty.

## What I Tried To Break

Actively probed in this round-3 read-only review pass:

1. Parallel Console.Out/Console.Error isolation for InProcessCli: audited every `Console.*` call in `src/Oocx.TfPlan2Md/` and every `Console.SetOut`/`Console.SetError`/`[NotInParallel]` usage in `src/tests/`; found that `InProcessCli.CreateReport` triggers `ProgramEntry.cs:216-220` (`Console.WriteLine("##vso[task.setvariable variable=tfplan2md_haschanges]...")`) on every call because default `RenderTarget` is `AzureDevOps` (`CliParser.cs:194`), racing directly with `ProgramMainTests` (`[NotInParallel("CLI")]`) assertions at lines 549, 564, and 585 (Blocker).
2. Shared static state under parallel `InProcessCli`: checked `SensitiveValueTokens` (`Interlocked.Increment`), `TemporaryDirectory` (unique temp directory + GUID filenames), and `EquivalentTo` entries in `mapping-cases.json` (all 11 are valid mappings, no stderr warnings).
3. `CliProcess.RunAsync` cancellation/lifecycle: checked `using` disposal order (`killOnTimeout` disposed before `process`), stdin pipe buffering, `Environment.NewLine` parity between `--output` (`File.WriteAllText`) and stdout (`Console.WriteLine`), and timeout-vs-exit race in `cancellationToken.Register(() => process.Kill())` (Minor).
4. `CliProcessLimit` and `[Timeout]` coverage: verified via `git grep` that every `CliProcess.RunAsync` call site (`CliComprehensiveDemoSnapshotTests`, 5 methods in `PlanWithoutResourceChangesTests`, 2 methods in `JsonCompatibilityTests`) carries both `[ParallelLimiter<CliProcessLimit>]` and `[Timeout(CliProcessLimit.TestTimeout)]`.
5. Production/scope integrity since round-2 approval (`git diff 310a5c2b..HEAD --stat`): confirmed zero changes under `src/Oocx.TfPlan2Md/`, `src/tools/`, `.github/`, `artifacts/`, `examples/`, `TestData/Snapshots/`, `CHANGELOG.md`, or `.agents/`.
6. Spec G2/G3/D1 greps: re-verified `git grep -niE brotli -- src` (0 hits), `git grep -niE 'JsonSerializer|JsonSerializable|JsonSourceGeneration|JsonConverter|Json\.Serialization|JsonPropertyName' -- src/Oocx.TfPlan2Md` (0 hits), and `git grep -nE '~5 ?MB' -- docs/architecture.md docs/features.md` (0 hits).
7. Process & doc checks: verified `release-notes.md` was legitimately produced by Release Manager after round-2 approval and UAT approval (not premature) and remains accurate since production code did not change; checked `docs/testing-strategy.md` additions for markdownlint cleanliness; verified `test:`/`docs:` commit types obey the version-bump guardrail.

## Issues Found

### Blockers

- **InProcessCli.CreateReport writes ##vso lines to shared Console.Out concurrently with [NotInParallel("CLI")] tests** — `src/tests/Oocx.TfPlan2Md.TUnit/CLI/InProcessCli.cs:23`
  InProcessCli.CreateReport runs ProgramEntry.RunOnWorkerThread(["--hide-metadata", "--output", report, .. arguments]) without specifying --render-target. Because CliParser defaults RenderTarget to RenderTarget.AzureDevOps (src/Oocx.TfPlan2Md/CLI/CliParser.cs:194), ProgramEntry.RunWorkflow (src/Oocx.TfPlan2Md/ProgramEntry.cs:216-220) unconditionally writes `##vso[task.setvariable variable=tfplan2md_haschanges]{true|false}` to the process-wide Console.Out on every call — contradicting InProcessCli's doc comment ("It is written to a file, because the console is shared by all tests that run in parallel"). Neither PlanWithoutResourceChangesTests (~57 calls) nor JsonCompatibilityTests (~44 calls for EquivalentTo cases) has [NotInParallel("CLI")], so TUnit schedules them concurrently with ProgramMainTests (marked [NotInParallel("CLI")] at src/tests/Oocx.TfPlan2Md.TUnit/CLI/ProgramMainTests.cs:16), which redirects Console.Out via Console.SetOut and asserts `result.StdOut.Should().NotContain("##vso[task.setvariable variable=tfplan2md_haschanges]")` in three tests (lines 549, 564, 585). Any overlap injects the exact forbidden `##vso` string into ProgramMainTests's captured StdOut and causes intermittent CI test failures.

  Keep the fix in test code (avoiding src/ changes so the recorded binary sizes, artifacts, and UAT stay valid). For example:

  - Mark tests that call InProcessCli.CreateReport with [NotInParallel("CLI")] (trivial for PlanWithoutResourceChangesTests; for JsonCompatibilityTests, separate the ~44 EquivalentTo report-comparison checks or avoid invoking ProgramEntry's Console.Out emission so the ~350 CliProcess runs keep running in parallel under CliProcessLimit), OR
  - For pure report-equality helpers that do not need ProgramEntry's CLI variable emission (e.g., computing `expected` for JsonCompatibilityTests), either invoke CompositionRoot/ModelBuilder/Renderer directly or pass matching `--render-target github` on both sides where default AzureDevOps behavior is not under test.

  If callers of InProcessCli require [NotInParallel("CLI")], also note that rule in docs/testing-strategy.md alongside the InProcessCli guidance.

### Minors

- **Unguarded process.Kill() in CancellationToken callback can throw if timeout races with process exit** — `src/tests/Oocx.TfPlan2Md.TUnit/CLI/CliProcess.cs:38`
  Line 38 registers `cancellationToken.Register(() => process.Kill())` without checking `process.HasExited` or catching `InvalidOperationException` / `Win32Exception`. If the test timeout fires right as the child process is exiting (especially on Windows, where TerminateProcess can throw Win32Exception while a process is terminating), `process.Kill()` throws inside the cancellation callback instead of cleanly propagating timeout cancellation. Guard it with `try { if (!process.HasExited) { process.Kill(); } } catch (InvalidOperationException) { } catch (Win32Exception) { }` (and consider passing `cancellationToken` to `StandardInput.WriteAsync`).

## Decision

`VERDICT: REWORK`
