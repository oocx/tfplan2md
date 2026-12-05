# Tasks: CI Speed and 160 Follow-ups

Source: the Maintainer's request, the open follow-ups in
[160's tasks](../160-review-and-cost-fixes/tasks.md), and measured PR Validation runs.

## Part 1: Follow-ups from 160

| Priority | Task | Status | Rationale |
|---|---|---|---|
| Medium | New `scripts/review-report.sh` renders `code-review.md`, prints the verdict and cost, and records the Code Reviewer entry. `code-review.sh` and `codex-review.sh` both call it. | ✅ Done | The two scripts had copies of the same rendering. `code-review.sh` drops from 390 to 297 lines, under the 300-line guideline. `codex-review.sh` drops from 189 to 104. A stub `codex` test covers the codex path end to end. |
| Medium | `review-report.sh` normalises reviewer prose: blank lines around lists, headings and fences, one list marker, headings demoted to level 4, no trailing spaces. Multi-line finding details are indented so they stay inside their list item. | ✅ Done | 160's reports failed MD032. `test-review-tooling.sh` renders a deliberately messy result and runs markdownlint-cli2 0.20.0 on it. With the normaliser disabled, that test and the heading test fail. |
| Low | New `scripts/review-diff.sh` caps the diff embedded in the review prompt at `REVIEW_DIFF_MAX_BYTES` (400 KB by default). Whole files are added while they fit, and the files left out are listed with the `git diff` command that shows them. | ✅ Done | Tested with a 3 KB cap: the oversized file is listed and the small file is still embedded. A diff under the cap is unchanged. |
| Medium | `workflow-gate.sh release-notes`, part of `all`, fails when the work item has no `release-notes.md`. The Release Manager's pre-flight list names it. | ✅ Done | 160 lost a CI round because the gate passed without the file. Two new cases in `test-workflow-driver.sh`. |
| Low | PR Validation runs the release notes guardrail for every PR, not only when .NET code changed. | ✅ Done | The gate now requires the file for every work item, so CI checks the same rule. The check passes when no work item changed. |
| Low | The workflow-tooling path list is now `workflow_tooling_paths` in `.agents/workflow.json`. `workflow-gate.sh preflight` and PR Validation both read it. | ✅ Done | The regex was copied in two places and both copies needed the new `review-` scripts. |
| Low | The `gemini` CLI branch of `code-review.sh` has never been run. | ⏸️ Deferred | It cannot be checked here. No `gemini` CLI is installed. Installing it to read its `--help` was refused by the session's permission policy, and a real run needs a Google login. `agy` is the Gemini path that runs and is tested (the self-test passed on this branch). Revisit when a machine has `gemini` installed: `code-review.sh --print-command --reviewer gemini` shows the argv to check. |
| Low | `Lint_AllTestPlans_PassAllRules` hits its 2-minute timeout. | ➡️ Handed off | C# test code. It goes to the Developer-owned feature item that follows this one. Reproduced on this branch: the test timed out at 2:00 locally. |
| Low | `update-test-snapshots.sh` should discover snapshot test classes instead of listing 11. | ➡️ Handed off | C# test discovery. It goes to the same Developer-owned feature item. |
| Low | arc42 installer warning (`152-skill-frontmatter`). | ⏸️ Deferred | Still not reproduced, and not part of this request. |

## Part 2: PR Validation Speed

### Before

Five recent full runs (158, 159 and 160). The `Validate PR` job was the critical
path. It ran every check in sequence on one runner.

| Run | Validate PR | Native ARM64 job |
|---|---|---|
| 46987930192 (158) | 524 s | 262 s |
| 46989509244 (158) | 564 s | 268 s |
| 47413213519 (159) | 626 s | 154 s |
| 47416420381 (159) | 691 s | 341 s |
| 47519635117 (160) | 627 s | 180 s |

Average step times inside `Validate PR`:

| Step | Time |
|---|---|
| Restore | 30 s |
| Check formatting | 96 s |
| Build | 92 s |
| Prepare Docker test image (`dotnet publish` 59 s, `upx --ultra-brute` 81 s) | 151 s |
| Build ARM64 image under QEMU | 55 s |
| Smoke test both containers | 12 s |
| Test | 82 s |
| Everything else (setup, coverage, demo, scans) | about 60 s |

### Changes

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | Split `Validate PR` into parallel jobs: `changes`, `checks`, `website`, `format`, `test-image`, `container-smoke`, `docker-tests`, `build-test`, and the native ARM64 job. | ✅ Done | The checks do not depend on each other. Formatting, the image build and the test run were about 5.5 minutes in sequence. The repository is public, so the extra runners cost nothing. |
| High | `test-image` builds the AMD64 image once and shares it as an artifact. `container-smoke` and `docker-tests` load it. | ✅ Done | No duplicate image build. `docker-tests` fails if the image is missing, because the Docker tests pass silently without it. |
| High | `build-test` runs `--treenode-filter "/**[Category!=Docker]"`. `docker-tests` runs `Category=Docker` (the container tests and the markdownlint tests). | ✅ Done | Every test still runs. The test job no longer waits for the image build. Coverage is measured the way `coverage-data.yml` already measures it on `main`. |
| Medium | Shared composite action `.github/actions/dotnet-restore` with the NuGet package cache (`setup-dotnet` `cache: true`, keyed on `packages.lock.json`). | ✅ Done | Three jobs set up .NET. One definition keeps them in step. The cache cuts the restore time. |
| Low | `dotnet test`, the coverage enforcer and the demo report use `--no-build` with the Release build. | ✅ Done | They rebuilt, or built Debug, after the solution was already built. |
| Low | A change to `pr-validation.yml` or `.github/actions/` runs the full validation. A change to `.gitignore` alone does not. | ✅ Done | A CI change is now proven by its own PR run. `.gitignore` cannot change a fresh checkout, but it made 160 run the full .NET validation. |
| — | Not changed: `upx --ultra-brute` (81 s) and the native ARM64 AOT build. | ⏸️ Not done | A lighter UPX setting in CI would test a different binary from the one shipped, which reduces what is validated. Docker layer caching would not help either, because `COPY . .` comes before the publish. Any code change invalidates the layers that matter. |

### Expected After

The critical path becomes `test-image` (about 3 min) followed by `docker-tests` (about
2.5 min). `build-test` takes about 4 min and runs alongside. Expected wall time: **about
5.5 to 6 minutes**, down from 9 to 12.

Measured on this item's PR run (47524496740, PR 702). The first run (47523818133)
failed only because `docker-tests` lacked `pull-requests: write` for the test result
comment (403). The tests passed. Fixed in a follow-up commit.

| Job | Time |
|---|---|
| Detect changes | 7 s |
| Guardrails and workflow checks | 27 s |
| Check formatting | 145 s |
| Build Docker test image (critical path, step 1) | 153 s |
| Build and test | 215 s |
| Smoke test AMD64 and ARM64 containers | 100 s |
| Docker integration tests (critical path, step 2) | 175 s |
| Native ARM64 AOT container | 311 s |
| **Total wall time** | **342 s (5 min 42 s)** |

Result: 342 s against 524 to 691 s before (average about 606 s), roughly 44% faster, in
line with the expected 5.5 to 6 minutes. The critical path is `test-image` followed by
`docker-tests`, as predicted. The native ARM64 job (311 s, was 154 to 341 s) is now
close to the critical path. In `build-test`, restore took 55 s, build 96 s and test 18 s.

Coverage matches the previous figures exactly: 90.46% line (threshold 84.48%) and
83.45% branch (threshold 72.80%).

| Task | Status | Rationale |
|---|---|---|
| Record the measured "after" from this item's PR run. | ✅ Done | See the table above. |

## Part 3: .NET 11 Wording

| Priority | Task | Status | Rationale |
|---|---|---|---|
| Low | `run-dotnet-tests`, `agent-runtime`, `generate-release-screenshots` (`bin/Debug/net11.0`), `scripts/test-with-timeout.sh` and `AGENTS.md` (.NET 11 / C# 15) now say .NET 11. `.claude/` regenerated. | ✅ Done | The SDK and every project target .NET 11. The `env-paths.sh` comment about `/usr/bin/dotnet 10` is kept, because it describes a real older install. |
| Low | `.NET 10` in `src/`, `README.md`, `docs/` (for example `docs/testing-strategy.md`) and the website. | ➡️ Handed off | Owned by the Developer-owned feature item that follows this one. |
