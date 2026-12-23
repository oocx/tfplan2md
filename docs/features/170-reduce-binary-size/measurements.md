# Measurements: Reduce Binary Size

Old is version 1.54.1 (`9ce3cf12`), new is this branch. Sizes are in bytes.

The rework after the code review split one source file and added comments. The sections "Limits", "Run time" and "Comparison" were
measured again after it. "Release binaries" and "CI size limit" are from the workflow run before it; on `linux-musl-x64` the split
adds 64 bytes uncompressed and 392 bytes with LZMA.

## Limits for the static `linux-musl-x64` binary

Built in the Dockerfile's toolchain image with `StaticExecutable=true` and `LinkerFlavor=lld`.

| | Old | New | Change | Limit |
|---|---:|---:|---:|---:|
| Uncompressed | 7,984,896 | 5,470,688 | -31 % | 5,500,000 |
| `upx --best --lzma --all-filters` | 2,777,520 | 1,893,844 | -32 % | 2,000,000 |
| Docker image (`linux/amd64`, `--ultra-brute`) | 2,985,175 | 1,901,274 | -36 % | |

### Size after each step

| Step | Uncompressed | LZMA |
|---|---:|---:|
| Old version | 7,984,896 | 2,777,520 |
| Plain embedded tables (task 2) | 7,170,368 | 2,462,392 |
| `TextPattern` and generated patterns (tasks 3 and 4) | 6,441,824 | 2,383,532 |
| Own JSON binding, first version (tasks 5, 6 and 8) | 5,511,808 | 1,910,148 |
| One dictionary type for all record bindings | 5,469,440 | 1,892,628 |
| Plans without `resource_changes` (task 7) | 5,470,624 | 1,893,452 |
| `TextPatternParser` split into two files (rework), final | 5,470,688 | 1,893,844 |

The first version of the binding missed the uncompressed limit by 11,808 bytes. Each record type had its own
`Dictionary<string, JsonPropertyReader<T>>`, about 7 KB of native code per type. This used the second reserve of
the design. The first one, minified tables, was not needed.

### Linker map

A search of the final map for `Brotli`, `JsonSerializer`, `RegexInterpreter`, `RegexParser`, `SymbolicRegex` and
`NonBacktracking` finds one entry: `RegexParser.GroupNameFromNumber`, the number formatter that the design allows.

## Run time

Demo plan with the demo principal mapping, static `linux-musl-x64` binary, median of 30 runs after one warm-up run.
All binaries took turns on one idle machine.

| Binary | Median | Fastest | Slowest |
|---|---:|---:|---:|
| Old, unpacked | 92.9 ms | 90.4 ms | 100.0 ms |
| New, unpacked | 21.7 ms | 20.8 ms | 23.7 ms |
| Old, `upx --best` (release binaries so far) | 123.4 ms | 120.7 ms | 129.5 ms |
| Old, LZMA | 229.0 ms | 226.1 ms | 236.5 ms |
| New, LZMA (release binaries from now on) | 114.3 ms | 112.4 ms | 118.0 ms |

The new release binary starts faster than the old one although it unpacks with LZMA.

## Release binaries

Built by a temporary workflow on the release runners with the commands of `release.yml`
([run 49014364754](https://github.com/oocx/tfplan2md/actions/runs/49014364754)). The branch `size-trial/170` is deleted.
"Download" is the binary as released: old packed with `--best`, new with LZMA, macOS not packed.

| Platform | Uncompressed old | Uncompressed new | Download old | Download new | Download change |
|---|---:|---:|---:|---:|---:|
| `linux-x64` | 7,905,552 | 5,416,416 | 3,672,404 | 1,854,944 | -49 % |
| `linux-arm64` | 7,970,960 | 5,588,296 | 3,336,652 | 1,723,312 | -48 % |
| `linux-musl-x64` | 7,913,504 | 5,416,176 | 3,438,372 | 1,854,828 | -46 % |
| `linux-musl-arm64` | 8,036,408 | 5,588,208 | 3,335,792 | 1,722,576 | -48 % |
| `windows-x64` | 7,136,256 | 4,818,944 | 3,091,968 | 1,711,616 | -45 % |
| `macos-arm64` | 7,568,584 | 5,231,848 | 7,568,584 | 5,231,848 | -31 % |

`scripts/verify-release-binary.sh` passed on all six platforms, for the old and the new binary. Packed with LZMA too, the
old binaries had 2,923,824, 2,524,104, 2,729,560, 2,512,972 and 2,692,096 bytes, in the order of the table.

## CI size limit

Native ARM64 image as `docker image inspect` reports it, from the same workflow run. Each trial image adds one minimal use of
a removed component.

| Image | Size | Increase | Above the limit |
|---|---:|---:|---|
| Old version | 2,524,308 | | yes |
| **Final** | **1,734,804** | | no |
| Final with `new Regex(text)` | 1,804,632 | 69,828 | yes |
| Final with `JsonSerializer` and a source-generated context | 1,911,572 | 176,768 | yes |
| Final with `BrotliStream` | 2,026,676 | 291,872 | yes |

Limit: 1,734,804 + 69,828 / 2 = 1,769,718, rounded down to **1,760,000**.

Since 2026-12-23 the limit is 2,200,000 (Maintainer decision, fix 174), the same as on the 2.0 branch.

The check step of `pr-validation.yml` was run with these sizes in place of a real image. It passes for the final size and fails for each
trial size, and it fails for the final size when the limit is 1,700,000:

```text
::error::Native ARM64 image is 1734804 bytes, the limit is 1700000. A likely cause is a run-time regular expression, JsonSerializer or Brotli, see docs/adr-015-size-sensitive-framework-features.md. If the growth is intended, raise MAX_IMAGE_BYTES in this workflow and state the new size.
```

The same three uses in the static `linux-musl-x64` binary add 223,648, 571,072 and 895,584 bytes uncompressed, and 81,360,
201,704 and 316,928 bytes with LZMA.

## Comparison of old and new binaries

Standard output, standard error, exit code, the `--output` file and the `--unresolved-guids` file of the two native binaries are
compared, without metadata.

- **Files:** every tracked JSON file as input, for all render targets with `--debug`, from standard input, with all output options,
  and with nested and flat principal mappings. Every file is also used as a mapping file.
- **Damage:** three small plans and three mapping files, cut at every byte, with every value replaced by every other JSON type, and
  with every name repeated and written in another case.

| Group | Expected | Files | Damage | Differences |
|---|---|---:|---:|---:|
| 1 | has `resource_changes`, or the old version reports a parse error: identical | 7,420 | 6,976 | 0 |
| 2 | plan without `resource_changes`: equals the old result for a copy with an empty list | 53 | 1,416 | 0 |
| 3 | not a plan: the old version ends with `Unexpected error`, the new one with the new error | 2,048 | 27 | 0 |
| | **Runs** | **9,521** | **8,419** | **0** |

Files in group 2: `issue-113-user-reported-plan.json`, `no-resource-changes-plan.json`, `null-resource-changes-plan.json` and
the new `uat-plan.json` of this feature. 462 tracked JSON files took part.

In 69 damaged plans of group 2 the damage is a second fault, for example a `null` output change. Both versions then end with the
same error.

The comparison found one difference, fixed since: for text after a flat mapping file, the old message names the last key of the
file in its path.
