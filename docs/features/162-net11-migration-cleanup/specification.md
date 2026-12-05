# Feature: .NET 11 Migration Cleanup

## Overview

tfplan2md moved to .NET 11 in feature 154: every project targets `net11.0`,
`src/global.json` pins SDK 11.0.100, and the Docker images and CI use .NET 11. The move
left .NET 10 behind in four places: a build dependency, the local tool manifest, the
current documentation, and two test-tooling problems handed over from workflow items 160
and 161.

The Maintainer asked: "Move everything to .NET 11 (ensure no .NET 10 dependencies /
tools / tests are left and that they are all migrated)." This item also takes the two
C# test follow-ups that
[160](../../workflow/160-review-and-cost-fixes/tasks.md) and
[161](../../workflow/161-ci-speed-and-160-followups/tasks.md) handed to a
Developer-owned item.

The change is internal. Rendered markdown, the CLI and the shipped binaries behave
exactly as before.

### Current state (checked on `main` at 793ff1b5)

| Area | .NET 10 residue |
|---|---|
| Build dependency | `Microsoft.CodeAnalysis.NetAnalyzers` 10.0.101 in `src/Directory.Build.props` and all seven `packages.lock.json`. Version 11.0.100 (stable) is published. |
| Local tools (`dotnet-tools.json`) | `husky` 0.8.0: highest TFM `net10.0`. It runs on .NET 11 only through `rollForward: true` (d91a6fc3). The newest Husky, 0.9.1, also stops at `net10.0`. No Husky build for .NET 11 exists. |
| | `dotnet-reportgenerator-globaltool` 5.5.1: highest TFM `net10.0`. Version 5.6.2 ships `net11.0`. PR Validation uses it. |
| | `dotnet-coverage` 18.3.2: `net8.0` only, and so is the newest, 18.12.0. Nothing in `.github/`, `scripts/` or the docs calls it. |
| Current docs | `README.md` ("Requires .NET 10 SDK", the `.NET 10 SDK` prerequisite, the `bin/Debug/net10.0/playwright.ps1` path), `docs/spec.md` (".NET 10 and C# 13"), `docs/architecture.md` (.NET 10 rows, a `runtime-deps:10.0-alpine` diagram label, a "what's new in .NET 10" link), `docs/features.md` (`net10.0` path, `runtime-deps:10.0-alpine`), `docs/development.md` (.NET 10 SDK prerequisite), `docs/testing-strategy.md` (SDK checks described as .NET 10), `docs/release-notes-template.md` (`net10.0` path), `docs/test-framework-reliability.md` (sample output shows `net10.0`) |
| Source | A comment in `StyleGuideComplianceTests.cs` ("Tests run from bin/Debug/net10.0/") |
| Stale file | `src/build-meziantou-baseline.txt`, a build log captured with SDK 10.0.101. Nothing outside a 031 history doc refers to it. |
| Website | `website/src/_data/contributingPage.js` and `website/src/_data/gettingStartedPage.js` say ".NET 10 SDK". `website/src/_data/architecturePage.js` says "C# 13" twice. |
| Test tooling | `Lint_AllTestPlans_PassAllRules` lints each test plan in its own sequential Docker call. With Docker available, the full suite exceeds the 120 s default of `scripts/test-with-timeout.sh` (161 reproduced the timeout at 2:00). |
| | `scripts/update-test-snapshots.sh` regenerates 11 hard-coded test classes. Snapshots written by any other class are only restored from git, never regenerated. The script also hard-codes `bin/Debug/net11.0`. During the .NET 11 upgrade the path still said `net10.0`, so nothing was copied back, and only the restore step hid the failure. |

## User Goals

The users here are the Maintainer and the agents working for the Maintainer.

- **One runtime on a dev machine.** A machine with only .NET 11 installed builds, tests,
  runs the git hooks and runs every local tool without installing a .NET 10 runtime.
- **Docs that match the code.** A reader setting up from the README, the development
  guide or the architecture docs installs the right SDK and finds the paths the docs
  name.
- **The full test suite runs locally.** The standard test wrapper completes with Docker
  available, so a Developer can run the full suite once at the end without a false
  timeout.
- **Snapshot regeneration covers every snapshot.** After an intended output change, one
  script run regenerates every snapshot. Adding a snapshot test class needs no script
  change, and the next framework upgrade does not silently break the script again.

