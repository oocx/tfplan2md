# Release Notes: Reduce Binary Size

The release binaries and the Docker image are about a third smaller, and a plan without `resource_changes` renders again. Reports, options and exit codes are otherwise unchanged: the new binary and 1.54.1 gave identical output in 17,940 comparison runs.

## ✨ Features

- **Smaller downloads:** The static `linux-musl-x64` binary shrinks from 7,984,896 to about 5.47 MB uncompressed, and the packed download from 3,438,372 to about 1.85 MB (-46 %). The Docker image drops from about 2.99 MB to about 1.9 MB. The saving comes from three removals: the Brotli codec for the embedded lookup tables, `JsonSerializer` (replaced by hand-written binding with identical error messages, including the `Path: $...` part), and the run-time regex engine (fixed patterns are compiled at build time, stored icon and provider patterns use a small matcher).
- **LZMA for release binaries:** `linux-x64`, `linux-arm64`, `linux-musl-x64`, `linux-musl-arm64` and `windows-x64` are packed with `upx --best --lzma --all-filters`. The macOS binary stays unpacked because packing breaks code signing, but it is 31 % smaller from the code reduction. Each binary is run by `scripts/verify-release-binary.sh` before it is uploaded.
- **Start-up:** On the comprehensive demo the packed Linux binary starts in about 114 ms, against 123 ms for 1.54.1 packed with `--best`, even though LZMA unpacks more slowly.
- **CI size guard:** PR Validation now fails when the native ARM64 image exceeds 1,760,000 bytes, so bringing back Brotli, `JsonSerializer` or run-time regular expressions is noticed (ADR-015).

## 🐛 Fixes

- A plan without `resource_changes`, for example one that only changes outputs, renders a report again instead of `Unexpected error`. This broke in 1.54.0 (same symptom as #607). Other JSON files without `resource_changes`, such as a state file, are rejected with `Error: The input is not a Terraform plan: ...` and exit code 1 instead of an internal error.

## 📚 Docs

- Added ADR-015 and updated ADR-011 (LZMA and its start-up cost), `docs/architecture.md`, `docs/features.md` (size and plan recognition) and `docs/testing-strategy.md`. Specification, design, measurements and UAT report are under `docs/features/170-reduce-binary-size/`.

## ▶️ Getting started

No new options. Existing commands work unchanged:

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 🔗 Commits

- `perf: embed the lookup tables uncompressed`
- `perf: match stored patterns without the run-time regex engine`
- `perf: compile the fixed patterns at build time`
- `perf: read JSON without the framework's serializer`
- `fix: report plans without resource_changes again`
- `perf: pack release binaries with LZMA and check their report`
- `ci: lower the size limit of the native ARM64 image`
