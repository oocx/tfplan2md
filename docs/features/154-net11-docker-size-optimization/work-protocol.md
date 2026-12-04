# Work Protocol: Upgrade to .NET 11 and Optimize Docker Image Sizes

**Work Item:** `docs/features/154-net11-docker-size-optimization/`
**Branch:** `feature/154-net11-docker-size-optimization`
**Workflow Type:** Feature
**Created:** 2026-11-29

## Agent Work Log

### Developer
- **Date:** 2026-11-29
- **Summary:** Benchmarked .NET 10 vs .NET 11 NativeAOT size levers, upgraded the repository to .NET 11 (`net11.0` / C# 15) with NativeAOT size optimizations (`OptimizationPreference=Size`, `InvariantTimezone=true`, `DebuggerSupport=false`, synchronous `ProgramEntry`), enabled native ARM64 static NativeAOT scratch container builds in `src/Dockerfile` and release/PR workflows, fixed all new .NET 11 analyzer findings, and verified build, formatting, full unit + Docker integration tests, and AMD64/ARM64 container parity.
- **Artifacts Produced:**
  - `src/global.json`, `src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj`, `src/tests/Oocx.TfPlan2Md.TUnit/Oocx.TfPlan2Md.TUnit.csproj`, `src/tools/*/Oocx.TfPlan2Md.*.csproj`, `src/**/packages.lock.json`
  - `src/Oocx.TfPlan2Md/Program.cs`, `src/Oocx.TfPlan2Md/ProgramEntry.cs`
  - `.NET 11` analyzer fixes across `src/Oocx.TfPlan2Md/` and `src/tests/Oocx.TfPlan2Md.TUnit/`
  - `src/Dockerfile`, `.github/workflows/release.yml`, `.github/workflows/pr-validation.yml`, `.github/workflows/coverage-data.yml`, `scripts/update-test-snapshots.sh`
  - `docs/features/154-net11-docker-size-optimization/release-notes.md`, `docs/features/154-net11-docker-size-optimization/work-protocol.md`
- **Problems Encountered:** None
