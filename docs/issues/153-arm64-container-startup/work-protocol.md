# Work Protocol: 153-arm64-container-startup

**Work Item:** `docs/issues/153-arm64-container-startup/`
**Workflow Type:** fix
**Created:** 2026-11-28

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-11-28
- **Summary:** Reproduced the published ARM64 image's silent exit 127, verified its incomplete non-AOT OCI layer, identified the Dockerfile regression, and proposed an architecture-specific startup smoke test and packaging fix.
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/analysis.md
- **Problems Encountered:** Docker Desktop was initially unavailable; reproduced after the daemon started and independently verified the layer through Docker Hub's OCI registry API.

### Developer

- **Date:** 2026-11-29
- **Summary:** Reworked multi-architecture container packaging: AMD64 remains a static NativeAOT scratch image; ARM64 cross-publishes a complete self-contained managed directory from BUILDPLATFORM into pinned Alpine runtime-deps. Refreshed the Alpine SDK, native package, and ILCompiler 10.0.15 pins.
- **Artifacts Produced:** src/Dockerfile; .github/workflows/release.yml; src/Oocx.TfPlan2Md/packages.lock.json; src/tests/Oocx.TfPlan2Md.TUnit/packages.lock.json
- **Problems Encountered:** The repeat full-suite command was interrupted by the harness after the runner started (local named-pipe access required elevation and the command output cap then ended it). The prior Developer verification completed the full Release suite: 1687/1687 passed, zero skips; demo generation passed and timestamp-only diffs were restored. Final Buildx images passed in-image and external startup smokes; independent ARM64 and AMD64 stdin-to-bind-mounted-file flows both exited 0, wrote 31,192-byte reports, and normalized output diffed cleanly.

### Technical Writer

- **Date:** 2026-11-29
- **Summary:** Updated README, global features, arc42 architecture, and testing strategy to document the architecture-specific Docker packaging: AMD64 NativeAOT scratch and ARM64 self-contained managed runtime-deps, shared non-root entrypoint/report behavior, and target-stage plus QEMU startup smoke validation. Considered docs/development.md and docs/spec.md; no changes were needed because their release/versioning statements remain accurate.
- **Artifacts Produced:** README.md; docs/features.md; docs/architecture.md; docs/testing-strategy.md
- **Problems Encountered:** No markdownlint-cli2 executable was available in the verification environment; git diff --check passed.

### Code Reviewer

- **Date:** 2026-11-29
- **Summary:** Reviewed against origin/main in codex (gpt-5.6-sol). Verdict: REWORK. Findings: 3 Major
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 2)

- **Date:** 2026-11-29
- **Summary:** Reworked review findings 1 and 2 by adding a durable PR Validation Buildx/QEMU ARM64 final-image smoke. It asserts expected help output, stdin-to-bind-mounted plan.md generation, and normalized report parity with the prepared AMD64 test image. The exact smoke passed against tfplan2md-arm64-final and tfplan2md-amd64-final; the original published broken ARM64 digest failed the same smoke with exit 127. Carried forward final packaged-code verification because this rework changes only CI and its shell smoke: clean Release build and format, 1687/1687 tests passed with zero skips on the final AMD64 image, and CoverageEnforcer passed at 89.24% line and 81.18% branch coverage.
- **Artifacts Produced:** .github/workflows/pr-validation.yml; scripts/smoke-container-platforms.sh; .tmp/verification-tools/final-platform-smoke-red.log; .tmp/verification-tools/final-platform-smoke-green.log; .tmp/verification-tools/final-build.log; .tmp/verification-tools/final-format.log; .tmp/verification-tools/final-tests.log; .tmp/verification-tools/final-coverage-summary.md
- **Problems Encountered:** shellcheck was unavailable. QEMU execution intermittently exceeded the harness's 30-second foreground capture window; the exact smoke completed successfully in 24.5 seconds during focused validation, and the individual final ARM64 help and stdin/report commands also exited 0. The broken digest red case was captured durably with exit 127.

### Technical Writer (round 2)

- **Date:** 2026-11-29
- **Summary:** Applied review corrections: limited no-shell/package-manager claims to AMD64 scratch, documented ARM64 Alpine runtime-deps including /bin/sh, removed the incorrect three-library claim, and distinguished PR Validation's loaded ARM64 functional/parity smoke from the release Buildx target-image startup guard.
- **Artifacts Produced:** README.md; docs/features.md; docs/architecture.md; docs/testing-strategy.md
- **Problems Encountered:** Requested markdownlint-cli2 check passed with 0 errors for all three issue markdown files; git diff --check passed.

