# Work Protocol: 166-drift-noise-reduction

**Work Item:** `docs/features/166-drift-noise-reduction/`
**Workflow Type:** feature
**Created:** 2026-12-06

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-06
- **Summary:** Specified Feature 166 (Drift Noise Reduction), bundling #683 (classify drift on azurerm NSG security_rule / route table route / VNet subnet inline collections against managed child resources in prior_state: ⚠️ not-managed/differs elements first, 🔁 matching elements grouped last) and the remaining part of #669 (proposal 3: group null -> value scalar drift per type and path as 📖 likely provider read-back). Found that #669 proposals 1 and 2 already shipped in Feature 145, and that 145's value-inclusive grouping key leaves read-back noise (distinct after values) ungrouped; verified current output by rendering a probe plan with tfplan2md 1.52.0. Recorded 7 open questions (4 visible, with output examples in the spec). No HTML mock-up: neither trigger applied (not requested; output reuses the existing collapsed drift-entry pattern).
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/specification.md, docs/features/166-drift-noise-reduction/state.json, docs/features/166-drift-noise-reduction/work-protocol.md
- **Problems Encountered:** Maintainer request described #669 as grouping plus configurable drift, but both shipped in Feature 145; scope reconciled to #669 proposal 3 and recorded as an open question. Conflicts with Feature 145's decision (different value transitions not grouped) and Feature 148 (collection drift never combined across resources) recorded as visible questions.
- **Cost:** 694k tokens, 16 min (108k spec + 159k HTML preview + 207k scope revision + 220k Q9 JSON file at spec gate)
