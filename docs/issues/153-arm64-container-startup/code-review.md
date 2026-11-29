# Code Review: 153-arm64-container-startup

**Reviewer:** codex (gpt-5.6-sol) · **Base:** `origin/main` · **Date:** 2026-11-29

## Summary

The ARM64 packaging fix itself satisfies the issue intent: ARM64 receives the complete managed publish on Alpine runtime-deps, AMD64 remains NativeAOT/scratch, and durable cross-platform smoke coverage checks startup, report generation, and parity. One Major workflow issue remains: the same SDK-selection failure corrected in PR Validation and release builds remains in the post-merge coverage workflow.

## Verification Results

Read-only review; no tests were run. Developer evidence records 1687/1687 tests passing with zero skips, CoverageEnforcer passing at 89.24% line and 81.18% branch coverage, successful AMD64/ARM64 final-image smoke and report parity, and the broken ARM64 digest failing the same smoke with exit 127. Round-three evidence demonstrates that root-level builds select SDK 11.0.100 when setup-dotnet installs .NET 10 side-by-side, while an isolated .NET 10.0.404 build succeeds with zero warnings and errors. Technical Writer evidence records markdownlint passing with zero errors. No CI result was required or reviewed.

## Specification Compliance

Expected ARM64 startup is implemented by src/Dockerfile lines 33-57 and guarded at line 69; it is proved by the committed Buildx/QEMU path in .github/workflows/pr-validation.yml lines 189-209 and recorded green/red smoke evidence. Complete ARM64 managed packaging is implemented at src/Dockerfile lines 39-53 and proved by stdin-to-bind-mounted-report execution. AMD64 NativeAOT/scratch preservation is implemented at lines 9-31 and 47-49 and exercised by scripts/smoke-container-platforms.sh lines 22-44. Equivalent platform output is asserted by that script’s normalized diff and supported by the recorded clean parity run. Release builds retain both advertised platforms at .github/workflows/release.yml lines 726-738. Documentation accurately distinguishes both runtime layouts. This bug-fix workflow correctly uses analysis.md and does not require feature-only specification.md, test-plan.md, or tasks.md artifacts.

## What I Tried To Break

Checked target-architecture stage selection, ARM64 cross-publishing, complete-directory copying, compatible runtime dependencies, AMD64 NativeAOT preservation, non-root startup, help output, stdin and bind-mounted output, normalized report parity, cleanup and failure propagation in the smoke script, unsupported architectures, SDK PATH/DOTNET_ROOT persistence, release-matrix applicability, package-lock changes, documentation accuracy, required workflow roles, commit types, CHANGELOG and snapshot absence, and diff whitespace. The SDK-selection audit found an equivalent uncorrected root-level build path in coverage-data.yml.

## Issues Found

### Majors

- **Post-merge coverage still selects the drifting hosted SDK** — `.github/workflows/coverage-data.yml:29`
  The recorded failure establishes that `setup-dotnet` installing .NET 10 into the shared `/usr/share/dotnet` location does not constrain root-level commands: they select SDK 11 and fail with CA1830/CA2026. This workflow retains that exact setup and then runs root-level restore/build commands, so every push to main will reproduce the failure and prevent coverage badge/history publication. Apply the same isolated `DOTNET_INSTALL_DIR` plus SDK assertion used in PR Validation, or run the commands from a directory governed by `src/global.json`. This is a demonstrated failure path, not a missing-CI finding.

## Decision

`VERDICT: REWORK`