## Scope

### In Scope

1. **Analyzer package.** `Microsoft.CodeAnalysis.NetAnalyzers` moves to the .NET 11
   release. The lock files are regenerated. The build stays free of warnings under
   `TreatWarningsAsErrors`. Diagnostics added by the new analyzer release are fixed in
   code. A suppression is allowed only with a written reason.
2. **Local tools.** Every tool in `dotnet-tools.json` either ships a `net11.0` build, at
   a version that has one, or is listed as an exception with its reason in
   `docs/development.md`. An exception must still run on a machine with only .NET 11.
   - `dotnet-reportgenerator-globaltool` moves to a version that ships `net11.0`.
   - `dotnet-coverage` is removed, because nothing uses it (see open questions).
   - Husky has no .NET 11 build. It stays as the documented exception and keeps running
     through roll-forward (see open questions).
3. **Current documentation.** Every .NET 10 SDK, runtime, `net10.0` path or C# 13/14
   statement in a current document describes .NET 11 / C# 15 instead. Current documents
   are `README.md`, `docs/*.md` (except the decision records named under Out of Scope)
   and the source comment in `StyleGuideComplianceTests.cs`. Sample tool output in
   `docs/test-framework-reliability.md` shows `net11.0`.
4. **Stale build log.** `src/build-meziantou-baseline.txt` is deleted.
5. **Lint test duration.** With Docker available and the lint image ready, the full
   TUnit suite completes inside the default timeout of `scripts/test-with-timeout.sh`
   (120 s). `Lint_AllTestPlans_PassAllRules` still lints every plan it lints today,
   still runs both locally and in the `docker-tests` CI job, and still names each
   failing plan with its violations.
6. **Snapshot discovery.** `scripts/update-test-snapshots.sh` finds the snapshot test
   classes from the test code instead of a hard-coded list. It works for any target
   framework without editing. When it regenerates nothing, it fails with an error
   instead of restoring everything and reporting success. When a tracked snapshot has
   no test that writes it, the script names that file instead of restoring it silently.

### Out of Scope

- **Historical records stay as written.** `CHANGELOG.md` (generated by Versionize, never
  edited by hand), `docs/features/*`, `docs/issues/*` and `docs/workflow/*` of earlier
  work items, `website.old/`, the ADRs (`docs/adr-*.md`) and
  `docs/000-initial-project-setup-architecture.md`. Each records what was true or decided
  at the time.
- **Intentional mentions of .NET 10 stay.** The `run-dotnet-tests` skill says the dual
  test runner exists "since .NET 10". The `scripts/env-paths.sh` comment describes a real
  `/usr/bin/dotnet` 10 install. Both are accurate history and are owned by the Workflow
  Engineer.
- **Website wording.** The ".NET 10 SDK" and "C# 13" strings under `website/src/_data/`
  belong to the Web Designer, and any `website/` change fires the UAT gate by path rule.
  They go to a separate website work item (see open questions).
- **ADR titles quoted elsewhere.** The ADR index in `docs/architecture.md` quotes
  ADR-003's title ("Use Modern C# 13 Patterns") word for word. Since the ADR stays as
  written, so does that index entry. The architecture doc's own statements about the
  current framework and language version are in scope.
- **`JsonEmbedGenerator`** stays on `netstandard2.0`, which a source generator needs. Its
  `LangVersion` 13 is a language setting, not a .NET 10 dependency.
- **Unrelated updates.** Other analyzer packages (SonarAnalyzer.CSharp, StyleCop,
  Meziantou, Roslynator), test libraries, and the SDK feature band in `global.json`.
- **CI workflow changes.** CI already installs and checks .NET 11. This item does not
  change `release.yml` using `dotnet-version: '11.x'` where the other workflows use
  `global.json`. Only the description in `docs/testing-strategy.md` is corrected.
- **A permanent guard against old framework references.** This item checks once, with
  the search in the Success Criteria, and adds no CI check (see open questions).
- **Rendered output.** Templates, rendering and snapshots do not change.

## User Experience

No CLI or report output changes. Visible changes for the Maintainer and agents:

- **Setup docs** name the .NET 11 SDK:

  ```markdown
  Requires .NET 11 SDK.
  ...
  pwsh src/tools/Oocx.TfPlan2Md.ScreenshotGenerator/bin/Debug/net11.0/playwright.ps1 install chromium --with-deps
  ```

