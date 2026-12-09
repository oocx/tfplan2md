# Work Protocol: 167-rendering-fixes

**Work Item:** `docs/issues/167-rendering-fixes/`
**Workflow Type:** fix
**Created:** 2026-12-09

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-09
- **Summary:** Reproduced and root-caused #715 (musl main-thread stack bounds break the NativeAOT stack guard; a prototype running the workflow on a 16 MB thread fixes it: 0/40 against 17/20 failures), #716 (list-level sensitivity disables name matching; AzDO factories do not set ChangedAttributesSummary) and #706 (per-resource headings are siblings under the module H3; full emitter inventory; Maintainer chose all headings, keep levels, add module-relative address).
- **Artifacts Produced:** docs/issues/167-rendering-fixes/analysis.md; state.json; work-protocol.md
- **Problems Encountered:** Claude Code refused the subagent's Write of analysis.md twice ('Subagents should return findings as text, not write report files'); with Maintainer approval the driver wrote it verbatim from the handback, with the third #706 answer applied. wp-append.sh cannot record answers to open questions, so the Maintainer's three #706 answers are recorded in analysis.md only.
- **Cost:** 175k tokens, 24 min
