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
reductions. At the specification gate the Maintainer added two items: a CI limit that
protects the result, and a fix for plans without `resource_changes`, which have failed
since 1.54.0. Apart from that fix, reports, options and exit codes stay as they are.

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
  not run, and JSON error messages lost their `Path: $...` part, which has to stay.

## User Goals

- **Smaller downloads.** CI jobs that fetch the binary or pull the image on every run
  transfer less.
- **The same size benefit for every way to install.** Release binaries get the
  compression the Docker image already has. The macOS binary cannot be packed, so it
  gains from the smaller code alone.
- **No price in features.** Nobody has to change a command, a mapping file or a pipeline,
  and reports stay the same.
- **Output-only plans work again.** Terraform leaves out `resource_changes` when a plan
  changes no resource. Such a plan should give a report, not an internal error.
- **A wrong file is noticed.** Someone who passes a state file by mistake is told so, and
  does not get a report that says "No changes".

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
5. **A CI limit that protects the size.** PR Validation already fails when the native ARM64
   image exceeds 10,000,000 bytes. That limit drops to just above the new measured size, so
   that bringing back any one of the three removed components fails the build.
6. **Plans without `resource_changes`.** A plan that omits `resource_changes` or sets it to
   `null` renders as if the list were empty. Other JSON files without `resource_changes`
   are rejected with a clear error. The exact rules are under User Experience.
7. **Documentation.** The UPX decision in `docs/adr-011-upx-binary-compression.md` reflects
   LZMA and its measured start-up cost. The binary size figures in `docs/architecture.md`
   (two places) and `docs/features.md` ("~5MB") show the new measured sizes. The "Terraform Compatibility" section in
   `docs/features.md` describes when a file without `resource_changes` is accepted.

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
- **Other changes to which input is accepted.** This includes two cases close to item 6. A
  file that has a `resource_changes` list is read as it is today, without new checks. A
  resource change without `actions` still ends in an error: up to 1.53.0 it was dropped
  without a word, which could hide a real change.
- **The website.** It states an image size of 2.1 MB. A correction belongs to the Web
  Designer in a separate work item.

## User Experience

There are no new or changed options. For the same input, the new version produces the same
bytes as the version before it on every output channel: the report, standard output,
standard error, the `--unresolved-guids` file and the exit code. There are two expected
differences:

- the build and run metadata: version, commit and generation time
- input without `resource_changes`, as described in the next section

What users notice:

| | Today | After |
|---|---|---|
| Download size, packed Linux and Windows binaries | packed with `--best` | smaller code, packed with LZMA |
| Download size, macOS | unpacked | smaller code, still unpacked |
| Docker image | packed with LZMA | smaller code, packed with LZMA |
| Start-up of release binaries | about 120 ms on the demo plan | slower, at most about 230 ms |
| Plan without `resource_changes` | `Unexpected error: ...` | a report |
| State file or other JSON file that is not a plan | `Unexpected error: ...` | an error that says what is wrong |

### Input without `resource_changes`

**Background.** Issue #607 reported a plan that changes only outputs and therefore has no
`resource_changes`. The fix in 1.37.3 treated a missing or `null` list as empty, for every
JSON object. Version 1.53.0 still works that way, but it also turns a state file into a
report that says "No changes". In 1.54.0 the new identity index (feature 147) reads the
list without that protection, so every such file fails again. The tests added in 1.37.3
did not notice, because they build the report without the identity index.

**Rules.** They apply when the input is a JSON object whose `resource_changes` is missing or
`null`, read from a file or from standard input:

1. The input is a **plan** if both of these are true:
   - `format_version` and `terraform_version` are non-empty strings
   - at least one section that only a plan contains is present and not `null`:
     `planned_values`, `configuration`, `output_changes`, `resource_drift`,
     `relevant_attributes`, `prior_state`, `action_invocations`,
     `deferred_action_invocations`, `applyable`, `complete` or `errored`
2. A plan gives exactly the report that the same file gives with `"resource_changes": []`,
   and exit code 0. Outputs, drift and the warnings for errored, incomplete or not
   applyable plans appear as usual.
3. Anything else is **not a plan**. tfplan2md writes the error below to standard error,
   nothing to standard output, and exits with code 1. It does not create or change the
   `--output` file or the `--unresolved-guids` file.

A JSON syntax error or a value of the wrong type is still reported first, with today's
message. `"resource_changes": {}` is such a wrong type, not a missing list.

Plans written by Terraform and OpenTofu meet rule 1, because they always contain
`planned_values`, even when nothing changes. These files do not meet it:

| Input | Why it is not a plan |
|---|---|
| `terraform show -json` without a plan file | has `values`, but no plan section |
| the state file itself (`terraform.tfstate`) | no `format_version`, no plan section |
| `terraform providers schema -json`, `terraform validate -json` | no plan section |
| `package.json`, `{}` and other unrelated files | no version fields |
| only `format_version` and `terraform_version` | no plan section: could be an empty state |

An output-only plan then renders like this (the same content as in 1.53.0):

```markdown
## Summary

No changes

## 📤 Outputs

| Change | Name | Description | Sensitive | Value |
| ------ | ---- | ----------- | --------- | ----- |
| ➕ | `my_output` |  | No | `value` |
```

The error for a file that is not a plan:

```text
Error: The input is not a Terraform plan: it has no 'resource_changes' and no other plan section. Create the input with 'terraform show -json <plan file>'.
```

### Accepted and rejected input

