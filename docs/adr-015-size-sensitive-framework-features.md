# ADR-015: No JSON Serializer, Run-Time Regex or Brotli in the Shipped Binary

## Status

Accepted (feature 170, [design](features/170-reduce-binary-size/design.md))

## Context

NativeAOT links only the framework code that the application can reach. Three framework components
stand out: one small call links a large, connected block of code. In version 1.54 they made up about
2.5 MB of an 8 MB binary, although tfplan2md used little of them.

Cost of adding **one minimal use** to an otherwise clean static `linux-musl-x64` build:

| Use | Uncompressed | LZMA |
|---|---:|---:|
| `new Regex(text)` or a static `Regex` method with a pattern | +223 KB | +78 KB |
| `generatedRegex.Replace(input, "string")` | +127 KB | +41 KB |
| `JsonSerializer` with a source-generated context | +576 KB | +201 KB |
| `BrotliStream` | +888 KB | +324 KB |

The components come back unnoticed, because each of these calls looks harmless in a review. Trimming
and AOT analysis do not warn about size.

## Options Considered

### Option A: Keep the components, optimise elsewhere

- **Pro:** familiar framework code, no own parser code.
- **Con:** compiler and linker flags are already set. The other measured candidates, LINQ and `Console`,
  touch most files and were not chosen by the Maintainer. Rejected.

### Option B: Remove them once, without a rule

- **Pro:** no constraint on later work.
- **Con:** one new call brings most of a component back, and nobody notices. Rejected.

### Option C: Remove them and keep them out with a rule and a CI size limit (selected)

- **Pro:** the saving lasts. The limit is one number on an artifact CI builds anyway.
- **Con:** tfplan2md owns a JSON binding and a small pattern matcher, and has to test both.
- **Con:** a feature that legitimately grows the binary has to raise the limit.

## Decision

Code under `src/Oocx.TfPlan2Md/` follows these rules. Tools and tests do not ship and are free.

| Need | Use | Do not use |
|---|---|---|
| Read JSON into records | `JsonBindingReader` | `JsonSerializer`, `JsonSerializerContext`, `JsonConverter` |
| Inspect arbitrary JSON | `JsonDocument`, `JsonElement` | `JsonNode` (its API depends on serializer types) |
| Write JSON | `Utf8JsonWriter` | `JsonSerializer` |
| Fixed pattern in code | `[GeneratedRegex]` | `new Regex`, static `Regex` methods with a pattern |
| Replace matches | `Replace` with a `MatchEvaluator` | `Replace` with a replacement string |
| Pattern stored as data | `TextPattern` through `MatchPattern` | `new Regex` |
| Embedded data | plain bytes; UPX compresses the binary | `BrotliStream` or other compression streams |

PR Validation fails when the native ARM64 image exceeds its size limit. In 1.x the limit sat just above the
measured size, below the size with any one component added back. In 2.0 the limit is 3,525,000 bytes (Maintainer decision of 2026-12-27, feature 171), about half above the measured size, so it does not find a returned component; compare the size that PR Validation prints with the last run. If a change grows the binary for a good
reason, the same pull request raises the limit and states the new size.

## Consequences

- The uncompressed binary is about a third smaller, and start-up is faster: no regular expression is
  parsed or interpreted at run time.
- `TextPattern` supports a documented subset and rejects everything else. A test compares every
  registered pattern with the .NET engine.
- `JsonBindingReader` reproduces the error texts of `JsonSerializer`, including path, line and byte.
  Recorded results from version 1.54 protect this.
- A new property in the plan model needs an entry in the binding, not only an attribute.
- `Parsing` no longer references `Platforms`, so that exemption in the
  [architecture rules](architecture-rules.md) is gone.
