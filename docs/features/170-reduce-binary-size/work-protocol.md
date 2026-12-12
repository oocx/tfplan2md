# Work Protocol: 170-reduce-binary-size

**Work Item:** `docs/features/170-reduce-binary-size/`
**Workflow Type:** feature
**Created:** 2026-12-12

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-12
- **Summary:** Wrote the specification for reducing the binary size: embedded JSON without Brotli, no JsonSerializer, no run-time regex engine, and LZMA packing for release binaries, with unchanged reports, input handling and error messages. Recorded four open questions, one of them visible in the output. No mock-up: rendered output does not change.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/specification.md
- **Problems Encountered:** scripts/next-issue-number.sh ran for several minutes in this shallow clone because it fetches all copilot/* branches. Used the number cached by the session hook (170) and confirmed with git ls-remote that no 17x branch existed. The combined size of exactly this scope has not been measured, so the size limits rest on an estimate.
- **Cost:** unavailable (harness reported no usage for the background subagent)
- **Cost:** 145k tokens, 9 min
- **Cost:** 187k tokens, 11 min (spec revision after the gate)

### Architect

- **Date:** 2026-12-12
- **Summary:** Designed the reduction: one forward-only JSON reader that tracks the path, an NFA matcher for string patterns, generated regular expressions for fixed patterns, unchanged table bytes, the plan rule in the parser, LZMA packing, a release check against a committed report and a rule for the CI limit. Test plan, UAT plan and 12 tasks included. Architecture not contested. Throwaway builds of this scope: 5,413,408 bytes uncompressed and 1,882,420 with LZMA, without path tracking.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/design.md, docs/adr-015-size-sensitive-framework-features.md, docs/adr-011-upx-binary-compression.md
- **Problems Encountered:** Exactly this scope is larger than the specification's estimate (5.41 MB instead of 5.3 MB), so only 86 KB are left below the uncompressed limit for path tracking. The analysis matcher was 32 ms slower than needed and wrong for values with a line break. The first container build spent about 8 minutes restoring packages.
- **Cost:** 312k tokens, 30 min

### Developer

- **Date:** 2026-12-12
- **Summary:** Implemented all 12 tasks. The static linux-musl-x64 binary shrinks from 7,984,896 to 5,470,624 bytes uncompressed (limit 5,500,000) and from 2,777,520 to 1,893,452 bytes with LZMA (limit 2,000,000). The demo run takes 115 ms packed, against 229 ms. Every release platform is smaller. Plans without resource_changes work again and other JSON gets a clear error. CI limit for the ARM64 image: 1,760,000 bytes. Old and new binaries agree in 17,940 runs, with 0 differences. Full suite: 3,699 passed, 0 skipped. Docker tests: ran, 20 passed. Trial branch size-trial/170 deleted. Docs updated: architecture.md, features.md, architecture-rules.md, testing-strategy.md, ADR-007, ADR-011. Skipped: README.md (no option or installation change) and report-style-guide.md (no rendering change).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/, src/tools/JsonEmbedGenerator/, src/tests/Oocx.TfPlan2Md.TUnit/, scripts/verify-release-binary.sh, .github/workflows/release.yml, .github/workflows/pr-validation.yml, docs/features/170-reduce-binary-size/measurements.md, docs/features/170-reduce-binary-size/uat-plan.json, docs/features/170-reduce-binary-size/uat-plan.md, artifacts/, examples/
- **Problems Encountered:** The first version of the JSON binding missed the uncompressed limit by 11,808 bytes; sharing one dictionary type between the record bindings saved 42 KB. Only 29 KB are left below the limit. The design named TerraformPlanReader.Actions.cs and put the plan rule into the reader; CA1506 allows 20 types per class, so these are TerraformPlanActionReader, ResourceChangeReader and TerraformPlanRecognizer. The JSON binding (tasks 5, 6 and 8) is one commit, because the removed serializer context covered plan and mapping file together. In a new git worktree the commit hook fails until .husky/_ is copied. The size check was run with the measured sizes and a stand-in for docker, because a pull request run does not exist yet.
- **Cost:** 357k tokens, 67 min

### Code Reviewer

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 1 Blocker, 1 Major, 3 Minor
- **Artifacts Produced:** docs/features/170-reduce-binary-size/code-review.md
- **Problems Encountered:** None
- **Cost:** 229949 tokens, 242s

### Developer (round 2)

- **Date:** 2026-12-12
- **Summary:** Rework after code review. Blocker: architecture.md section 4.1 points to ADR-013 again and the ADR-011 row is in section 9. Major: the missing check results follow below. Minors: TextPatternParser.cs split into two files (256 and 79 lines), the nine Bitbucket patterns have doc comments, and the standalone work log commit is merged into this rework commit. Checks on the final source state: Release build 0 warnings, 0 errors; dotnet format --verify-no-changes clean; full suite 3,699 passed, 0 failed, 0 skipped; Docker tests: ran, 20 passed; coverage without the Docker category, as in CI: line 95.41% (threshold 84.48%), branch 86.75% (threshold 72.80%), CoverageEnforcer passed; markdownlint-cli2 0 errors in 38 files (all changed artifacts and examples, uat-plan.md, the other documents of this work item, ADR-015), and no finding in the other changed global docs that main does not have. Size after the split: 5,470,688 bytes uncompressed (limit 5,500,000) and 1,893,844 with LZMA (limit 2,000,000). Old and new binaries agree in 17,940 runs, 0 differences. Artifacts and uat-plan.md regenerated; only the commit in their header changed. Docs updated: architecture.md, ADR-011, measurements.md. Skipped: features.md, report-style-guide.md, README.md, testing-strategy.md (no behaviour change).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Services/TextPatternParser.cs, src/Oocx.TfPlan2Md/MarkdownGeneration/Services/TextPatternParser.Characters.cs, src/Oocx.TfPlan2Md/RenderTargets/Bitbucket/BitbucketMarkdownPostProcessor.cs, docs/architecture.md, docs/adr-011-upx-binary-compression.md, docs/features/170-reduce-binary-size/measurements.md, docs/features/170-reduce-binary-size/uat-plan.md, artifacts/, examples/
- **Problems Encountered:** The local image tfplan2md-test:latest was one day old: scripts/prepare-test-image.sh, which run-docker-tests.sh calls, keeps an existing image without --force. The Docker result in the first Developer entry therefore tested a binary from before this feature. The image was rebuilt with --force before the run above. The scripts are left for the Maintainer. The sizes of the release platforms and of the ARM64 image are from the workflow run before the split and were not measured again; the split adds 64 bytes on linux-musl-x64. 29,312 bytes are left below the uncompressed limit. The changed global docs have 246 older markdownlint findings (248 on main), which CI does not check.
- **Cost:** 138k tokens, 19 min

### Code Reviewer (round 2)

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 
- **Artifacts Produced:** docs/features/170-reduce-binary-size/code-review.md
- **Problems Encountered:** None
- **Cost:** 177478 tokens, 137s

### UAT Tester

- **Date:** 2026-12-12
- **Summary:** Created GitHub PR 141 and Azure DevOps PR 126 with output-only plan and comprehensive demo; awaiting Maintainer decision
- **Artifacts Produced:** docs/features/170-reduce-binary-size/uat-report.md
- **Problems Encountered:** None
- **Cost:** 46k tokens, 1 min

### Release Manager

- **Date:** 2026-12-12
- **Summary:** Retired UAT PRs, wrote release notes, workflow-gate all passed, created PR 721. PR Validation run 49028124212 first failed in Build and test, then passed after one re-run of the failed job; the native ARM64 image size check and its new 1,760,000 byte limit passed on the first attempt.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/release-notes.md, PR 721
- **Problems Encountered:** Run 49028124212, job Build and test: 6 tests in PlanWithoutResourceChangesTests (Run_PlanWithOneSection_EqualsPlanWithEmptyList x3, Run_PlanFileWithoutResourceChanges_EqualsPlanWithEmptyList x3) failed with TimeoutException after 10 s (assembly-wide Timeout(10_000)). Each of these tests starts four sequential 'dotnet tfplan2md.dll' processes via CliProcess, so they are fragile on a loaded runner. Re-run of the failed job passed; cause not fixed. Follow-up for the Developer: raise the timeout for these tests or run fewer processes per test.
- **Cost:** 91k tokens, 21 min

### Developer (round 3)

- **Date:** 2026-12-12
- **Summary:** Rework after PR Validation failures (runs 49028124212 and 49029414290): tests that start CLI processes exceeded the 10 s assembly timeout. Only test code and docs/testing-strategy.md changed, so the recorded binary sizes, artifacts and UAT output stay valid. Cause: up to 32 tests at once each started up to 4 processes in sequence, while long synchronous tests occupied the thread pool that reads the process output. Reproduced with the CI test command and taskset, before the fix: 12 failures on 4 cores (39 s), 3 on 2 cores (48 s). Fix: comparisons of two reports run the command in the test process (InProcessCli); every remaining CliProcess test starts one process; CliProcessLimit runs one such test per core; these tests have a 60 s timeout, which also kills a hanging process. Started processes per suite run: 377 instead of 506. JsonCompatibilityTests and CliComprehensiveDemoSnapshotTests had the same weakness and got the same fix. After the fix: 4 of 4 runs passed on 2 cores (43 to 44 s) and 4 of 4 on 4 cores (35 to 37 s). Coverage kept: missing, null and empty list, each from file (all plans) and from standard input (no-change plan); not-a-plan error from file (12 inputs) and from standard input (2 inputs). Release build 0 warnings; dotnet format clean; full suite 3,704 passed, 0 failed, 0 skipped. Docker tests: ran, 20 passed. Docs updated: testing-strategy.md. Other global docs skipped: no behaviour change.
- **Artifacts Produced:** src/tests/Oocx.TfPlan2Md.TUnit/CLI/InProcessCli.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/CliProcessLimit.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/CliProcess.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/PlanWithoutResourceChangesTests.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/CliComprehensiveDemoSnapshotTests.cs, src/tests/Oocx.TfPlan2Md.TUnit/Parsing/JsonCompatibilityTests.cs, docs/testing-strategy.md
- **Problems Encountered:** Fewer processes alone were not enough: with the limiter, one process test still took 18.6 s on 2 cores because the thread pool was occupied, so the longer timeout is needed as well. Standard input is no longer run for every plan, because it only replaces the source of the text. The existing tests that render all test data plans run synchronously for up to 13 s on 2 cores; they cause the thread pool shortage and were not changed. design.md still lists the comparisons of plans without a list as CLI process tests; they now run in the test process. The first attempt to append this entry used a wrong role name and failed, so the entry is in a separate commit after the fix.
- **Cost:** 125k tokens, 30 min

### Code Reviewer (round 3)

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 1 Blocker, 1 Minor
- **Artifacts Produced:** docs/features/170-reduce-binary-size/code-review.md
- **Problems Encountered:** None
- **Cost:** 149753 tokens, 210s

### Developer (round 4)

- **Date:** 2026-12-12
- **Summary:** Fourth attempt, explicitly granted by the Maintainer after the stop at three reworks (block cleared by the Maintainer). Rework of code review round 3; only test code and docs/testing-strategy.md changed, so the recorded sizes, artifacts and UAT approval stay valid. Blocker: InProcessCli now renders for GitHub (InProcessCli.ReportOptions), so it no longer writes the ##vso line; tests that compare with a process pass the same options to it. Red-green: InProcessCliTests captures output and error of the whole process and runs alone; it failed with the ##vso line before the fix and passes after it. Minor: CliProcess ignores InvalidOperationException and Win32Exception when it kills a process after a timeout, and writing standard input can be cancelled. Other shared state checked: (1) console error: a temporary test ran all inputs with a recorded equivalent and the plans without a list in the test process; nothing was written to output or error. (2) Standard input: not read, a file is always passed. (3) Current directory: in-process runs get absolute paths, and the tests that change it are [NotInParallel] and did not overlap. (4) Environment variables: the production code reads none. (5) Static state: only an atomic token counter and a [ThreadStatic] buffer, and every run has its own thread; the rest is read-only. Rules added to testing-strategy.md. Timing with the CI command and coverage on 2 cores: 4 of 4 runs passed in 43 to 44 s, as before; 4 cores without coverage: 1 of 1 passed in 19 s. Release build 0 warnings; dotnet format clean; full suite 3,705 passed, 0 failed, 0 skipped; coverage 95.41% line, 86.75% branch, CoverageEnforcer passed. Docker tests: ran, 20 passed. Other global docs skipped: no behaviour change.
- **Artifacts Produced:** src/tests/Oocx.TfPlan2Md.TUnit/CLI/InProcessCli.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/InProcessCliTests.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/CliProcess.cs, src/tests/Oocx.TfPlan2Md.TUnit/CLI/PlanWithoutResourceChangesTests.cs, src/tests/Oocx.TfPlan2Md.TUnit/Parsing/JsonCompatibilityTests.cs, docs/testing-strategy.md
- **Problems Encountered:** The test reports show that the race did not occur with the current TUnit 1.9.26: it starts the NotInParallel(CLI) tests only after all unconstrained tests ended (0 overlaps in 4 runs). That order is not something the tests should rely on, so the fix is still useful. The kill guard has no test, because the race between timeout and process exit cannot be produced reliably. The report comparisons no longer use the default render target; parsing runs before the target matters, and other tests cover the default. PrincipalMapperTests captures Console.Error without NotInParallel(CLI); it existed before, does not affect in-process runs, and was not changed. markdownlint reports 28 errors in testing-strategy.md, all present before this change.
- **Cost:** 128k tokens, 11 min

### Code Reviewer (round 4)

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 
- **Artifacts Produced:** docs/features/170-reduce-binary-size/code-review.md
- **Problems Encountered:** None
- **Cost:** 121367 tokens, 95s

### UAT Tester (round 2)

- **Date:** 2026-12-12
- **Summary:** Second pass after test-only rework: no UAT PRs created. src/Oocx.TfPlan2Md and src/tools unchanged since 960ad9b0; artifacts/examples differ only in the version/commit/date footer line (31 files, 1 line each). Maintainer approval of 2026-12-12 (PR 141, PR 126) carries over to HEAD.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/uat-report.md
- **Problems Encountered:** None
- **Cost:** 38k tokens, 1 min

### Release Manager (round 2)

- **Date:** 2026-12-13
- **Summary:** Second pass after the test timeout rework (Developer rounds 3 and 4), code review round 4 approved and the UAT approval carried over (output unchanged). Committed the pending state and work-protocol, pushed once, waited for PR Validation (run 49035112633) green on the final head 2cd27f70, merged PR 721 by rebase on Maintainer authorisation. Release v1.54.2 (Release run 49036525605) succeeded in all jobs, including the first real LZMA pack and verify-release-binary.sh. Verified: all six platform assets present (linux-x64 1,854,877 bytes against 3,585,551 in 1.54.1), Docker image 1.54.2 is 1.9 MB against 2.99 MB, downloaded linux-x64 binary passes its checksum and reports 1.54.2. Release notes and PR description checked against the Decisions in specification.md: no contradiction; the four oldest open_questions in state.json are superseded by it.
- **Artifacts Produced:** PR 721, release v1.54.2
- **Problems Encountered:** Correction to the first Release Manager entry: the re-run of run 49028124212 that passed did not solve the problem. The next run (49029414290) failed again with the same 10 s TimeoutException in the CLI process tests. The cause was fixed by the Developer (round 3: fewer processes per test, one CliProcess test per core, 60 s timeout; round 4: InProcessCli renders for GitHub). The re-run only hid a flake. No failures in the final PR Validation run or in the release workflow.
- **Cost:** 68k tokens, 26 min

### Retrospective

- **Date:** 2026-12-13
- **Summary:** Retrospective for 170: size goals met; friction came from a flake mistaken for a fix, a stale Docker test image, re-scheduled UAT, hand-written log entries and unresolved open_questions. 7 improvements proposed with files and checks.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/retrospective.md
- **Problems Encountered:** None