- **`docs/development.md`** lists each local tool that runs through roll-forward because
  its publisher ships no .NET 11 build, with the reason. Example:

  ```markdown
  | Tool | Why it rolls forward |
  |---|---|
  | husky | No release targets net11.0 (newest: 0.9.1, up to net10.0). |
  ```

- **`scripts/update-test-snapshots.sh`** reports what it found and what it did:

  ```text
  [INFO] Found <n> snapshot test classes
  [INFO] Regenerated <m> snapshot files
  [WARN] No test writes these tracked snapshots: <file list>     (only if any)
  [ERROR] No snapshots were regenerated - check the test build output path   (exit 1)
  ```

- **The full test suite** under `scripts/test-with-timeout.sh` finishes with Docker
  available instead of timing out at 120 s.

**UAT:** not needed. No rendered output changes, and with the website strings out of
scope the diff should match no `uat_trigger_paths` entry. One exception: if fixing a
new analyzer diagnostic touches rendering code (`MarkdownGeneration/`, `RenderTargets/`,
`Providers/`, `Platforms/`), the path rule fires the UAT gate even though output stays
the same. That follows from the rule and is not a spec gap.

## Success Criteria

- [ ] `src/Directory.Build.props` and every `packages.lock.json` reference
      `Microsoft.CodeAnalysis.NetAnalyzers` 11.x. No 10.x entry is left.
- [ ] `dotnet build src/tfplan2md.slnx --configuration Release` passes with zero
      warnings. Any new suppression has a written reason.
- [ ] Every tool in `dotnet-tools.json` either ships a `net11.0` build at the pinned
      version, or appears in the exception list in `docs/development.md` with a reason.
- [ ] `dotnet-coverage` is gone from `dotnet-tools.json`, and nothing that called it
      breaks.
- [ ] In a container that has only .NET 11 (`mcr.microsoft.com/dotnet/sdk:11.0`, no
      other runtime installed), `dotnet tool restore` succeeds, each remaining tool
      starts (`dotnet husky --version`, `dotnet reportgenerator --help` or equivalents),
      and the Husky `commit-msg` hook rejects a non-conventional message and accepts a
      conventional one.
- [ ] PR Validation passes, including the coverage report step that uses
      `reportgenerator`.
- [ ] `src/build-meziantou-baseline.txt` no longer exists.
- [ ] This search returns nothing outside the files named under Out of Scope:
      `git grep -nIE 'net10\.0|\.NET 10|NET10_0|C# 1[34]\b|(runtime|runtime-deps|sdk|aspnet):10\.' -- . ':!CHANGELOG.md' ':!docs/features' ':!docs/issues' ':!docs/workflow' ':!website.old' ':!docs/adr-*.md' ':!docs/000-initial-project-setup-architecture.md'`
      The only expected hits are the `run-dotnet-tests` skill (both the `.agents/` and the
      generated `.claude/` copy), the ADR-003 title in the `docs/architecture.md` ADR index,
      and the three `website/src/_data/` files. (`scripts/env-paths.sh` says "dotnet 10",
      which this pattern does not match.)
- [ ] With Docker available and the lint image ready, `scripts/test-with-timeout.sh`
      at its default timeout runs the full TUnit suite to completion, with no timeout.
- [ ] `Lint_AllTestPlans_PassAllRules` covers the same set of plans as before. A test
      or a deliberately broken plan shows that a lint failure still names the plan file
      and its violations.
- [ ] The `docker-tests` CI job still runs `Lint_AllTestPlans_PassAllRules` and passes.
- [ ] `scripts/update-test-snapshots.sh` has no hard-coded list of test classes and no
      hard-coded target framework.
- [ ] Run on a clean tree, `scripts/update-test-snapshots.sh` leaves `git status`
      clean under `src/`, and its output says every tracked snapshot was regenerated
      or names those that no test writes.
- [ ] A new snapshot test class, added without editing the script, has its snapshot
      regenerated (checked once by the Developer, for example with a throwaway class).
- [ ] When no snapshot is regenerated (for example, a wrong build output path), the
      script exits non-zero with an error message.
- [ ] No file under `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/` changes, and
      no rendered output changes.
