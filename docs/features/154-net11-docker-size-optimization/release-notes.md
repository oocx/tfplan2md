# Upgrade to .NET 11 and optimize Docker image sizes

`tfplan2md` now targets .NET 11 (C# 15) with NativeAOT size optimizations (`OptimizationPreference=Size`, `InvariantTimezone=true`, `DebuggerSupport=false`, and synchronous CLI orchestration), reducing the AMD64 scratch Docker binary by ~9.7% (to 2.36 MB). Release builds also publish native `linux/arm64` static NativeAOT scratch images via `ubuntu-24.04-arm`, bringing the ARM64 container image down from the ~40 MB managed fallback to a minimal scratch image matching AMD64.

## ✨ Improvements

- Upgraded SDK, projects, lockfiles, Dockerfile, and CI workflows to .NET 11 (`11.0.100`, `net11.0`, C# 15) and resolved new .NET 11 analyzer diagnostics.
- Fixed NativeAOT size optimization flags (`OptimizationPreference=Size`, `InvariantTimezone=true`, `DebuggerSupport=false`) and converted `ProgramEntry` to synchronous execution so ILC trims unused async/Task infrastructure.
- Split multi-arch Docker release builds onto native `ubuntu-latest` (`linux/amd64`) and `ubuntu-24.04-arm` (`linux/arm64`) runners merged via `docker buildx imagetools create`, with explicit `oci-mediatypes=true` alongside `zstd` layer compression.
