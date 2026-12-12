# ADR-011: UPX Binary Compression for Standalone Releases

## Status

Accepted. Revised by feature 170 ([design](features/170-reduce-binary-size/design.md)): LZMA instead of
the default compression method.

## Context

tfplan2md distributes pre-built NativeAOT standalone binaries as GitHub Release assets for multiple platforms. These binaries are produced by the release workflow and are also consumed by the Homebrew tap for macOS and Linux users.

NativeAOT binaries are self-contained (they include the .NET runtime) and are typically 15–30 MB per platform (about 8 MB for version 1.54). Applying UPX compression can reduce binary sizes by approximately 50%, improving download speeds and reducing storage requirements.

UPX (Ultimate Packer for eXecutables) is a portable, open-source executable compressor that works by adding a decompressor stub to the binary. At runtime, the binary decompresses itself into memory before executing. This adds startup time on every run; see [Measured](#measured).

The question is which platforms can safely use UPX.

## Platform Compatibility Assessment

| Platform | Format | UPX Support | Applied | Reason |
|---|---|---|---|---|
| `linux-x64` | ELF x86_64 | ✅ Full | ✅ Yes | UPX 4.x has first-class ELF x86_64 support |
| `linux-arm64` | ELF ARM64 | ✅ Full | ✅ Yes | UPX 4.x supports ELF AArch64 |
| `linux-musl-x64` | ELF x86_64 (musl) | ✅ Full | ✅ Yes | Same ELF format; UPX is libc-agnostic |
| `linux-musl-arm64` | ELF ARM64 (musl) | ✅ Full | ✅ Yes | Same ELF format; UPX is libc-agnostic |
| `windows-x64` | PE64 (.exe) | ✅ Full | ✅ Yes | UPX has long-standing PE64 support |
| `macos-arm64` | Mach-O ARM64 | ❌ Excluded | ❌ No | See macOS section below |

### macOS Exclusion

UPX is explicitly **excluded** for macOS (`macos-arm64`) for the following reasons:

1. **Code signing invalidation**: UPX restructures the Mach-O binary, which invalidates any existing code signature. Modern macOS (10.15+) requires binaries from the internet to be signed.
2. **Gatekeeper quarantine**: Unsigned or tampered binaries downloaded from the internet are blocked by Gatekeeper. Users would see an "Apple cannot check it for malicious software" error or similar.
3. **Homebrew implications**: The Homebrew formula downloads and installs the macOS binary. A broken binary would silently fail or show Gatekeeper errors to all Homebrew users.
4. **Re-signing not feasible**: Resolving these issues requires an Apple Developer account and notarization, which is not currently part of the release pipeline.

The macOS binary is distributed without UPX compression. Its size (~20–30 MB) is acceptable for a one-time Homebrew install.

## Decision

Apply UPX with LZMA (`upx --best --lzma --all-filters`) to all platforms **except** `macos-arm64`.

LZMA gives clearly smaller files than UPX's default method and takes longer to unpack. The Maintainer
chose the smaller download over the faster start. `--all-filters` makes the result independent of UPX's
filter choice, which otherwise moved packed sizes by up to 180 KB between similar builds. The Docker image
already uses LZMA through `--ultra-brute`.

- UPX is installed at release time via package manager (`apt-get install upx-ucl` on Linux, `choco install upx` on Windows)
- Compression runs after the NativeAOT build, before packaging and checksum generation
- The release workflow converts the demo plan with every final binary and compares the report with the
  committed one before it uploads anything. `--help` alone reads no JSON and would miss a broken binary

### Measured

Static `linux-musl-x64` build, demo plan, median run time on one machine. The other platforms and a run
with both versions side by side are in the
[measurements of feature 170](features/170-reduce-binary-size/measurements.md).

| Version | Packing | Size in bytes | Run time |
|---|---|---:|---:|
| 1.54 | none | 7,984,896 | 95 ms |
| 1.54 | `--best` | 3,496,856 | 123 ms |
| 1.54 | `--best --lzma` | 2,779,304 | 229 ms |
| after feature 170 | none | 5,470,624 | 22 ms |
| after feature 170 | `--best --lzma --all-filters` | 1,893,452 | 115 ms |

## Consequences

### Positive

- **Smaller downloads**: ~65% reduction in binary size for Linux and Windows platforms
- **Faster CI**: Artifact upload/download in GitHub Actions is faster
- **Better user experience**: Faster `curl` downloads from GitHub Releases
- **No runtime dependencies**: UPX decompressor is embedded in the binary; no UPX required on the user's machine

### Negative

- **Startup overhead**: unpacking adds about 130 ms per run on the 1.54 binary, against about 30 ms with the default method. A smaller binary unpacks faster ([ADR-015](adr-015-size-sensitive-framework-features.md))
- **macOS excluded**: macOS users receive a larger uncompressed binary (unavoidable without code signing infrastructure)
- **Future signing**: If code signing is added for macOS in the future, UPX must not be applied to macOS even if UPX gains full Mach-O support, unless signing happens after UPX compression

### Neutral

- **No user-visible behavioral changes**: The compressed binary behaves identically to the uncompressed version
- **Checksums reflect compressed binary**: The SHA256SUMS file contains checksums of the compressed archives

## Alternatives Considered

### Alternative 1: Apply UPX to All Platforms Including macOS

**Rejected**: macOS Gatekeeper blocks unsigned/modified binaries, which would break the Homebrew formula and all direct downloads for macOS users. This is a critical distribution failure.

### Alternative 2: No Compression

**Rejected**: Binary sizes are 15–30 MB per platform. Compression to ~7–15 MB provides meaningful improvement in download time, especially for users in regions with slower internet connections or corporate proxies with bandwidth limits.

### Alternative 3: UPX Without LZMA (`--best`)

**Superseded**: used until feature 170. It starts about 100 ms faster but is 0.7 MB larger per binary.

### Alternative 4: `--ultra-brute`

**Rejected for releases**: it tries many more variants, takes much longer and was 6 KB larger than
`--best --lzma` on the 1.54 binary.

### Alternative 5: Use a Different Compression Tool

Not evaluated. UPX is the de facto standard for native binary compression, is widely trusted in the open-source ecosystem, and supports all our target ELF and PE64 formats.

## References

- UPX homepage: https://upx.github.io/
- UPX supported formats: https://upx.github.io/#features
- macOS code signing requirements: https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution
