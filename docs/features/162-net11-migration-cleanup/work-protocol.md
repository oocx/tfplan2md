# Work Protocol: 162-net11-migration-cleanup

**Work Item:** `docs/features/162-net11-migration-cleanup/`
**Workflow Type:** feature
**Created:** 2026-12-05

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-05
- **Summary:** Specified the .NET 11 migration cleanup: NetAnalyzers 10.0.101 to 11.x, local tools (reportgenerator to a net11.0 build, unused dotnet-coverage removed, Husky as a documented roll-forward exception because no .NET 11 build exists), .NET 10/C# 13 wording in README and current docs, deletion of the stale build log, the Lint_AllTestPlans_PassAllRules timeout, and snapshot-class discovery in update-test-snapshots.sh. Checked the residue on main at 793ff1b5 and NuGet target frameworks. Historical records, ADRs and website/src are out of scope. No HTML mock-up: no trigger applied (no request, no new layout).
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/specification.md, state.json, work-protocol.md
- **Problems Encountered:** The driver's notes missed two items, found while checking: dotnet-coverage is unused and has no .NET 11 build, and website/src/_data/architecturePage.js says C# 13. website/src is Web Designer-owned and fires the UAT gate by path rule, so it is split out as an open question. 7 open questions recorded with assumptions.
- **Cost:** 123k tokens, 6 min

### Architect

- **Date:** 2026-12-05
- **Summary:** Designed the .NET 11 cleanup: NetAnalyzers pinned at 11.0.100 (not the SDK-bundled analyzers), reportgenerator 5.6.2, dotnet-coverage removed, Husky documented as the roll-forward exception. Lint_AllTestPlans_PassAllRules lints all 112 rendered plans in one markdownlint container (read-only temp-dir mount, mode 0755, one shared multi-file parser, a linted-file-count guard against silent passes) instead of 112 sequential containers. update-test-snapshots.sh discovers classes by grepping for SnapshotTestAssertions.AssertMatchesSnapshot (12 classes, including 2 the old list missed) and derives the output dir via msbuild -getProperty:TargetDir. arch_contested=false: batching clearly wins on the time budget. No ADR. UAT N/A, with a contingency if an analyzer fix touches rendering paths.
- **Artifacts Produced:** docs/features/162-net11-migration-cleanup/design.md, state.json
- **Problems Encountered:** markdownlint-cli2's exact v0.20.0 output format and stream are unverified; the existing parser expects 'stdin:LINE RULE/name' on stdout and may already miss violations, so Task 5 captures real output first. The update-test-snapshots skill (.agents/, Workflow Engineer-owned) names the removed array; logged as an open question and assigned to the Developer as doc-follows-code. docs/architecture.md calls .NET 10 'Latest LTS'; .NET 11 is STS, flagged in Task 4.
- **Cost:** 120k tokens, 5 min
