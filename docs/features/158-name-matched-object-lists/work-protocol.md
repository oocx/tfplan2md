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

### Developer

- **Date:** 2026-12-02
- **Summary:** Implemented all 21 design tasks: TerraformKeyPath, EscapeAttributePath/EncodeKeyedPathText, NamedListAlignment (+Qualifier, Flattener) with keyed Name and indexed SourcePath (ADR-012), per-side sensitivity/after_unknown, order rows, NamedElementTree, grouped generic table (layout B), element summaries (G10), parent-child pruning, Bitbucket em-space, U1/U2 hiding in classic firewall, NSG, Azure DevOps and inline child tables, nested-block reference index, FormatItemListDiff, DefaultResourceRenderer excludePath hook, and the azurerm_firewall_policy_rule_collection_group template (T1). ~150 new tests; full suite green except the pre-existing Docker lint timeout (see problems). Docs updated: docs/features.md (new Feature 158 section, supported-resources table, firewall unchanged-rule text, CLI option text), docs/architecture.md (pipeline, ADR-012 decision row, components, file tree), docs/report-style-guide.md (element groups, rule collection sections, unchanged items), README.md (feature bullets, template list, option text, example), CLI help text. Skipped docs/testing-strategy.md (no new test patterns). Demo artifacts regenerated after the final code commit. UAT: uat-plan.json (10 resources per design incl. drift), uat-plan.md (defaults) and uat-plan-show-unchanged.md (--show-unchanged-values), both markdownlint-clean. Suggested uat-run.sh instructions — uat-plan.md: in azurerm_application_gateway.main check one ➕ listener app-private-http, one 🔄 app-argocd-http, unchanged listeners hidden, rename shown as ❌ rule-argocd + ➕ rule-argocd-v2, frontend_port 🔀 order changed row, masked password, api|v2 <beta> header/summary/large-value heading intact, &emsp; indentation visible; in the WAF policy check indexed match_conditions rows inside the custom_rules group and the keyed large-value heading; in rcg a_to_b check NAT→network→application order, priority 170 → 175 with 'No rule changes.', merged Source/Destination with 🌐/🆔/📄/🏷️/📚 markers, (known after apply: azurerm_ip_group.new_a/new_b), http_headers lines in Description, per-item -/+ lines (coloured on Azure DevOps); created/deleted groups have no Change column; NSG/classic firewall/variable group show only changed items; azurerm_lb.dup keeps indexed rows; drift lists only http_listener["app-manual-http"] paths. uat-plan-show-unchanged.md: ⏺️ elements, rules, collections and table rows appear and changed elements show unchanged attributes.
- **Artifacts Produced:** src/ (see commit 3c8f1222), docs/features.md, docs/architecture.md, docs/report-style-guide.md, README.md, artifacts/*.md, examples/*/*.md, docs/features/158-name-matched-object-lists/design.md, docs/features/158-name-matched-object-lists/uat-plan.json, docs/features/158-name-matched-object-lists/uat-plan.md, docs/features/158-name-matched-object-lists/uat-plan-show-unchanged.md, docs/features/158-name-matched-object-lists/state.json
- **Problems Encountered:** Lint_AllTestPlans_PassAllRules (Docker markdownlint over ~120 plans) times out at its 2-minute limit in this environment, also with the two new plans removed, so it is pre-existing and environmental; new and changed snapshots and UAT reports were linted directly with markdownlint-cli2 (clean; the Bitbucket snapshot lacks a final newline because BitbucketMarkdownPostProcessor trims it, pre-existing). scripts/update-test-snapshots.sh deletes InlineRelevantAttributeSnapshotTests snapshots (relevant-attrs-*.md) without regenerating them; restored from git (workflow tooling gap). The first summary implementation changed Azure AD member counts when hiding unchanged members; fixed by keeping hidden rows for the count. AttributeChangeModel.SourcePath is an init property defaulting to Name instead of 'required' (design section 3) to avoid touching ~30 construction sites; behaviour is as designed. Several coupling suppressions (CA1506) were needed for the alignment, the collection walker and the template builders. Website docs (website/src) mention --show-unchanged-values and may need a Web Designer update. Tests were largely written alongside rather than strictly before the code.

### Code Reviewer

- **Date:** 2026-12-02
- **Summary:** Reviewed origin/main..HEAD against specification and design. Verdict: REWORK. Findings: 0 Blocker, 4 Major, 4 Minor, 1 Suggestion.
- **Artifacts Produced:** docs/features/158-name-matched-object-lists/code-review.md
- **Problems Encountered:** reviewer: same-family-fallback (Claude CLI reached daily usage limit; Gemini subagent reviewing)
