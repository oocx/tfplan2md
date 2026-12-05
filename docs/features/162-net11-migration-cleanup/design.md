# Design: .NET 11 Migration Cleanup

Specification: [specification.md](specification.md). Rendered output, templates and
snapshots do not change. No ADR: every decision below stays inside build, test tooling
and docs, and none sets a rule for other features.

## Architecture & Trade-offs

### D1. Analyzer package: pin `Microsoft.CodeAnalysis.NetAnalyzers` 11.0.100

| Option | Pros | Cons |
|---|---|---|
| **A. Bump the pinned package to 11.0.100** (chosen) | Same analyzer version on every machine and in CI, whatever SDK feature band `rollForward: latestFeature` picks. Matches the spec's success criterion. | One more version to bump at the next upgrade. |
| B. Remove the package and use the analyzers bundled with the SDK | One dependency less. | The rule set would change with the installed SDK feature band, so two machines could disagree on warnings under `TreatWarningsAsErrors`. The spec requires 11.x in `Directory.Build.props` and the lock files. |

Regenerate all seven `packages.lock.json` files with
`dotnet restore src/tfplan2md.slnx --force-evaluate`. `AnalysisLevel` stays
`latest-recommended`, which now means the 11.0 rule set, so new diagnostics may appear.
Fix them in code. A suppression needs a written reason in the `.editorconfig` entry or
`#pragma` comment. `JsonEmbedGenerator` (netstandard2.0) gets the same package from
`Directory.Build.props`. Analyzers run in the compiler, not on the target framework, so
that works.

### D2. Local tools

| Tool | Decision | Reason |
|---|---|---|
| `dotnet-reportgenerator-globaltool` | 5.5.1 → **5.6.2** | 5.6.2 ships `net11.0`. The PR Validation call (`-reports`, `-targetdir`, `-reporttypes:Html`) uses only long-stable arguments. |
| `dotnet-coverage` | **Remove** | Nothing in `.github/`, `scripts/` or the docs calls it, and no version ships `net11.0`. |
| `husky` | Keep 0.8.0 with `rollForward: true`, listed as an exception | No release targets `net11.0`. Replacing the hook runner is out of scope (approved assumption). |

`docs/development.md` gets a short "Local tools that roll forward" table (format from the
spec's User Experience section) with the Husky row, placed next to the existing
`dotnet tool restore` / Husky setup text.

### D3. `Lint_AllTestPlans_PassAllRules`: lint all plans in one container

Today the test renders 112 plans and starts one `docker run` per plan in sequence, about
1 s each. That alone hits the 120 s class timeout and the wrapper's 120 s default.

| Option | Pros | Cons |
|---|---|---|
| **A. Batch: write every rendered report to a temp directory, mount it read-only, run `markdownlint-cli2` once** (chosen) | One container start: a few seconds instead of about 2 min. Fixed cost, whatever the number of plans. Per-file results come back in one output. | Needs a bind mount, the matching file permissions and a multi-file output parser. |
| B. Keep one container per plan, run them in parallel (bounded) | Small code change. Keeps the stdin path. | Still 112 container starts, competing for CPU with TUnit's own parallel tests on a 2–4 core runner. The wall time depends on the machine, and it can drift past the budget again as plans are added. |
| C. Turn the test into a data-driven test, one case per plan | Each failing plan shows up as its own test. | Same 112 container starts as B, with TUnit's parallelism unbounded. Changes the test's identity and the count in the CI "Verify Docker tests ran" step. |
| D. Longer timeout, or run in CI only | Trivial. | Fails the spec's criterion that the full suite completes in 120 s locally with Docker available. |
| E. Batch, but pipe a tar archive on stdin and unpack it inside the container | No bind mount, no permission issue. | Overrides the image's entrypoint and relies on `sh` and `tar` inside a third-party image. That is more fragile than a mount. |

A wins on the measured constraint (wall time) with one clear risk, permissions, which the
design handles explicitly. This is not a close call, so `arch_contested` is `false`.

**Shape of the change (all in `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/`):**

- `MarkdownLintFixture` gains one method, `LintFilesAsync(IReadOnlyDictionary<string, string> markdownByFileName)`,
  which returns a `MarkdownLintBatchResult`: the exit code, the raw output, the
  violations grouped by file name, and the linted-file count that markdownlint reports.
  - It creates a temp directory (`Directory.CreateTempSubdirectory`). On non-Windows it
    sets the mode to `0755` with `File.SetUnixFileMode`, because the default `0700` makes
    the files unreadable to the container's `node` user when the host UID differs (as on
    the GitHub runner). It writes one `<name>.md` per entry and deletes the directory in
    a `finally` block.
  - It runs `docker run --rm -v <dir>:/workdir:ro <image> "*.md"`. Same image constant
    as today. No config file is mounted, which matches today's stdin path (none found
    there either).
