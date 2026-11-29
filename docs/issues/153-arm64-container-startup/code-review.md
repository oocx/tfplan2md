# Code Review: 153-arm64-container-startup

**Reviewer:** codex (gpt-5.6-sol) · **Base:** `origin/main` · **Date:** 2026-11-29

## Summary

The architecture-specific packaging is directionally correct: ARM64 receives the complete managed publish on Alpine runtime-deps, while AMD64 remains NativeAOT on scratch. Release readiness is blocked by three Major issues: incomplete durable ARM64 regression coverage, missing coverage-enforcer evidence, and inaccurate container-security documentation.

## Verification Results

Read-only review; the test suite was not run. work-protocol.md records 1687/1687 Release tests passing with zero skips, successful demo generation, successful Buildx startup smokes, and equivalent 31,192-byte ARM64/AMD64 reports after normalization. The repeat suite run was interrupted. No CoverageEnforcer result or coverage figures were recorded. The Technical Writer could not run markdownlint; git diff --check is clean. No CI result was expected or reviewed.

## Specification Compliance

Expected ARM64 startup: implemented by src/Dockerfile lines 36-57 and checked at line 69; manual Buildx/external startup evidence exists, but the permanent assertion is incomplete. Complete ARM64 managed packaging: implemented by lines 39-53 and supported by manual report-generation evidence. Preserve AMD64 NativeAOT scratch packaging: implemented by lines 9-31 and 47-49; covered by the recorded full suite and manual AMD64 smoke. Equivalent reports on both platforms: manually proven by the recorded normalized diff, but no committed ARM64 functional regression proves it. Reject broken platform images: partially implemented by line 69, without expected-output or post-export validation. Documentation was updated, but testing and no-shell claims overstate the implementation. This fix workflow has no specification.md, test-plan.md, or tasks.md stages; analysis.md is the governing intent.

## What I Tried To Break

Checked architecture selection, cross-publishing, complete ARM64 publish copying, target-platform runtime selection, non-root startup, preservation of AMD64 NativeAOT/scratch packaging, final-stage startup behavior, report-parity evidence, unsupported-platform behavior, documentation accuracy, commit types, required prior role entries, CHANGELOG changes, and snapshot changes. Packaging appears coherent and manual ARM64/AMD64 checks passed, but the committed smoke only checks exit status and the Alpine ARM64 image contradicts the documented no-shell guarantee. CHANGELOG and snapshots are untouched; commit types comply.

## Issues Found

### Majors

- **ARM64 behavior lacks the required durable final-image regression test** — `src/Dockerfile:69`
  The committed guard only runs `/app/tfplan2md --help` during the Docker build and relies on its exit status. It does not assert expected help output, run the exported image, or prove the ARM64 stdin/bind-mounted report flow and AMD64 parity required by analysis.md lines 99-113 and 123-127. The release workflow only builds and pushes the manifest. Manual evidence proves this revision works, but it will not prevent a future final-image/export regression. Add a Buildx/QEMU regression that starts the final ARM64 image and checks expected output, ideally including the report flow; also correct docs/testing-strategy.md lines 528-529 unless that automation is added.
- **Coverage enforcement evidence is absent** — `docs/issues/153-arm64-container-startup/work-protocol.md:23`
  The Developer recorded a specific test count, but no coverage figures or CoverageEnforcer result. The reviewer policy treats missing coverage evidence as a Major finding. Record the coverage report totals and the enforcer's threshold result for the reviewed revision.
- **Documentation falsely claims the ARM64 image has no shell** — `docs/features.md:1935`
  ARM64 now derives from `dotnet/runtime-deps:10.0-alpine`, an Alpine runtime image containing OS utilities including a shell, while the documentation still describes both variants as having no shell. docs/architecture.md line 1272 repeats the claim. Qualify the no-shell guarantee as AMD64-only, accurately describe the ARM64 attack surface, or select a shell-free ARM64 base.

## Decision

`VERDICT: REWORK`
