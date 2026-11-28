# Issue: ARM64 container exits silently with status 127

GitHub issue: [#688](https://github.com/oocx/tfplan2md/issues/688)

## Problem Description

On an ARM64 Docker host, the published `oocx/tfplan2md:latest` container exits
without output with status 127 and does not create the requested report. Selecting
the AMD64 variant explicitly with `--platform linux/amd64` succeeds, creates the
report, and emits the expected Azure DevOps variable.

The reported image index digest is
`sha256:0f834eedf44d99663aa1394f115734b3573f74a92a2ebfcb3fa4e7d398ea9edc`.
Its ARM64 manifest is
`sha256:16dd02114095890b35f8674e8784db8f7ee0e658a4467d4053b67110b2883d92`;
the image config identifies it as `linux/arm64` with entrypoint
`["/app/tfplan2md"]`.

Expected: both advertised platforms start successfully and produce the same report.

Observed: the ARM64 variant exits 127 before the application can write output, while
the AMD64 variant works.

## Steps to Reproduce

Reporter environment:

- ARM64 host version 26.6 (25G72)
- Docker Desktop 29.8.1
- `oocx/tfplan2md:latest` at the digest above

Reported command:

```console
terraform -chdir=path/to/dir/ show -json plan.tfplan \
  | docker run --rm -i -v "$(pwd):/data" \
      oocx/tfplan2md --output /data/plan.md
```

The same startup failure was reproduced directly against the immutable digest on
Docker Desktop 29.8.2 using QEMU emulation, without depending on Terraform input:

```console
$ docker run --rm --platform linux/arm64 \
    oocx/tfplan2md@sha256:0f834eedf44d99663aa1394f115734b3573f74a92a2ebfcb3fa4e7d398ea9edc \
    --help
$ echo $?
127
```

There was no stdout or stderr. The AMD64 variant of the same index is a control:

```console
$ docker run --rm --platform linux/amd64 \
    oocx/tfplan2md@sha256:0f834eedf44d99663aa1394f115734b3573f74a92a2ebfcb3fa4e7d398ea9edc \
    --help
tfplan2md - Convert Terraform plan JSON to Markdown
...
$ echo $?
0
```

Daemonless inspection of the ARM64 OCI application layer showed that it contains
only these entries:

```text
app/
app/tfplan2md  (30,216 bytes, executable)
```

## Root Cause

The ARM64 image contains an incomplete non-AOT publish.

Commit `c3109e1d` (`fix: disable musl arm64 AOT in Docker build`) changed only the
ARM64 publish path from NativeAOT to a self-contained apphost because ILCompiler was
failing. The current ARM64 branch explicitly sets `PublishAot=false` and
`UseAppHost=true` in [src/Dockerfile](../../../src/Dockerfile#L40-L50). A
self-contained non-AOT .NET publish is not a single executable: the apphost needs the
managed application, `.deps.json`, `.runtimeconfig.json`, hostfxr, runtime libraries,
and other files emitted into the publish directory.

The final image remains `FROM scratch` and copies only the apphost executable at
[src/Dockerfile](../../../src/Dockerfile#L56-L66). The required files and runtime
environment are therefore discarded. The published OCI layer verifies the result:
only `/app/tfplan2md` is shipped. The loader cannot start the application, so Docker
returns 127 before tfplan2md can emit diagnostics.

AMD64 is unaffected because its branch still produces a statically linked NativeAOT
executable at [src/Dockerfile](../../../src/Dockerfile#L32-L39), for which the
single-file `scratch` layout is valid.

The release workflow correctly advertises and builds both platforms at
[.github/workflows/release.yml](../../../.github/workflows/release.yml#L717-L729),
but it only pushes the resulting manifest; it does not start each platform image.

## Suggested Fix Approach

1. Add a failing ARM64 container smoke test first. Build the ARM64 image under Buildx
   and QEMU, run `--help` (or `--version`), and assert exit status 0 plus expected
   output. The test must exercise `linux/arm64`, not merely verify that a multi-arch
   build completes.
2. Retest `linux-musl-arm64` NativeAOT with the current pinned .NET 10 SDK. If the
   upstream ILCompiler failure is resolved, remove the ARM64 `PublishAot=false`
   exception and publish a static NativeAOT executable like AMD64. This preserves the
   intended `scratch` runtime and is the smallest change.
3. If NativeAOT still fails, keep the non-AOT ARM64 fallback but package it correctly:
   copy the complete publish directory and use an ARM64-compatible .NET runtime-deps
   or Alpine runtime stage that supplies the required musl loader and OS libraries.
   Do not copy only the apphost into `scratch`. Preserve the existing static
   `scratch` path for AMD64 if separate architecture-specific runtime stages are used.
4. Run the ARM64 smoke test against the final exported image, plus the existing AMD64
   Docker integration suite, so a build that succeeds but cannot start is rejected.

## Related Tests

The existing Docker integration tests belong in
`src/tests/Oocx.TfPlan2Md.TUnit/Docker/DockerIntegrationTests.cs`; they already check
that `--help` exits 0. However, their fixture invokes plain `docker build` at
`src/tests/Oocx.TfPlan2Md.TUnit/Docker/DockerFixture.cs:96`, so CI exercises only the
native AMD64 branch. That is why the ARM64 packaging defect was not detected.

The regression test should be a platform-aware container test or release-workflow
smoke step that builds with `docker buildx build --platform linux/arm64` and then runs
the resulting ARM64 image under QEMU. A test limited to manifest inspection or build
success would not catch this failure: the current broken image builds and publishes
successfully.
