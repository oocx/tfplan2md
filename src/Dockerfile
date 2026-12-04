# syntax=docker/dockerfile:1
# The SDK digest is a multi-architecture manifest (linux/amd64, linux/arm/v7,
# linux/arm64). Obtain a refreshed digest with:
# docker buildx imagetools inspect mcr.microsoft.com/dotnet/sdk:11.0-alpine
ARG TARGETARCH
ARG BUILDARCH

# Native static NativeAOT build for the target platform (AMD64 on x64 hosts,
# ARM64 on native ARM64 runners/hosts). Produces a single UPX-compressed binary
# that runs directly in a minimal scratch image.
FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine@sha256:52556c0fb9d0f609ae9aeab9efeeba96f4acc2f7038f7696f2235ccbdbb8e290 AS build-aot
ARG TARGETARCH
WORKDIR /workspace
COPY . .

# Versions are pinned for reproducibility against Alpine 3.24. Refresh with:
# docker run --rm <base-image> sh -c \
#   "apk info -v upx clang lld build-base zlib-dev linux-headers bash"
RUN apk add --no-cache \
    upx=5.2.0-r0 \
    clang=22.1.3-r2 \
    build-base=0.5-r4 \
    zlib-dev=1.4-r0 \
    linux-headers=7.0.0-r1 \
    bash=5.3.9-r1 \
    lld=22.1.3-r0
RUN case "$TARGETARCH" in \
      amd64) RID=linux-musl-x64 ;; \
      arm64) RID=linux-musl-arm64 ;; \
      *) echo "Unsupported TARGETARCH: $TARGETARCH" >&2; exit 1 ;; \
    esac && \
    dotnet publish src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj \
      -c Release \
      -r "$RID" \
      --self-contained true \
      -o /app/publish \
      -p:StaticExecutable=true \
      -p:LinkerFlavor=lld
RUN upx --ultra-brute /app/publish/tfplan2md

# Cross-publish fallback when building linux/arm64 on an amd64 host under QEMU.
# ILCompiler still fails under QEMU, so cross-builds emit the complete
# self-contained managed publish on Alpine runtime-deps. Release CI builds
# linux/arm64 natively on ubuntu-24.04-arm using build-aot above.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0-alpine@sha256:52556c0fb9d0f609ae9aeab9efeeba96f4acc2f7038f7696f2235ccbdbb8e290 AS build-arm64-cross
WORKDIR /workspace
COPY . .
RUN dotnet publish src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj \
    -c Release \
    -r linux-musl-arm64 \
    --self-contained true \
    -o /app/publish \
    -p:PublishAot=false \
    -p:UseAppHost=true

# NativeAOT needs no shared libraries, so native builds remain a minimal scratch image.
FROM scratch AS runtime-aot
COPY --from=build-aot /app/publish/tfplan2md /app/tfplan2md

# The QEMU cross-build ARM64 fallback needs musl and the entire managed publish output.
FROM mcr.microsoft.com/dotnet/runtime-deps:11.0-alpine@sha256:5597d4a0c9ea3fb84fc210333013d761fc350d5925fc9042f62992675e15b58b AS runtime-arm64-cross
COPY --from=build-arm64-cross /app/publish/ /app/

FROM runtime-aot AS runtime-amd64-amd64
FROM runtime-aot AS runtime-arm64-arm64
FROM runtime-aot AS runtime-arm64-amd64
FROM runtime-arm64-cross AS runtime-amd64-arm64

# Select the runtime matching BUILDARCH and TARGETARCH. BuildKit only evaluates
# stages on the active dependency path, avoiding ARM64 AOT under QEMU.
FROM runtime-${BUILDARCH}-${TARGETARCH} AS runtime

LABEL org.opencontainers.image.source="https://github.com/oocx/tfplan2md" \
      org.opencontainers.image.url="https://github.com/oocx/tfplan2md" \
      org.opencontainers.image.title="tfplan2md" \
      org.opencontainers.image.description="Convert Terraform plan JSON to readable Markdown" \
      org.opencontainers.image.licenses="MIT"

WORKDIR /app

# Fail the image build when the target-platform container cannot start.
RUN ["/app/tfplan2md", "--help"]

USER 1654

ENTRYPOINT ["/app/tfplan2md"]