### Code Reviewer (round 2)

- **Date:** 2026-11-29
- **Summary:** Reviewed against origin/main in codex (gpt-5.6-sol). Verdict: APPROVED. No findings.
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 3)

- **Date:** 2026-11-29
- **Summary:** Diagnosed PR #690 validation failure as hosted SDK selection drift: root-level dotnet build bypassed src/global.json and selected preinstalled SDK 11.0.100, producing CA1830 and CA2026, while the same revision builds cleanly from root with isolated SDK 10.0.404. Updated PR Validation and non-musl release binary setup steps to install .NET into an isolated runner-temp directory, ensuring setup-dotnet persists that location through DOTNET_ROOT/PATH, and added explicit .NET 10 SDK assertions before downstream commands. No renderer code changed.
- **Artifacts Produced:** .github/workflows/pr-validation.yml; .github/workflows/release.yml; .tmp/verification-tools/pr-690-validation-full.log; .tmp/verification-tools/pr-690-validation-failed.log; .tmp/verification-tools/hosted-sdk-repro-build.log; .tmp/verification-tools/hosted-sdk-repro-build-net10.log
- **Problems Encountered:** Hosted CI verification is pending until the committed workflow change is pushed. The first disposable SDK 10 reproduction lacked three linked UAT fixture files; supplying them resolved the scratch-checkout setup issue. A concurrent shared-worktree build was interrupted during MSBuild evaluation and was not used as evidence; the disposable red/green builds are authoritative.

### Technical Writer (round 3)

- **Date:** 2026-11-29
- **Summary:** Documented the CI SDK-selection guarantee in docs/testing-strategy.md: PR Validation and non-musl release jobs restore and verify the .NET 10 SDK declared by src/global.json before build/test work, isolating hosted-runner SDK updates from analyzer and build behavior. No development/spec changes were needed because local prerequisites already state .NET 10.
- **Artifacts Produced:** docs/testing-strategy.md
- **Problems Encountered:** Requested work-item markdown lint passed with 0 errors; git diff --check passed.

### Code Reviewer (round 3)

- **Date:** 2026-11-29
- **Summary:** Reviewed against origin/main in codex (gpt-5.6-sol). Verdict: REWORK. Findings: 1 Major
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 4)

- **Date:** 2026-11-29
- **Summary:** Applied the proven hosted-SDK isolation mechanism to Coverage Data: setup-dotnet now installs into the runner-temp isolated directory and an immediate assertion requires a .NET 10 SDK before root-level restore, build, test, and CoverageEnforcer commands. This closes the equivalent SDK 11 selection path identified by review without changing application code.
- **Artifacts Produced:** .github/workflows/coverage-data.yml; .tmp/verification-tools/hosted-sdk-repro-build.log; .tmp/verification-tools/hosted-sdk-repro-build-net10.log
- **Problems Encountered:** Hosted CI verification remains pending until push. actionlint 1.7.7 passed for Coverage Data, PR Validation, and Release; git diff --check passed. Existing clean-room evidence reproduces CA1830/CA2026 under SDK 11.0.100 and builds the same revision under isolated SDK 10.0.404 with zero warnings/errors. Full tests were not repeated for this identical CI-only mechanism.

### Technical Writer (round 4)

- **Date:** 2026-11-29
- **Summary:** Extended the CI SDK-selection documentation to include the post-merge Coverage Data workflow, which now also restores and verifies the .NET 10 SDK from src/global.json.
- **Artifacts Produced:** docs/testing-strategy.md
- **Problems Encountered:** Requested work-item markdown lint passed with 0 errors; git diff --check passed.

### Code Reviewer (round 4)

- **Date:** 2026-11-29
- **Summary:** Reviewed against origin/main in codex (gpt-5.6-sol). Verdict: APPROVED. No findings.
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 5)