- **One parser for both paths.** `ParseViolations` becomes `internal static` and accepts
  `<file>:<line>[:<column>] [error |warning ]<RULE>/<names> <message>`, with `stdin`
  as the file name for the existing single-input `LintAsync`. Each
  `MarkdownLintViolation` gains a `File` value. The fixture parses stdout **and** stderr,
  because markdownlint-cli2 writes results to stderr. The Developer confirms the exact
  format and stream with a deliberately broken input against `v0.20.0` before writing
  the regex. Do not keep two parsers.
- A second `internal static` helper reads the `Linting: N file(s)` line.
- `Lint_AllTestPlans_PassAllRules` keeps its plan selection exactly as it is (every
  `TestData/*.json` except `demo-principals.json` that contains `"resource_changes"`) and
  its per-plan render exception handling. It renders every plan first, then makes one
  `LintFilesAsync` call with keys `<plan-file-name-without-extension>.md`. The failure
  message keeps today's form, `<plan>.json: N violations` followed by the first 5
  violations, mapped back from the `.md` key.
- **Guard against a silent pass.** The test fails, and prints the raw output, when the
  linted-file count differs from the number of files submitted (an empty or unreadable
  mount lints 0 files and exits 0), or when the exit code is non-zero but no violation
  could be parsed.
- The other five lint tests keep using `LintAsync` (stdin). Six containers do not matter
  for the time budget.
- The `[Category("Docker")]` and class `[Timeout(120_000)]` attributes stay, so the
  `docker-tests` CI job (`--treenode-filter "/**[Category=Docker]"`) still runs the test
  without any workflow change.

### D4. `scripts/update-test-snapshots.sh`: discover classes, derive the output path

| Option | Pros | Cons |
|---|---|---|
| **A. Discover classes by searching the test sources for `SnapshotTestAssertions.AssertMatchesSnapshot(` and taking the `class` names declared in those files** (chosen) | Matches the spec ("from the test code"). Fast: only snapshot classes run. No attribute to remember. Finds 12 classes today, including the 2 the old list missed (`InlineRelevantAttributeSnapshotTests`, `RoleAssignmentConditionSnapshotTests`). | Misses a class that writes snapshots only through a helper defined in another class. That class's snapshots are caught by the "no test writes these" warning, not lost. |
| B. Mark snapshot classes with `[Category("Snapshot")]` and filter on it | Exact. | A new class without the attribute fails the same way the hard-coded list did. The spec wants no edit when a class is added. |
| C. Run the whole non-Docker suite and collect whatever snapshots appear | No discovery at all. Catches indirect writers. | Runs about ten times more tests, twice. An unrelated failing test blocks the script with a misleading snapshot error. |

`SA1649` (file name must match type name) is suppressed in the test project, so read the
class names from the file contents, not the file names. Use
`grep -oE '\bclass [A-Za-z_][A-Za-z0-9_]*'`, unique and sorted. Plain `grep` only:
`ast-grep` is a dev-machine tool, and the script must not depend on it.

