# Work Protocol: 158-name-matched-object-lists

**Work Item:** `docs/features/158-name-matched-object-lists/`
**Workflow Type:** feature
**Created:** 2026-12-02

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-02
- **Summary:** Specified name-based matching of nested object lists in generic tables, summaries, large values and drift (#677, layout B), a resource-specific template for azurerm_firewall_policy_rule_collection_group (#676, layout T1), and hiding unchanged items by default in existing resource-specific item tables. Produced layout-options.html mock-ups for the Maintainer's layout choice. Recorded 7 assumptions as open questions.
- **Artifacts Produced:** docs/features/158-name-matched-object-lists/{specification.md,layout-options.html,state.json,work-protocol.md}
- **Problems Encountered:** git push of the reserved branch was denied by the agent permission system; the Maintainer pushed it. Layout question (Q3) needed a mock-up round trip with the Maintainer before the specification could be written.

### Architect

- **Date:** 2026-12-02
- **Summary:** Designed name matching as a single alignment step at flatten time (ADR-012, option A of three): rows get name-keyed Name plus indexed SourcePath for all registry, sensitivity and after_unknown lookups; an element skeleton on ResourceChangeModel feeds an on-demand NamedElementTree used by the grouped generic table, summaries and the firewall policy RCG template; drift follows automatically. Specified the AzureRM template (T1 layout, merged cells, nested-block references for known-after-apply), hiding unchanged items in existing tables, test matrix for every success criterion, UAT plan, and 21 ordered tasks. arch_contested=false; 7 assumptions logged as open questions.
- **Artifacts Produced:** docs/features/158-name-matched-object-lists/design.md, docs/adr-012-name-keyed-attribute-paths.md, state.json
- **Problems Encountered:** Spec cites feature 127 for known-after-apply references; the actual feature is 102 (noted in design). Existing path parsers (SensitivityHelper.GetHierarchicalPaths) split on '.', so the design keeps all sensitivity/unknown lookups on per-side indexed paths to avoid leaks with names containing dots.