- **Date:** 2026-11-29
- **Summary:** Moved the target-platform startup guard before USER 1654 so BuildKit can execute the AMD64 scratch-stage check without resolving an absent passwd entry. The exported image still declares USER 1654 and retains the same architecture-specific layouts and entrypoint. Buildx Dockerfile validation completed with no warnings; existing final AMD64 and ARM64 artifacts both inspected as user 1654 with /app/tfplan2md entrypoints and returned the expected help banner externally.
- **Artifacts Produced:** src/Dockerfile; .tmp/verification-tools/pr-690-validation-docker-failed.log; .tmp/verification-tools/docker-order/dockerfile-check.log; .tmp/verification-tools/docker-order/amd64-build.log; .tmp/verification-tools/docker-order/arm64-build.log
- **Problems Encountered:** Fresh AMD64 and ARM64 builds were started concurrently but the harness terminated the foreground command after 30 seconds while both were still compiling, before either image loaded; neither log contained a Dockerfile failure. Hosted CI remains the authoritative fresh-build verification. Existing application test evidence is unchanged by this instruction-order-only edit, so the full suite was not rerun.

### Technical Writer (round 5)

- **Date:** 2026-11-29
- **Summary:** Reviewed the Dockerfile guard reorder: moving the build-time --help check before USER 1654 does not alter the documented exported-image UID, shared entrypoint/report behavior, or functional platform smoke coverage. No documentation changes were needed.
- **Artifacts Produced:** None (review-only; existing docs remain accurate)
- **Problems Encountered:** Requested work-item markdown lint passed with 0 errors; git diff --check passed.

### Code Reviewer (round 5)

- **Date:** 2026-11-29
- **Summary:** Reviewed against origin/main in codex (gpt-5.6-sol). Verdict: REWORK. Findings: 1 Major
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 6)

- **Date:** 2026-11-29
- **Summary:** Recorded completed fresh-image verification for the guard-before-USER correction. Exact reordered Dockerfile builds for linux/amd64 and linux/arm64 both executed the build-time --help guard successfully and exported loaded images. Both images inspect as their intended architecture with UID 1654 and entrypoint /app/tfplan2md. The committed cross-platform smoke exited 0 after checking expected help output, stdin-to-bind-mounted plan.md generation, and normalized AMD64/ARM64 report parity.
- **Artifacts Produced:** .tmp/verification-tools/guard-before-user-amd64.log; .tmp/verification-tools/guard-before-user-arm64.log; .tmp/verification-tools/guard-before-user-platform-smoke.log; tfplan2md-amd64-guard-before-user:latest; tfplan2md-arm64-guard-before-user:latest
- **Problems Encountered:** None. This evidence supersedes the earlier incomplete parallel-build observation; no code changes were required or authorized.

### Technical Writer (round 6)

- **Date:** 2026-11-29
- **Summary:** Reviewed the fresh exact-revision AMD64 and ARM64 image-build and cross-platform smoke evidence for the guard-before-USER correction. The existing documentation remains accurate: both images retain UID 1654, the shared entrypoint/report contract, and the documented target guard plus functional parity checks. No prose changes were needed.
- **Artifacts Produced:** None (evidence-only review; existing docs remain accurate)
- **Problems Encountered:** Requested work-item markdown lint passed with 0 errors; git diff --check passed.

### Code Reviewer (round 6)

- **Date:** 2026-11-29
- **Summary:** Reviewed the completed AMD64 and ARM64 build and smoke evidence. Verdict: APPROVED. No findings.
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/code-review.md
- **Problems Encountered:** None

### Developer (round 7)

- **Date:** 2026-11-29
- **Summary:** Updated the macOS ARM64 release matrix from the retired macos-14 runner image to supported macos-15. Preserved the macos-arm64 platform identifier, osx-arm64 RID, tar.gz packaging, binary name, container setting, NativeAOT prerequisites, and UPX exclusion.
- **Artifacts Produced:** .github/workflows/release.yml
- **Problems Encountered:** actionlint 1.7.7 and git diff --check passed. This is a host-runner label-only change; existing application and Docker verification remains applicable and was not rerun. Hosted release execution remains pending.

### Technical Writer (round 7)

- **Date:** 2026-11-29
- **Summary:** Reviewed the macOS ARM64 runner-label update. The release target remains macos-arm64 with RID osx-arm64, tar.gz packaging, and the same documented Apple Silicon/runtime requirements; no user documentation changes are needed.
- **Artifacts Produced:** None (review-only; existing docs remain accurate)
- **Problems Encountered:** Requested work-item markdown lint passed with 0 errors; git diff --check passed.
