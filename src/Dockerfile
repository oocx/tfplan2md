# syntax=docker/dockerfile:1
# The SDK digest is a multi-architecture manifest (linux/amd64, linux/arm/v7,
# linux/arm64). Obtain a refreshed digest with:
# docker buildx imagetools inspect mcr.microsoft.com/dotnet/sdk:10.0-alpine
ARG TARGETARCH

# AMD64 retains its static NativeAOT executable. Building on TARGETPLATFORM
# makes the native toolchain match the x64 output and keeps the runtime scratch.
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:0294f285d062afacc8b5f6d7febb0cd4ee879320e5585fa15f2f4ebf1feb9ba7 AS build-amd64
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
RUN dotnet publish src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj \
    -c Release \
    -r linux-musl-x64 \
    --self-contained true \
    -o /app/publish \
    -p:StaticExecutable=true \
    -p:LinkerFlavor=lld
RUN upx --ultra-brute /app/publish/tfplan2md

# Cross-publish the ARM64 managed fallback from BUILDPLATFORM. ILCompiler 10.0.15
# still fails under QEMU, so this deliberately emits the complete self-contained
# managed publish directory instead of an incomplete apphost-only image.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:0294f285d062afacc8b5f6d7febb0cd4ee879320e5585fa15f2f4ebf1feb9ba7 AS build-arm64
WORKDIR /workspace
COPY . .
RUN dotnet publish src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj \
    -c Release \
    -r linux-musl-arm64 \
    --self-contained true \
    -o /app/publish \
    -p:PublishAot=false \
    -p:UseAppHost=true

# NativeAOT needs no shared libraries, so AMD64 remains a minimal scratch image.
FROM scratch AS runtime-amd64
COPY --from=build-amd64 /app/publish/tfplan2md /app/tfplan2md

# The ARM64 apphost needs musl and the entire managed self-contained publish output.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-alpine@sha256:52a2a345be27cc05c35f20bdcb4fa7cdfe9dac0ee7d8b8cd9114d2a44a96b7f5 AS runtime-arm64
COPY --from=build-arm64 /app/publish/ /app/

# Select the runtime matching Docker Buildx's target architecture. BuildKit only
# evaluates the stage on this dependency path, avoiding ARM64 AOT under QEMU.
FROM runtime-${TARGETARCH} AS runtime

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
