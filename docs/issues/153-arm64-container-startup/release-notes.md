# ARM64 Docker image now starts successfully

The `linux/arm64` image previously exited with status 127 because its fallback
publish output was incomplete. It now packages the complete self-contained ARM64
publish directory on Alpine runtime-deps, while the `linux/amd64` image remains the
existing NativeAOT scratch image.

## 🐛 Bug fixes

- **ARM64 container startup is restored.** Pulling `oocx/tfplan2md` from Docker Hub on an
  ARM64 host now starts `tfplan2md`, accepts a plan through standard input, and
  writes a report to a bind-mounted output path as the non-root image user.
- **Both published architectures retain equivalent report behavior.** PR validation
  now builds and smoke-tests final AMD64 and ARM64 images, including normalized
  report parity checks under QEMU for ARM64. The release Buildx workflow retains its
  per-platform target-image startup guard.

## 📚 Documentation

- Documented the architecture-specific image layouts and their shared entrypoint,
  report, and non-root execution behavior.

## 🔗 Commits

- [`cbc3840e`](https://github.com/oocx/tfplan2md/commit/cbc3840e) fix: package ARM64 container runtime
- [`722fc308`](https://github.com/oocx/tfplan2md/commit/722fc308) ci: validate arm64 container behavior