**Script flow:**

1. `cd src` (keeps the Microsoft.Testing.Platform runner from `src/global.json`).
2. Discover the classes. If none are found: `[ERROR]`, exit 1. Otherwise
   `[INFO] Found <n> snapshot test classes`.
3. Derive the output directory with no hard-coded framework:
   `dotnet msbuild <test csproj> -getProperty:TargetDir` (Debug), then append
   `TestData/Snapshots`. The Developer confirms that it prints `.../bin/Debug/net11.0/`.
4. Delete `*.md` in the source snapshot directory **and** in the build-output snapshot
   directory. Today the script relies on MSBuild's incremental clean to drop stale
   output copies. Deleting them explicitly removes that hidden dependency.
5. `dotnet build` the test project once. A build failure stops the script with its own
   error, instead of being swallowed by `|| true`.
6. Run each class with `--no-build --treenode-filter "/*/*/<Class>/*"`, ignoring the
   expected failures.
7. Count the `*.md` files in the output snapshot directory. If there are 0:
   `[ERROR] No snapshots were regenerated - check the test build output path`, then
   restore the tracked snapshots from git so the tree is not left empty, and exit 1.
   Otherwise `[INFO] Regenerated <m> snapshot files`, and copy them to the source.
8. `git ls-files --deleted` under the snapshot directory gives the tracked snapshots
   that no test wrote: `[WARN] No test writes these tracked snapshots:` plus the list,
   then restore them from git. This is the existing restore, now with the new message.
9. Verification pass: run each class again with `--no-build`. Exit code 0 passes. Exit
   code 8 (TUnit "zero tests ran", for a non-test class declared in a discovered file)
   is a `[WARN]`, not a failure. Any other code fails, as today.

## Test Plan

TUnit naming: `MethodName_Scenario_ExpectedResult`. "Check" rows are commands the
Developer runs and records in the work protocol. They cover criteria about the build,
tools, docs and shell behaviour, which a TUnit test cannot reach without testing the
environment.

### Coverage matrix

| # | Success criterion | Verification | Type |
|---|---|---|---|
| SC1 | NetAnalyzers 11.x in `Directory.Build.props` and all lock files | `git grep -n 'Microsoft.CodeAnalysis.NetAnalyzers' -A2 -- src` shows only 11.x. `git grep -n '"10.0.101"' -- src` returns nothing. | Check |
| SC2 | Release build, zero warnings, reasoned suppressions | `dotnet build src/tfplan2md.slnx --configuration Release` → `0 Warning(s)`. Review every new suppression in the diff for a reason. | Check + review |
| SC3 | Every tool ships `net11.0` or is a listed exception | Inspect `~/.nuget/packages/<tool>/<ver>/tools/` after `dotnet tool restore`: reportgenerator has `net11.0`. Husky appears in the `docs/development.md` table. | Check |
| SC4 | `dotnet-coverage` gone, nothing breaks | `git grep -n dotnet-coverage -- . ':!docs/features' ':!docs/workflow' ':!docs/issues' ':!CHANGELOG.md'` is empty. PR Validation passes (SC6). | Check + CI |
| SC5 | .NET-11-only container: restore, tools start, commit-msg hook works | See "Tool check in a .NET 11-only container" below. | Check |
| SC6 | PR Validation passes, including `reportgenerator` | The CI run on the PR (Release Manager confirms). | CI |
| SC7 | `src/build-meziantou-baseline.txt` gone | `test ! -e src/build-meziantou-baseline.txt` | Check |
| SC8 | Residue search returns only the allowed hits | Run the exact `git grep` from the spec. Expected hits only: `run-dotnet-tests` skill (both copies), the ADR-003 row in the `docs/architecture.md` ADR index, three `website/src/_data/` files. | Check |
| SC9 | Full suite completes in 120 s with Docker and the lint image | `time scripts/test-with-timeout.sh` with no `--timeout-seconds`, Docker running, image pulled. Record the wall time. | Check |
| SC10 | Same plan set, and a failure names the plan and its violations | `Lint_AllTestPlans_PassAllRules_LintedFileCount_EqualsSelectedPlanCount` (the assertion inside the test), `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly`, `ParseViolations_MultiFileOutput_AttributesEachViolationToItsFile`. Developer records the selected count on `main` and on the branch (expect 112). | TUnit (Docker + unit) + check |
| SC11 | `docker-tests` job still runs the test and passes | CI `docker-tests` TRX lists `Lint_AllTestPlans_PassAllRules` as Passed. | CI |
| SC12 | Script has no hard-coded class list or framework | `UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework` | TUnit (unit) |
| SC13 | Clean-tree run leaves `src/` clean and reports every snapshot | Run the script on a clean tree. `git status --porcelain -- src` is empty. The output shows `Found 12`, `Regenerated <m>`, and a `[WARN]` list only for snapshots no class writes. | Check |
| SC14 | A new class is picked up without a script edit | Add a throwaway `ThrowawaySnapshotTests` that calls `AssertMatchesSnapshot("throwaway.md", ...)`, run the script, see `throwaway.md` regenerated and `Found 13`. Delete the class and the snapshot, and do not commit them. | Check |
| SC15 | Nothing regenerated → non-zero exit with an error | Temporarily point the derived path at a wrong directory (for example, an env override used only for this check, or a local edit), run, see exit 1 and the `[ERROR]` line, and confirm `git status` is clean afterwards. Revert. | Check |
| SC16 | No snapshot or rendered output change | `git diff --stat main -- src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/` is empty. The full suite is green. | Check + TUnit (existing snapshot tests) |