Apart from the rules above, the same JSON is accepted and rejected as today. These behaviours come from the current
serializer settings, so a replacement has to keep them deliberately:

- property names match regardless of upper and lower case
- unknown properties are ignored, so plans from newer Terraform and OpenTofu versions
  keep working
- missing optional properties and explicit `null` values are treated as today
- the last of several duplicate properties wins
- a value of the wrong type is an error, as is a trailing comma or a comment
- the nesting depth limit, escaped characters and non-ASCII text behave as today

### Error messages

Existing messages stay as they are, including the JSON path. A plan file is normally a single line,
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
      most 2,000,000 bytes packed with LZMA.
- [ ] Before and after sizes of exactly this scope are measured and recorded, replacing
      the estimates above: the uncompressed and LZMA-packed binary, and the Docker image.
- [ ] The uncompressed binary is smaller than before on every other release platform
      (`linux-x64`, `linux-arm64`, `linux-musl-arm64`, `windows-x64`, `macos-arm64`).
- [ ] Run time on `examples/comprehensive-demo/plan.json` is measured before and after,
      unpacked and with LZMA. The new LZMA-packed binary is no slower than the old binary
      packed with LZMA.

### CI size limit

- [ ] The size check in PR Validation uses a limit just above the measured size of the
      artifact it checks, the packed native ARM64 build. The 10,000,000 byte limit is gone.
- [ ] The limit would catch each removed component on its own. For each of the three
      (Brotli, `JsonSerializer`, the run-time regex engine), a trial build that uses it
      again is measured on the artifact CI builds and exceeds the limit. The measured sizes
      and the chosen limit are recorded in the work item.
- [ ] When the check fails, its message shows the size and the limit and names the likely
      cause: a run-time regular expression, `JsonSerializer` or Brotli.

### The code is gone

- [ ] The linker map (or equivalent build output) of the published binary lists no Brotli
      code, no `JsonSerializer` and no regex interpreter, regex parser or non-backtracking
      engine. This is the deciding check. The two searches below are a quick aid.
- [ ] `git grep -niE 'brotli' -- src` returns nothing. On `main` every hit is in
      `src/tools/JsonEmbedGenerator/JsonEmbedSourceGenerator.cs`.
- [ ] `git grep -niE 'JsonSerializer|JsonSerializable|JsonSourceGeneration|JsonConverter|Json\.Serialization|JsonPropertyName' -- src/Oocx.TfPlan2Md`
      returns nothing. On `main` it finds 28 files.

### Nothing else changed

- [ ] The old and new binaries are compared on every JSON file in the repository, across
      all render targets, with `--debug`, and with principal mapping files in both forms.
      Version, commit and generation time are ignored. Each run falls into one group:

  | Input | Expected result |
  |---|---|
  | has `resource_changes`, or fails to parse in the old version | report, standard output, standard error and exit code identical |
  | no `resource_changes`, is a plan | new result equals the old version's result for a copy of the file with `"resource_changes": []`, exit code 0 |
  | no `resource_changes`, is not a plan | old version: `Unexpected error`, exit code 1. New version: the new error, exit code 1, no report |

  The comparison reports the number of runs per group and lists the files in the second
  group. No run is skipped or left out of the count. On `main`, three tracked files are
  expected there: `no-resource-changes-plan.json`, `null-resource-changes-plan.json` and
  `issue-113-user-reported-plan.json`. About 240 tracked files are not plans.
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

### Plans without `resource_changes`

- [ ] Tests run the complete command, not only the report builder, because the 1.37.3 tests
      missed the regression that way. At least one test fails before the fix.
- [ ] The three plan files named above and a minimal no-change plan (`planned_values`,
      `configuration`, no `resource_changes`) give the same report as with
      `"resource_changes": []`.
- [ ] A plan without `resource_changes` and with `"errored": true` shows the errored warning.
- [ ] Every row of the "not a plan" table has a test: exit code 1, the new error on standard
      error, nothing on standard output, and an existing `--output` file left unchanged.
- [ ] A missing list and `"resource_changes": null` behave the same.
- [ ] A resource change without `actions` still ends with exit code 1 and no report.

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
- [ ] "Terraform Compatibility" in `docs/features.md` states the plan rule and that other
      JSON files are rejected.

**UAT:** the gate fires, because the change touches paths in `uat_trigger_paths`
(`MarkdownGeneration/`, `RenderTargets/`, `Providers/`, `Platforms/`). Two reports are
enough evidence: the comprehensive demo, identical before and after, and an output-only plan
without `resource_changes`, which fails before and renders after.

## Decisions

Made by the Maintainer at the specification gate on 2026-12-12:

1. **JSON error messages keep the path.** The prototype dropped it. The extra code this needs
   is accepted as part of the size limits.
2. **The size limits are 5,500,000 bytes uncompressed and 2,000,000 bytes with LZMA** for the
   static `linux-musl-x64` binary. If the result misses a limit, the Maintainer decides. No
   behaviour is cut to reach it.
3. **CI guards the reduction.** The existing size limit drops to just above the new measured
   size.
4. **Plans without `resource_changes` are fixed here**, and a file that is not a plan must not
   look like a plan without changes.

Follow-up choices made in this specification for decision 4, each taking the safer option:

- A file with only the two version fields is rejected, because it could be an empty state.
  Up to 1.53.0 it gave a "No changes" report.
- State files and unrelated JSON files are rejected. Up to 1.53.0 they also gave a "No
  changes" report.
- A resource change without `actions` is still an error. The 1.37.3 fix treated it as "no
  change".
