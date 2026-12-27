# Code Review: 171-html-output

**Reviewer:** gemini (gemini-4-neon) · **Base:** `97e4f0f8` · **Date:** 2026-12-27

## Summary

Reviewed the 21 commits in 97e4f0f8..HEAD covering delivery step 4 traffic-note/layout fixes, removal of the print and narrow-screen layouts, raising size/time limits by half, and the new "Names for Networks and IP Addresses" feature (CLI, Markdown, HTML, and scripts/create-network-mapping.cs). The traffic-note logic, CIDR indexing, sensitivity handling, print removal, and Resource Graph script are well-structured and mostly well-tested, with demo artifacts regenerated after the last src/ commit and CHANGELOG.md untouched. However, rework is needed to add a SNAPSHOT_UPDATE_OK justification for commit dacc9a52's snapshot updates, fix ARIA/popover role semantics when address popovers contain copyable Resource IDs, sanitize parent network names in OwnedNetworks.AddNetwork, and close automated test gaps for network-name HTML/browser behaviors.

## Verification Results

Read-only review pass (no tests or commands executed beyond read-only git inspection). Evidence recorded in docs/features/171-html-output/decisions.md (2026-12-27): 5,141 tests passed locally (and CI run 52103083212 on 8638b5ec: 5,121 tests + 20 Docker tests, 90.73% branch coverage, ARM64 image 2,398,088 bytes against 3,525,000 limit); 25,000 random NSG packet checks and 243-plan screenshot/markdown parity checks recorded for step 4 fixes and print removal; 1,429-address independent Python check and 40 random sensitive-plan checks recorded for network names. Gaps: scripts/create-network-mapping.cs has only run against a stubbed Azure CLI (not yet against a real Azure subscription, noted in decisions.md), and several network-name HTML/browser criteria lack automated tests in the repository.

## Specification Compliance

Delivery step 4 fixes (specification-html-insights.md view 6):

- Per-protocol TCP/UDP management-port notes & IPv4/IPv6 scope: TrafficNotes.cs, Opening.cs, IneffectiveRule.cs, RuleState.cs, PortSet.cs, TrafficDirection.cs -> proven by HtmlTrafficNoteTests.cs and PacketNoteCheck.cs (single-packet oracle).
- Popovers staying inside viewport: value-popover.css, preview.css -> proven by HtmlHoverPopoverTests.Popovers_StayInsideTheWindow.
- Wide traffic matrix sticky row headers & caption: traffic-matrix.css -> proven by HtmlSecurityViewBrowserTests.WideMatrix_KeepsRowNamesAndCaptionReadable_WhileItScrolls.

Print & narrow layout removal (specification.md §2.8, decisions.md 2026-12-27):

- print.css removed, StylesheetBundler layers updated, data-print / data-sides / data-c2..4 / data-label and \<1052px rules removed, docs updated -> proven by StylesheetBundlerTests, EmbeddedStylesheetTests, and browser tests at 1052px.

Size & time limits raised by half (decisions.md 2026-12-27):

- Native ARM64 image limit (3,525,000), report size budgets (450 KB / 7,500,000), CI/script/test timeouts -> updated across .github/workflows/, scripts/, docs/, and HtmlOutputSizeTests.cs.

Names for Networks and IP Addresses (specification-network-names.md):