### New automated tests

| Test | Class | Category | Asserts |
|---|---|---|---|
| `ParseViolations_SingleStdinLine_ReturnsLineRuleAndMessage` | `MarkdownLintFixtureParsingTests` (new, non-Docker) | none | `stdin` file, line, rule ID, rule name and message parsed from the real v0.20.0 line format (with column and severity if present). Keeps today's `LintAsync` behaviour. |
| `ParseViolations_MultiFileOutput_AttributesEachViolationToItsFile` | same | none | Two files' lines → violations keyed under the right file name. Summary and info lines are ignored. |
| `ParseViolations_NoViolationLines_ReturnsEmpty` | same | none | Only header and summary lines → empty. |
| `ParseLintedFileCount_SummaryOutput_ReturnsCount` | same | none | `Linting: 112 file(s)` → 112. Missing line → `null`/`-1` (the caller then fails with the raw output). |
| `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly` | `MarkdownLintIntegrationTests` | Docker | One clean file and one with two consecutive blank lines (MD012) → the result has a violation for the broken file only, and the linted count is 2. Covers the mount, the permissions and the parsing end to end. |
| `Lint_AllTestPlans_PassAllRules` (changed) | `MarkdownLintIntegrationTests` | Docker | As today, plus: linted-file count equals the number submitted. A non-zero exit with no parsed violation fails with the raw output. |
| `UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework` | `UpdateTestSnapshotsScriptTests` (new, non-Docker) | none | Reads `scripts/update-test-snapshots.sh` from the repo root (same root lookup as `StyleGuideComplianceTests`). No `net[0-9]+\.[0-9]` match, no `SNAPSHOT_TEST_CLASSES` array, and it contains `SnapshotTestAssertions.AssertMatchesSnapshot` (the discovery pattern). This guards the "next upgrade breaks it silently" goal. |

Unit test sample output for the parser comes from a real `v0.20.0` run captured by the
Developer (see D3), stored inline in the test as a string constant.

### Edge and error cases

- **Empty or unreadable mount** (permissions, wrong path): `Linting: 0 file(s)`, exit 0.
  Caught by the count assertion.
