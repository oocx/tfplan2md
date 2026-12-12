# Feature: Reduce Binary Size

## Overview

The tfplan2md binary carries about 2.5 MB of .NET code that it barely uses: the native
Brotli codec, the general JSON serializer and the regular expression interpreter. The
release binaries are also packed with a weaker compression setting than the Docker
image.

The Maintainer asked: "reduce binary size - drop Brotli for embedded JSON, replace
JsonSerializer with hand-written binding, drop the regex interpreter, and use UPX --lzma
for release binaries".

The Maintainer chose these four changes after seeing a measured analysis of five size
reductions. Reports, options and exit codes stay as they are.

### Measured starting point

Version 1.54.x, static `linux-musl-x64` build in the Dockerfile's toolchain image:

| | Bytes |
|---|---:|
| Uncompressed | 7,984,896 |
| `upx --best` (release binaries today) | 3,496,856 |
| UPX with LZMA (Docker image today) | 2,787,952 |

| Change, measured alone | Uncompressed saving |
|---|---:|
| Embed the lookup tables as plain JSON instead of Brotli | 818 KB |
| Replace `JsonSerializer` | 1,021 KB |
| Drop the regex interpreter, parser and non-backtracking engine | 737 KB |

- **Why Brotli costs more than it saves:** unpacking a few small tables links the native
  encoder, decoder and dictionary, about 0.87 MB. UPX compresses the plain tables anyway.
- **The combined size is an estimate.** A throwaway prototype measured 5,194,688 bytes
  uncompressed and 1,810,492 with LZMA, but it also replaced `Console`, which is out of
  scope and saves another 108 KB uncompressed. This scope should therefore land near
  5.3 MB uncompressed and 1.9 MB with LZMA.
- **The prototype is not finished work.** It gave identical reports and exit codes in
  2,943 runs over the repository's JSON files. Unit tests, Windows, macOS and arm64 were
  not run, and JSON error messages lost their `Path: $...` part (Open Question 1).

## User Goals

- **Smaller downloads.** CI jobs that fetch the binary or pull the image on every run
  transfer less.
- **The same size benefit for every way to install.** Release binaries get the
  compression the Docker image already has. The macOS binary cannot be packed, so it
  gains from the smaller code alone.
- **No price in features.** Nobody has to change a command, a mapping file or a pipeline,
  and reports stay the same.

### Accepted trade-off

LZMA unpacks more slowly. On `examples/comprehensive-demo/plan.json`, today's binary takes
95 ms unpacked, 123 ms packed with `--best` and 229 ms packed with LZMA. The Maintainer
saw these figures and chose LZMA. The smaller code should win part of this back: dropping
the regex interpreter alone brought the unpacked run from 95 ms to 60 ms.

## Scope

### In Scope

1. **Embedded lookup tables without Brotli.** The role definitions, Graph app roles, Entra
   catalogs, AzApi documentation mappings and icon rules are embedded uncompressed. The
   binary no longer contains the Brotli codec. Every table keeps its content.
2. **No `JsonSerializer` in the shipped application.** This covers everything the
   application reads or writes through it today:
   - the Terraform plan, from a file and from standard input
   - the principal mapping file, in both its nested and its flat form
   - the embedded lookup tables and icon rules
   - the `--unresolved-guids` output file
3. **No regex interpreter in the shipped application.** This covers the icon rule and
   provider registration patterns, which are stored as strings, and the other places that
   build a regular expression at run time. All patterns are fixed in the repository. None
   come from user input. Each one keeps matching exactly what it matches today.
4. **LZMA for release binaries.** Every platform that `release.yml` packs today
   (`linux-x64`, `linux-arm64`, `linux-musl-x64`, `linux-musl-arm64`, `windows-x64`) is
   packed with LZMA.
5. **Documentation.** The UPX decision in `docs/adr-011-upx-binary-compression.md` reflects
   LZMA and its measured start-up cost. The binary size figures in `docs/architecture.md`
   (two places) and `docs/features.md` ("~5MB") show the new measured sizes.

### Out of Scope

- **Replacing LINQ and replacing `Console`.** Both were offered with the analysis and not
  chosen.
