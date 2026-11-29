# Code Review: 153-arm64-container-startup

**Reviewer:** codex (gpt-5.6-sol) · **Base:** `origin/main` · **Date:** 2026-11-29

## Summary

The ARM64 packaging design and durable cross-platform smoke coverage match the issue intent. One Major verification gap remains: the latest Dockerfile reorder specifically fixes the AMD64 build-stage failure, but no successful AMD64 build of the exact reviewed revision was recorded, so release readiness cannot be established.

## Verification Results

Read-only review; no tests were run. Earlier evidence records 1687/1687 tests passing with zero skips, CoverageEnforcer passing at 89.24% line and 81.18% branch coverage, successful AMD64/ARM64 report parity, and the broken ARM64 digest failing with exit 127. Round-five Dockerfile validation reported no warnings, and the referenced ARM64 log reaches the reordered startup guard and image export. However, the referenced AMD64 log ends during publish and never reaches the final RUN or image export; the work protocol confirms the fresh build did not complete. Existing inspected AMD64 images predate the reorder and cannot prove that exact HEAD builds successfully.

## Specification Compliance

The bug-fix analysis serves as the specification; this quick-fix workflow has no separate specification, test-plan, or tasks file. ARM64 complete managed packaging is implemented by src/Dockerfile:36–53 and tested by scripts/smoke-container-platforms.sh:22–44, with recorded green startup/report evidence and a red exit-127 reproduction. AMD64 NativeAOT/scratch preservation is implemented by src/Dockerfile:7–31 and 47–49 and covered by the same smoke. Both advertised platforms remain configured in .github/workflows/release.yml, while .github/workflows/pr-validation.yml:189–209 integrates the ARM64 Buildx/QEMU regression test. Equivalent help, report generation, and normalized output are asserted by scripts/smoke-container-platforms.sh:26–44. Exported non-root execution is configured by src/Dockerfile:70 and exercised by the earlier bind-mounted-output smoke. The round-five guard reorder has implementing code but lacks completed AMD64 verification for the exact reviewed revision; no criterion lacks implementation entirely.

## What I Tried To Break

Checked complete ARM64 publish-directory packaging, Alpine runtime compatibility, dynamic target-stage selection, preservation of the AMD64 NativeAOT scratch path, build-time root versus exported non-root execution, help and stdin-to-mounted-report parity checks, smoke-script cleanup and failure propagation, release platform configuration, isolated .NET 10 selection across PR Validation, Release, and Coverage Data, lock-file changes, documentation accuracy, commit types, required role entries, and absence of CHANGELOG or snapshot changes. The unresolved case is a completed AMD64 build through the reordered final-stage startup guard.

## Issues Found

### Majors

- **Exact reviewed AMD64 Dockerfile has no completed build evidence** — `src/Dockerfile:68`
  Lines 68–70 are the round-five fix for the observed AMD64 BuildKit failure caused by executing the startup guard after USER 1654. The work protocol records that the fresh builds were interrupted, and the referenced AMD64 log stops during dotnet publish without reaching the final RUN, USER metadata, or image export. Older AMD64 images demonstrate application behavior but do not prove that this Dockerfile revision builds. Complete a fresh linux/amd64 build through image export and run the external help/report smoke against that resulting image, then record the result.

## Decision

`VERDICT: REWORK`
