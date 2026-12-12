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