- **Packing the macOS binary.** ADR-011 excludes it because packing breaks code signing.
  `compress_with_upx: false` stays.
- **The Docker image's packing step.** `upx --ultra-brute` already gives LZMA. The image
  shrinks because the binary does.
- **Other JSON and regex facilities.** The low-level JSON reader, writer and document
  types, and regular expressions compiled at build time, may stay. Only the serializer and
  the run-time regex engine have to go.
- **Developer tools and tests.** The projects under `src/tools/` and `src/tests/` do not
  ship and may keep using `JsonSerializer` and run-time regular expressions. The embed
  generator changes only as far as item 1 needs.
- **Fixing existing defects in plan reading.** Inputs that fail today fail the same way
  afterwards (Open Question 4).
- **A permanent size guard in CI** (Open Question 3).
- **The website.** It states an image size of 2.1 MB. A correction belongs to the Web
  Designer in a separate work item.

## User Experience

There are no new or changed options. For the same input, the new version produces the same
bytes as the version before it on every output channel: the report, standard output,
standard error, the `--unresolved-guids` file and the exit code. The only expected
difference is the build and run metadata: version, commit and generation time.

What users notice:

| | Today | After |
|---|---|---|
| Download size, packed Linux and Windows binaries | packed with `--best` | smaller code, packed with LZMA |
| Download size, macOS | unpacked | smaller code, still unpacked |
| Docker image | packed with LZMA | smaller code, packed with LZMA |
| Start-up of release binaries | about 120 ms on the demo plan | slower, at most about 230 ms |

### Accepted and rejected input

The same JSON is accepted and rejected as today. These behaviours come from the current
serializer settings, so a replacement has to keep them deliberately:

- property names match regardless of upper and lower case
- unknown properties are ignored, so plans from newer Terraform and OpenTofu versions
  keep working
- missing optional properties and explicit `null` values are treated as today
- the last of several duplicate properties wins
- a value of the wrong type is an error, as is a trailing comma or a comment
- the nesting depth limit, escaped characters and non-ASCII text behave as today

### Error messages

Messages stay as they are, including the JSON path. A plan file is normally a single line,
so the path is often the only part of the message that shows where the problem is:

```text
Error: Failed to parse Terraform plan JSON: DeserializeUnableToConvertValue, System.String Path: $.resource_changes[0].address | LineNumber: 0 | BytePositionInLine: 82.
```

For a broken principal mapping file, the same text appears in the warning and, with
`--debug`, in the report:

```markdown
- Error type: JsonParseError
- Error message: Invalid JSON syntax
- Details: TrailingCommaNotAllowedBeforeObjectEnd Path: $.a | LineNumber: 0 | BytePositionInLine: 10. at line 0, column 10
```

## Success Criteria

"Before" means a build of `main` at `9ce3cf12`, the commit this branch starts from. Both
builds use the same toolchain image and machine.

### Size and start-up

- [ ] The static `linux-musl-x64` binary is at most 5,500,000 bytes uncompressed and at
      most 2,000,000 bytes packed with LZMA (Open Question 2).
- [ ] Before and after sizes of exactly this scope are measured and recorded, replacing
      the estimates above: the uncompressed and LZMA-packed binary, and the Docker image.
- [ ] The uncompressed binary is smaller than before on every other release platform
      (`linux-x64`, `linux-arm64`, `linux-musl-arm64`, `windows-x64`, `macos-arm64`).
- [ ] Run time on `examples/comprehensive-demo/plan.json` is measured before and after,
      unpacked and with LZMA. The new LZMA-packed binary is no slower than the old binary
      packed with LZMA.

### The code is gone

- [ ] The linker map (or equivalent build output) of the published binary lists no Brotli
      code, no `JsonSerializer` and no regex interpreter, regex parser or non-backtracking
      engine. This is the deciding check. The two searches below are a quick aid.
- [ ] `git grep -niE 'brotli' -- src` returns nothing. On `main` every hit is in
      `src/tools/JsonEmbedGenerator/JsonEmbedSourceGenerator.cs`.
- [ ] `git grep -niE 'JsonSerializer|JsonSerializable|JsonSourceGeneration|JsonConverter|Json\.Serialization|JsonPropertyName' -- src/Oocx.TfPlan2Md`
      returns nothing. On `main` it finds 28 files.

