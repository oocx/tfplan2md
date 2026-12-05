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