- Plan owners (azurerm + azapi, no-op, data sources): AzureRMNetworkOwnerReader.cs, AzApiNetworkOwnerReader.cs, PlanNetworks.cs, PriorResources.cs -> proven by NetworkNameReportTests.Render_OwnerInPlan_NamesAddress and Render_DataSource_NamesAddress.
- Mapping file loading, validation, warnings, resource-ID descriptions: NetworkMappingFile.cs, NetworkResourceIds.cs -> proven by NetworkNamesTests.Read_ResourceId_DescribesResource, Parse_DamagedEntries_OnlyThoseAreIgnored, Load_UnusableFile_Warns, Load_ManyDamagedEntries_CountsTheRest.
- Lookup semantics (exact, smallest containing, multiple, removed/before/replaced, own-card suppression, wide range, IPv4/IPv6, random oracle): NetworkNames.cs, NetworkIndex.cs, NetworkMerger.cs, AddressRange.cs -> proven by NetworkNamesTests.
- Sensitive values & unused file entries excluded: StateNode.cs, OwnedNetworks.cs, HtmlValues.cs, NetworkNameInserter.cs -> proven by NetworkNameReportTests.Render_SensitiveValues_NoNameAnywhere, Render_RandomSensitivePlans_NamesOnlyWhatIsOpen, Render_EntriesWithoutAddressInReport_StayOut.
- Special characters & line breaks: NetworkText.cs, NetworkNameInserter.cs -> tested for mapping file names in Render_SpecialCharacters_StayText, but OwnedNetworks.AddNetwork leaves parent unsanitized (Major).
- Markdown rendering & --no-network-names: MarkdownWriter.NetworkNames.cs, NetworkNameInserter.cs -> proven by Render_AllExamplePlans_OnlyAddNames (Markdown only) and Insert_TagsInAddress_NameAfterIt.
- HTML popovers, traffic matrix, review notes, search, and browser layout: AddressNames.cs, AddressNameView.cs, AddressPopoverView.cs, ExplanationView.cs, TrafficHeaders.cs, InsightNotes.cs, report.js -> code present, but ExplanationView violates ARIA/architecture.md §3.5.1 for copyable Resource IDs (Major) and automated tests are missing for browser search by network name, browser layout/popover bounds with network names, HTML --no-network-names parity, and traffic matrix / review-note network names (Major).
- Azure script (scripts/create-network-mapping.cs): creating, updating, preserving edits, duplicate ranges, paging >1000 rows, missing permissions, --networks-only, --prune, error handling -> proven against stubbed az CLI in CreateNetworkMappingScriptTests.cs (real Azure subscription run still open, as documented in decisions.md).
- Debug diagnostics & docs: NetworkNameUsage.cs, DiagnosticMarkdownFormatter.cs, DebugSection.cs, README.md, docs/features.md, docs/architecture.md, release-notes.md -> proven by Render_Debug_ListsNamesAndUnnamedAddresses and IdentityDocumentationTests.cs.

## What I Tried To Break

Actively probed: (1) AddressRange IPv4/IPv6 CIDR parsing, :: compression edge cases (::, :::1, 1::2::3, zero-group ::), host-bit masking, and 0.0.0.0/0 / ::/0 exclusion; (2) NetworkNames card-owner suppression, removed/left/replaced naming, >2 ambiguous names, and sensitivity isolation (sensitive name/range/attribute in before/after/prior_state, and StateNode.Of handling of TerraformActions.Forget); (3) NetworkMerger precedence between plan owners, related IDs, entries without resourceId, and single public addresses; (4) OwnedNetworks and AzureRM/AzApi owner readers for unsanitized parent/ID strings and sensitive/unknown blocks; (5) NetworkNameInserter HTML diff-span scanning, code-span vs plain-text escaping, and markdown table integrity; (6) HTML popover semantics/ARIA (ExplanationView, AddressPopoverView, ValuePopovers, report.js data-copy injection) against architecture.md §3.5.1; (7) TrafficNotes, Opening, IneffectiveRule, RuleState, PortSet, Peer, and TrafficDirection per-protocol TCP/UDP logic, IPv4 vs IPv6 scope, unclear ports/tags, and sticky CSS z-index in traffic-matrix.css; (8) Print layout & narrow CSS removal (StylesheetBundler layers, state.css, member-table.css flow-root, removed data-* attributes); (9) scripts/create-network-mapping.cs paging, mv-expand limit, --prune safety guards, and temp-file/process-pipe handling; (10) Commit history, SNAPSHOT_UPDATE_OK compliance, demo artifact freshness, and CHANGELOG.md untouched.

## Issues Found

### Blockers

- **Snapshot updates in commit dacc9a52 lack SNAPSHOT_UPDATE_OK justification** — `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/cli-comprehensive-demo.md:1`
  Commit dacc9a52 ("feat: show names for networks and IP addresses") modified 4 snapshot files under src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/ (cli-comprehensive-demo.md, html/azapi-resources.html, html/comprehensive-demo.html, html/drift.html; 133 insertions, 73 deletions), including a breaking change to a markdown snapshot, without SNAPSHOT_UPDATE_OK or a snapshot justification in the commit message. Earlier commits in the range (e1fba40b, b5aa274c, 9873edaf) only justified removing data-print, data-sides/data-c2..4, and data-label attributes, not the network-names snapshot changes. Per AGENTS.md and review policy, snapshot diffs must carry SNAPSHOT_UPDATE_OK and an explicit justification. A follow-up commit fixing the findings below can include SNAPSHOT_UPDATE_OK justifying both the network-name snapshot changes and any popover snapshot updates.

### Majors

