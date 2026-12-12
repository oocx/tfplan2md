# Work Protocol: 170-reduce-binary-size

**Work Item:** `docs/features/170-reduce-binary-size/`
**Workflow Type:** feature
**Created:** 2026-12-12

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-12
- **Summary:** Wrote the specification for reducing the binary size: embedded JSON without Brotli, no JsonSerializer, no run-time regex engine, and LZMA packing for release binaries, with unchanged reports, input handling and error messages. Recorded four open questions, one of them visible in the output. No mock-up: rendered output does not change.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/specification.md
- **Problems Encountered:** scripts/next-issue-number.sh ran for several minutes in this shallow clone because it fetches all copilot/* branches. Used the number cached by the session hook (170) and confirmed with git ls-remote that no 17x branch existed. The combined size of exactly this scope has not been measured, so the size limits rest on an estimate.
- **Cost:** unavailable (harness reported no usage for the background subagent)
- **Cost:** 145k tokens, 9 min
- **Cost:** 187k tokens, 11 min (spec revision after the gate)

### Architect

- **Date:** 2026-12-12
- **Summary:** Designed the reduction: one forward-only JSON reader that tracks the path, an NFA matcher for string patterns, generated regular expressions for fixed patterns, unchanged table bytes, the plan rule in the parser, LZMA packing, a release check against a committed report and a rule for the CI limit. Test plan, UAT plan and 12 tasks included. Architecture not contested. Throwaway builds of this scope: 5,413,408 bytes uncompressed and 1,882,420 with LZMA, without path tracking.
- **Artifacts Produced:** docs/features/170-reduce-binary-size/design.md, docs/adr-015-size-sensitive-framework-features.md, docs/adr-011-upx-binary-compression.md
- **Problems Encountered:** Exactly this scope is larger than the specification's estimate (5.41 MB instead of 5.3 MB), so only 86 KB are left below the uncompressed limit for path tracking. The analysis matcher was 32 ms slower than needed and wrong for values with a line break. The first container build spent about 8 minutes restoring packages.
- **Cost:** 312k tokens, 30 min
