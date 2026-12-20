# Interactive HTML report prototype

Explore how a reviewer can understand a Terraform plan faster in a self-contained HTML report attached to a pull request. Keep this note short enough to read at the start of every session.

## Current handoff

- **2026-12-17** — Added 10 independent review experiments (**34 total** in the gallery) exploring scale triage (1,247-resource fingerprinting, multi-axis pivot/treemap), runtime consequences (apply choreography timeline, live packet & IAM policy evaluator, `count` index-shift & `after_unknown` ripples, stateful DB operational interlocks), and hidden semantics/workflow (Base64/Cron/PEM/escaped-JSON decoder, missing `moved {}` detector, capacity/cost envelope, and a keyboard-first PR audit cockpit). All 34 examples remain exploratory proposals separate from maintainer decisions.
- **Try** — Select **10 new ideas** ([`#new-ideas`](plan-review.html#new-ideas)) in the header bar. Try **Packet & IAM simulator** (`#idea-packet-iam`) on the default probe to see how simulation catches the real `snet-db` (`10.1.20.0/24`) vs `allow-dns` (`10.1.2.0/24`) mismatch in the demo plan. Try **Change fingerprinting** (`#idea-fingerprint`) to collapse 1,243 bulk updates and isolate 4 outliers, **Apply choreography** (`#idea-choreography`) to scrub the outage window and fixed-name trap, and **Keyboard review cockpit** (`#idea-review-cockpit`) to audit all 38 live demo sections with `J`/`K`/`A`/`F` hotkeys.
- **Scope** — Self-contained HTML/CSS/SVG/JS in [plan-review.html](plan-review.html) with zero external libraries or network calls. Synthetic multi-cloud scenarios (AWS EKS/RDS/IAM/ALB/KMS/S3, Kubernetes PVC/Helm, Cron, PEM) are explicitly badged as synthetic and paired with plan JSON extracts; five new studies also wire live data or links directly from the comprehensive demo (`#r0–#r37`) and `azuredevops-feature-096`. All 24 earlier experiments, 4 report layouts, 4 themes, IP trace, and no-JS fallback remain intact.
- **Evidence** — Verified in local headless Chromium (`.tmp/new-experiments-qa.cjs` and `.tmp/arch-qa.cjs`): strict 100% parity against baseline on all 564 table cells, 182 headers, 38 summaries, 3 code blocks and 8 links (JS on and JS off); all 34 studies render with zero console/page errors, zero external requests, zero XSS on untrusted input, and zero horizontal overflow at widths 320–1460px across light and Night themes. Screenshots visually inspected in `.tmp/new-exp-shots/`.
- **Next review** — Decide which deterministic plan-JSON-only analyses (especially `count` index-shift detection, missing `moved {}` pairing, structural change fingerprinting, and non-sensitive Base64/Cron/JSON decoding) belong in the shared C# semantic model so both Markdown and HTML renderers benefit.

## Reading the architecture diagrams

The [Azure DevOps plan](../../examples/azuredevops/terraform_plan.json) contains 13 distinct resource and output field references in its configuration, after excluding input variables and collapsing duplicate resource traversals. The pipeline diagram shows a subset. Arrows run from a referenced value to its consumer. Select a node for exact field paths, or **All field references** for the full selection. These references cannot establish Terraform’s execution schedule.

The [second Azure DevOps plan](../../examples/azuredevops/terraform_plan2.json) changes which project supplies the variable group’s `project_id`. Its `replace_paths` names that field. The overlay compares two independent fixtures. A single plan would need separate evidence of the prior configuration to show a removed expression reference.

The [comprehensive plan](../../examples/comprehensive-demo/plan.json) includes only one resource-to-resource configuration reference, from the membership’s `group_object_id` expression to the group. The module tree uses Terraform addresses and counts [report](../../artifacts/comprehensive-demo.md) sections, including grouped children within their parent section. The Azure view groups selected resources by resource group name, role scope and vault ID. Neither address nesting nor a shared name proves a dependency.

## Gallery guide

| Review question | Examples |
| --- | --- |
| What depends on what? | [Dependency graph](plan-review.html#idea-dependencies), [changed references](plan-review.html#idea-rewire), [output lineage](plan-review.html#idea-lineage) |
| How is the project organized? | [Module tree](plan-review.html#idea-modules), [Azure architecture](plan-review.html#idea-scopes), [membership ownership](plan-review.html#idea-membership) |
| What content changes in a deployment? | [Release variables](plan-review.html#idea-release), [JSON and XML paths](plan-review.html#idea-policy), [four text diff layouts](plan-review.html#idea-words), [visible and masked fields](plan-review.html#idea-secrets) |
| Who has access and what is the evidence? | [Access matrix](plan-review.html#idea-grants), [name provenance](plan-review.html#idea-identity), [scanner findings vs planned values](plan-review.html#idea-findings), [vault contents by ID](plan-review.html#idea-vaults) |
| How do resources compare? | [Tag coverage](plan-review.html#idea-tags), [retention ruler](plan-review.html#idea-retention), [storage portfolio](plan-review.html#idea-storage), [unknown vs sensitive values](plan-review.html#idea-unknown) |
| What should I verify before approval? | [State transitions](plan-review.html#idea-state), [review checklist and Markdown notes](plan-review.html#idea-checklist), [keyboard review cockpit](plan-review.html#idea-review-cockpit) |
| What else can a plan report show? | [Drift vs intent](plan-review.html#idea-drift), [structured outputs](plan-review.html#idea-outputs), [lifecycle trigger](plan-review.html#idea-trigger), [pipeline identity](plan-review.html#idea-pipeline) |
| How do I review 1,000+ changes? | [Change fingerprinting](plan-review.html#idea-fingerprint) *(synthetic 1,247)*, [plan pivot & treemap](plan-review.html#idea-query) *(real + synthetic 600)* |
| What happens at apply & runtime? | [Apply choreography](plan-review.html#idea-choreography) *(synthetic)*, [packet & IAM simulator](plan-review.html#idea-packet-iam) *(real NSG/FW + synthetic IAM)*, [count shift & ripples](plan-review.html#idea-blast-radius) *(synthetic)*, [stateful & DB impact](plan-review.html#idea-stateful-impact) *(synthetic)* |
| What semantics are hidden in strings, refactors or sizing? | [Opaque payload decoder](plan-review.html#idea-opaque-decode) *(synthetic)*, [missing `moved {}` detector](plan-review.html#idea-refactor-audit) *(real + synthetic)*, [capacity & cost envelope](plan-review.html#idea-cost-capacity) *(real + synthetic)* |

The independent studies use the [drift](../../artifacts/drift-single-entry-plan.md), [output](../../artifacts/output-fixes-demo.md), [action](../../artifacts/actions-lifecycle-after-create-plan.md) and [Azure DevOps](../../artifacts/azuredevops-feature-096.md) reports. Keep these examples separate from the comprehensive plan. The gallery’s review questions are interpretations, not Terraform diagnostics.

Earlier experiments remain available in the full report. Try [IP trace](plan-review.html#trace), [full domain lists](plan-review.html#domains), [replica scenarios](plan-review.html#replicas), [rule paths](plan-review.html#firewall), [subnet placement](plan-review.html#subnets), [role assignments](plan-review.html#access), [membership](plan-review.html#members) and [replication](plan-review.html#storage).

## Network context experiment

The [example map](network-map.json) uses the existing principal mapping file’s array convention with two proposed sections, `networks` for IPv4 CIDRs and `ipAddresses` for individual IPv4 addresses. Each item has `id`, `displayName` and optional `owner` and `description`. The names and ownership are fictional. Keep the embedded `demoInventory` in sync with this file so the HTML works offline.

1. In **IP trace**, try **Load local JSON** with an edited copy of the example. Search for a team such as `Data platform` in the address list or main report. Toggle **Show mapped names** to compare or **Restore example** to reset. Changes last only in this tab.
2. Exact hosts and prefixes win. Otherwise the most specific network containing the entire value wins. For example, `10.0.2.0/24` appears *in Shared services* because only its parent is mapped. The popup identifies the matched prefix. Unmapped addresses retain their raw values.
3. Keep inventory claims separate from plan facts. The hierarchy shows numeric containment only. The same prefix can occur in unrelated address spaces, as with `10.50.0.0/16`. This experiment has a single IPv4 namespace and rejects duplicate keys within a section.

Use synthetic inventories with the mockup. A PR artifact can contain untrusted scripts, so avoid loading private inventories into it. A production alternative is to resolve approved names during generation and emit only the matched fields that reviewers may see. Whether to extend the existing mapping file, how to scope overlapping ranges and whether to support IPv6 remain open.

## Reference material for value explanations

The sample uses [Azure private IP reservations](https://learn.microsoft.com/en-us/azure/virtual-network/ip-services/private-ip-addresses), [Azure platform IP services](https://learn.microsoft.com/en-us/azure/virtual-network/what-is-ip-address-168-63-129-16), [storage redundancy](https://learn.microsoft.com/en-us/azure/storage/common/storage-redundancy), [Remote Desktop defaults](https://learn.microsoft.com/en-us/windows-server/remote/remote-desktop-services/remotepc/change-listening-port) and the [IANA service registry](https://www.iana.org/assignments/service-names-port-numbers/). Keep registry labels distinct from evidence about the running application. The mockup makes no network requests.

## Maintainer decisions

| Date | Decision | Reason |
| --- | --- | --- |
| 2026-12-16 | Use Option C, one tfplan2md CLI with a shared semantic report model and independent Markdown and HTML renderers. | Reuse plan interpretation and provider knowledge while allowing different presentations. |
| 2026-12-16 | Start with our own HTML renderer using the .NET runtime. Consider a library only if it is lightweight, modern and fully NativeAOT-compatible. | Keep dependencies and binary growth under control. |
| 2026-12-16 | Suspend the current binary size limit for the prototype. Define a new limit later. | Explore the design first. Record size deltas when available. |
| 2026-12-16 | For this prototype, skip the regular staged feature workflow and work in short iterations across models. | Reduce handoff overhead and get feedback on visible results quickly. |
| 2026-12-16 | Evaluate the HTML designs against a complete tfplan2md report, retaining existing review features. | Isolated visualizations discarded the context reviewers need. |

When a decision changes, add a dated entry that identifies the superseded decision and why it changed. Keep unapproved ideas in the handoff.

## First review scenario

Use the `module.network` changes in the demo plan. Start with `azurerm_subnet.db` and inspect `azurerm_firewall_network_rule_collection.network_rules`.

- Terraform plans to destroy and then recreate the subnet. The replacement path is `address_prefixes[0]`, changing from `10.1.2.0/24` to `10.1.20.0/24`.
- The `allow-dns` rule adds the old range as a source. The `allow-api` rule changes its destination from that range to `10.2.2.0/24` and adds TCP port 9443.
- These are matching values. A match alone establishes neither a Terraform dependency nor a configuration error.

Use **Replace** to find the subnet inside its virtual network. In **Explorer**, jump to **Firewall rules** and isolate the two modified rules. In **Compare**, inspect **Subnet & firewall** together. Search for the child address as well as the resolved name.

Also verify that **Group members** shows competing inline and separate management, **Variables** preserves secret masking and character-level diffs, and **Direct & eligible roles** distinguishes Jane Doe’s two grants while retaining scope and identifier provenance. Keep sensitive values out of the entire document, including hidden fields and scripts.

## Working across models

1. Read this note and check the branch, working tree and latest diff. Pick one review question or experiment.
2. Make the smallest change that demonstrates it. Show the result with the same fixture and run checks relevant to the change.
3. Replace **Current handoff** with the result, how to reproduce it, what was checked, remaining uncertainty and one suggested next step. Add a decision only when the maintainer makes one.
4. Use a Git checkpoint when switching models or keeping a useful result. For parallel alternatives, start from the same commit in separate worktrees. Have one integrator update this note after comparison.

Keep the handoff reproducible from the checkout. Link to a fixture and a generation command once one exists. Generated previews may live in `.tmp/` locally. Avoid relying on chat history or a machine-specific file path.

## Prompt for a new session

> I'm the maintainer. Continue the HTML report prototype in this checkout. For this prototype skip the regular staged workflow. Read `docs/prototypes/html-report.md` and inspect the current Git changes. Work on one experiment, show me the result and update the handoff. Keep proposals separate from my decisions.