- **Network address popovers with copyable Resource IDs use popover="hint" and role="tooltip"** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/ExplanationView.cs:48`
  ExplanationView.WritePopover always emits popover="hint" and role="tooltip" (with no aria-label for non-port popovers), even when AddressPopoverView.Write (AddressPopoverView.cs:23) renders a copyable Resource ID (\<code data-copy>...\</code>). With scripts enabled, report.js:183-190 appends an interactive \<button type="button" data-copy-button> inside every popover containing code[data-copy] (visible in preview-network-names/report.html on ex-0, ex-2, ex-4, ex-5, ex-7, ex-9, ex-13, ex-14). This violates ARIA semantics (role="tooltip" must not contain interactive controls) and contradicts docs/features/171-html-output/architecture.md §3.5.1 ("popovers carry aria-label and role group (identity, full ID: they hold a copyable value) or tooltip (text only)"). When an explanation popover contains a copyable Resource ID, emit popover (auto), role="group", and an aria-label, matching ValuePopovers.cs:47-76.
- **Unsanitized parent name in OwnedNetworks.AddNetwork can break markdown tables with line breaks** — `src/Oocx.TfPlan2Md/Reporting/Networks/OwnedNetworks.cs:68`
  OwnedNetworks.AddNetwork sanitizes name through NameOf(name) -> NetworkText.OneLine(name.Text), but passes parent directly into new NetworkResource(kind, [parent, ownName]) without calling NetworkText.OneLine(parent) (callers pass raw state["virtual_network_name"].Text in AzureRMNetworkOwnerReader.cs:33, name.Text in AzureRMNetworkOwnerReader.cs:28 and AzApiNetworkOwnerReader.cs:32, and state["parent_id"].Text?.Split('/')[^1] in AzApiNetworkOwnerReader.cs:39). When two subnets share a name and NetworkNames.NameOf disambiguates via resource.FullName, a newline or control/format character in parent survives into NetworkNameInserter.InCode (NetworkNameInserter.cs:94), which only replaces backticks and pipes and leaves \r/\n raw, breaking the surrounding markdown table row. Sanitize parent (and id.Text for consistency with NetworkMappingFile.cs:117) through NetworkText.OneLine in OwnedNetworks.
- **Missing automated tests for network-name browser search, layout/popover bounds, HTML parity, and traffic views** — `src/tests/Oocx.TfPlan2Md.TUnit/Reporting/Networks/NetworkNameReportTests.cs:75`
  Several checked-off criteria in docs/features/171-html-output/specification-network-names.md have implementation code but no proving automated tests: (1) search filtering by network name in Chromium (report.js:80-82; §5); (2) browser check that no table is wider with network names than without them at 1052px and 1280px and that .net-popover popovers with descriptions/Resource IDs stay within the viewport (HtmlHoverPopoverTests.Popovers_StayInsideTheWindow does not test Demo or a report with --network-mapping); (3) HTML output parity with --no-network-names across example plans (NetworkNameReportTests.Render_AllExamplePlans_OnlyAddNames checks Markdown only); and (4) network-name rendering in traffic matrix row/caption headers (TrafficHeaders.cs:37-46) and NSG review notes (Opening.cs:105, InsightNotes.cs:45).

### Minors

- **Public-address fallback in NetworkMerger.IsMeantBy can shadow an exact ResourceId match** — `src/Oocx.TfPlan2Md/Reporting/Networks/NetworkMerger.cs:81`
  NetworkMerger.Merge calls networks.FindIndex(network => IsMeantBy(network, entry)), and IsMeantBy evaluates the broad single-public-address fallback (entry.Range.IsSingle && !network.IsNetwork && PublicAddresses.Contain(entry.Range)) on each candidate in order. If a plan deletes one public IP resource (with known ResourceId) and creates another on the same public IP (with ResourceId = null) before it in the list, a mapping entry carrying the deleted resource's resourceId matches the newly created resource via the public-address fallback instead of the exact ResourceId match on the later element. Match exact ResourceId / Related IDs across all candidates first, and fall back to IsSamePath / PublicAddresses only when no exact match exists.

### Suggestions

- **Use Text() helper when reading $skipToken in create-network-mapping.cs** — `scripts/create-network-mapping.cs:480`
  Line 480 casts answer["$skipToken"] directly via (string?)token when it is a JsonValue, which would throw an unhandled InvalidOperationException if the value were ever a non-string JSON primitive; using the existing Text(answer["$skipToken"]) helper is safer and more consistent.

## Decision

`VERDICT: REWORK`