- **Non-zero exit, nothing parsed** (format drift in a future image): the test fails
  with the raw stdout and stderr instead of "0 violations".
- **Plan render throws**: unchanged behaviour. Exceptions whose message contains
  "parse"/"format" are skipped, others are reported. The plan is not added to the batch.
- **Docker absent or image not ready**: the test returns early, as today.
- **Windows host**: skip `SetUnixFileMode` (`OperatingSystem.IsWindows()`), and pass the
  mount path as Docker Desktop expects it. Local-only, not in CI.
- **Temp directory cleanup** runs in `finally` even when Docker fails.
- **Script, discovered file declares a non-test class**: the verification pass treats
  TUnit exit code 8 as a warning (D4 step 9).
- **Script, build failure**: stops at step 5 with the build's own exit code. Snapshots
  are restored from git before exiting, so the tree is not left empty.
- **Script, indirect snapshot writer**: named in the `[WARN]` list, restored, not lost.

### Tool check in a .NET 11-only container (SC5)

Run from the repo root on the branch. `git archive` avoids root-owned files in the
working tree.

```bash
git archive HEAD | docker run --rm -i mcr.microsoft.com/dotnet/sdk:11.0 bash -c '
  set -e; mkdir /r && cd /r && tar x
  dotnet --list-runtimes                      # only 11.x entries
  dotnet tool restore
  dotnet husky --version
  dotnet reportgenerator -help | head -3
  git init -q . && dotnet husky install
  printf "bad message\n" > /tmp/m1; ! .husky/commit-msg /tmp/m1
  printf "docs: good message\n" > /tmp/m2; .husky/commit-msg /tmp/m2
  echo ALL-OK'
```

Record the output (or a summary of it, ending with `ALL-OK`) in the work protocol.

## UAT Plan

**N/A.** No rendered output changes (SC16), and with the website strings split out, the
expected diff matches no `uat_trigger_paths` entry.

**If the path rule fires anyway**, because fixing a new NetAnalyzers diagnostic touches
`src/Oocx.TfPlan2Md/MarkdownGeneration/`, `RenderTargets/`, `Providers/` or
`Platforms/`, the Developer writes a minimal `uat-plan.json`:

- **Plan:** `examples/comprehensive-demo/plan.json` (the comprehensive demo covers every
  renderer the analyzers could touch), rendered for GitHub and Azure DevOps.
- **Resources and attributes:** every resource type that the touched files format.
  List them in `uat-plan.md` by file, for example `azurerm_role_assignment` when
  `Providers/AzureRM/` changes.
- **Validation focus:** the output is byte-identical to `main` (show this with
  `git diff` of the regenerated demo artifacts), and it renders the same as before on
  both platforms.

## Ordered Tasks

Commit types follow the no-release assumption: `build`, `test`, `docs`, `chore`. Never
`feat` or `fix`.

- [x] **Task 1: Bump NetAnalyzers to 11.0.100** (High, deps: none). Update
  `src/Directory.Build.props`, regenerate the seven lock files with `--force-evaluate`,
  and build Release. Fix every new diagnostic in code. Any suppression gets a written
  reason. If a fix lands in a rendering path, note that the UAT path rule will fire
  (see UAT Plan). Covers SC1, SC2. Commit `build:`.
- [x] **Task 2: Update local tools** (High, deps: none). In `dotnet-tools.json`, set
  reportgenerator to 5.6.2 and remove `dotnet-coverage`. Add the "Local tools that roll
  forward" table with the Husky row to `docs/development.md`. Run `dotnet tool restore`
  and the PR Validation `reportgenerator` command locally against any cobertura file.
  Covers SC3, SC4, SC6 (local part). Commit `build:`.
- [x] **Task 3: Delete the stale build log** (Low, deps: none). Run
  `git rm src/build-meziantou-baseline.txt`. Covers SC7. Commit `chore:`.