### Nothing else changed

- [ ] For every JSON file in the repository, the old and new binaries produce identical
      reports, standard output, standard error and exit codes, apart from version, commit
      and generation time. The runs cover all render targets, `--debug`, and principal mapping files in
      both forms.
- [ ] The `--unresolved-guids` file is byte-identical before and after, including its
      indentation and the escaping of quotes and non-ASCII text.
- [ ] Tests cover each behaviour listed under "Accepted and rejected input", for the plan
      and for the principal mapping file. The expected results come from the old version.
- [ ] Tests cover the error messages for an empty file, text that is not JSON, truncated
      JSON, a trailing comma and a value of the wrong type in a nested object. Each message
      equals the old one, including path, line and position.
- [ ] For every pattern the application used at run time before, a test shows that the
      replacement gives the same result as the .NET regex engine on matching,
      non-matching and edge-case values.
- [ ] Every embedded lookup table has the same entries as its source file.
- [ ] No file under `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/` changes.
- [ ] The full test suite passes. A test that used a removed type is moved to its
      replacement with its assertions intact. No test is deleted without a replacement.

### Release binaries

- [ ] `release.yml` packs every platform that has `compress_with_upx: true` with LZMA, and
      the macOS entry is still not packed.
- [ ] On each release platform, the final binary (packed where that applies) converts
      `examples/comprehensive-demo/plan.json` to the same report as the `linux-musl-x64`
      binary, apart from generation time and line endings. Today's release check only runs
      `--help`, which reads no JSON, so it would not notice a problem here.
- [ ] The Docker image starts and converts a plan on AMD64 and ARM64.

### Documentation

- [ ] ADR-011, `docs/architecture.md` and `docs/features.md` state the LZMA decision, the
      measured start-up cost and the measured sizes. No "~5MB" figure remains in the last
      two. On `main`, `git grep -nE '~5 ?MB' -- docs/architecture.md docs/features.md`
      finds three lines.

**UAT:** rendered output does not change. The gate still fires, because the change touches
paths in `uat_trigger_paths` (`MarkdownGeneration/`, `RenderTargets/`, `Providers/`,
`Platforms/`). The comprehensive demo report, identical before and after, is enough
evidence for it.

## Open Questions

The run continues on the stated assumption until the Maintainer answers.

1. **May JSON error messages lose the path?** This text is visible on standard error and in
   the `--debug` section of the report.

   Option A, keep the path (assumed):

   ```text
   Error: Failed to parse Terraform plan JSON: DeserializeUnableToConvertValue, System.String Path: $.resource_changes[0].address | LineNumber: 0 | BytePositionInLine: 82.
   ```

   Option B, drop the path, as the prototype did (illustrative):

   ```text
   Error: Failed to parse Terraform plan JSON: DeserializeUnableToConvertValue, System.String LineNumber: 0 | BytePositionInLine: 82.
   ```

   Option A needs extra code to track the position in the document, so it costs some of the
   saving. How much has not been measured. *Assumed: A, because B drops information users
   have today.*

2. **Are 5,500,000 bytes uncompressed and 2,000,000 bytes with LZMA the right limits?** The
   estimate is about 5.3 MB and 1.9 MB. The margin leaves room for complete error handling,
   which the prototype did not have. *Assumed: yes, for `linux-musl-x64`. If the result
   misses a limit, the Maintainer decides. No behaviour is cut to reach it.*

3. **Should CI guard the reduction?** A single new run-time regular expression or
   `JsonSerializer` call would bring back most of a removed component without anyone
   noticing. CI only fails above 10 MB for the ARM64 image, about five times the expected
   size. *Assumed: no new guard, because none was asked for. The existing limit stays.*

4. **Should a plan without `resource_changes` keep failing?** A plan with only
   `format_version` and `terraform_version` ends with
   `Unexpected error: ArgumentNull_Generic Arg_ParamName_Name, source` in a 1.54.0 build,
   the message reported in the closed issue #607.
   The new binding touches this exact spot. *Assumed: the behaviour stays the same here,
   and a fix is a separate bug work item.*