- [x] **Task 4: Migrate the current docs and the source comment** (Medium, deps: Task 2,
  which also edits `docs/development.md`). Files: `README.md` (3 hits), `docs/spec.md`,
  `docs/architecture.md`, `docs/features.md`, `docs/development.md`,
  `docs/testing-strategy.md`, `docs/release-notes-template.md`,
  `docs/test-framework-reliability.md`, and the comment in `StyleGuideComplianceTests.cs`.
  Notes:
  - .NET 11 is an STS release. Do not carry over "Latest LTS" in
    `docs/architecture.md`; describe it as the current release.
  - Update the "what's new" links to the .NET 11 and C# 15 pages.
  - `docs/architecture.md` line ~155 ("Modern C# 13 patterns" in the key-decisions
    table) is the doc's own statement and must change. Only the ADR-index row quoting
    ADR-003's title stays.
  - `docs/features.md` line ~2016 and the `docs/architecture.md` diagram label:
    `src/Dockerfile` and `release.yml` use `runtime-deps:11.0-alpine`.

  Run the SC8 search and confirm only the expected hits remain. Covers SC8. Commit
  `docs:`.
- [x] **Task 5: Shared multi-file lint parser with unit tests** (High, deps: none).
  First capture real `markdownlint-cli2 v0.20.0` output, stdout and stderr, for one
  broken file over stdin and for two files in a mounted directory. Then make
  `ParseViolations` internal and multi-file (with `File` on each violation), add
  `ParseLintedFileCount`, and have `LintAsync` parse both streams. Add the four
  `MarkdownLintFixtureParsingTests` tests. The existing five single-input lint tests
  still pass. Covers part of SC10. Commit `test:`.
- [x] **Task 6: Batch `Lint_AllTestPlans_PassAllRules`** (High, deps: Task 5). Add
  `LintFilesAsync` (temp dir with mode `0755`, read-only mount, cleanup in `finally`).
  Change the test to render everything, lint once, map violations back to `<plan>.json`,
  and assert the linted count. Add
  `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly`. Show once
  that a deliberately broken plan fails the test with its file name and violations
  (local only, not committed). Record the selected plan count on `main` and on the
  branch. Covers SC10, SC11 (CI part follows on the PR). Commit `test:`.
- [x] **Task 7: Rewrite `update-test-snapshots.sh`** (High, deps: none). Implement the
  D4 flow. Add `UpdateTestSnapshotsScriptTests`. Update the procedure text in
  `.agents/skills/update-test-snapshots/SKILL.md` (steps 2–3 and the expected output
  name `SNAPSHOT_TEST_CLASSES`), then run `scripts/sync-agent-config.sh` to regenerate
  the `.claude/` copy (see the open question logged by the Architect). Run the SC13,
  SC14 and SC15 checks. Covers SC12–SC15. Commit `test:` (script and test) plus the
  skill text in the same commit.
- [x] **Task 8: Final verification on the last commit** (High, deps: Tasks 1–7). Run the
  Release build with zero warnings (SC2), the SC5 container check, the SC8 search, the
  full suite under `scripts/test-with-timeout.sh` at its default timeout with Docker
  and the lint image ready, recording the wall time (SC9), and the SC16 snapshot diff.
  Record each result in the work protocol. Run this after the last commit, not before.

### Reverse map

| Task | Criteria | Tests |
|---|---|---|
| 1 | SC1, SC2 | Check |
| 2 | SC3, SC4, SC6 | Check, CI |
| 3 | SC7 | Check |
| 4 | SC8 | Check |
| 5 | SC10 | `ParseViolations_*` (3), `ParseLintedFileCount_SummaryOutput_ReturnsCount` |
| 6 | SC10, SC11 | `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly`, `Lint_AllTestPlans_PassAllRules` |
| 7 | SC12–SC15 | `UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework`, checks |
| 8 | SC2, SC5, SC8, SC9, SC16 | Checks, full suite |
