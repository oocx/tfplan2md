# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `9fc1ad61` · **Date:** 2026-12-21

## Summary

Reviewed `9fc1ad61...8c65869c` as the AzureRM provider-view increment of feature 171. The new views can disclose sensitive values, and the committed firewall policy snapshot shows that HTML drops information present in markdown. The recorded verification predates the final three implementation and browser-test changes.

## Verification Results

`work-protocol.md` records alpha.1 and alpha.2 preview approvals. The latest implementation evidence is in `decisions.md:432–439`, which records 3,961 of 3,961 tests passing, unchanged markdown snapshots, 170 reports passing html-validate, and a passing format check for the network firewall, application firewall, and NSG increment. There are no recorded full-suite, build, format, markdownlint, or html-validate results for the completed increment, no CoverageEnforcer results, and no Docker result or explicit skip. I reviewed the code, snapshots, and artifacts in the read-only sandbox. I did not run the suite or write review files.

## Specification Compliance

R1–R2 and the CLI rules in §2.3 are outside this renderer increment. R3 and §2.4 map to the five AzureRM views and `HtmlSnapshotTests.AzureRM`, with the standalone application view covered on create by `ComprehensiveDemo_MatchesSnapshot`. The NSG snapshots cover inline rules and merged child resources. The policy snapshot demonstrates the known-after-apply gap. The ABAC snapshot covers a recognized create, but the warning-driven opening and update diff lack HTML tests. Standalone application update and removal also lack a dedicated HTML case. R4 and R6 use the existing encoded writer and embedded assets, with self-containment and browser request checks. R5 and R12 map to the scripts-off rule-table tests and the scripts-on expansion test. The radio change without a click has implementation code and no specific assertion. The rule-table visibility checks aggregate multiple resources. The new preview and port-name behavior has focused tests in `HtmlHoverContentTests`. R7 is violated by both masking paths above, which the existing sentinel tests do not exercise. R8 has `HtmlOutputSizeTests` for both budgets and a committed demo below 300 KB. The 1,000-resource result for this revision is unverified. R9 has the markdown snapshot suite and a recorded pass for the earlier subset, with no markdown snapshots changed in the range. R10 adds no runtime package, and the packed binary delta remains unmeasured for this revision. R11 has semantic tables and markup plus narrow-screen browser coverage for the focusable scroll region. Wide-table print fitting has neither implementation nor a test.

## What I Tried To Break

Traced sensitivity on both sides of reordered named rules and on ABAC `condition_version`. Compared the same firewall policy rule in the HTML and markdown snapshots. Checked row claims against the generic findings and replacement annotations, checked print rules against the new scrollable tables, and inspected the scripts-off assertions, artifact contents, and generation headers. `git diff --check` passed, snapshot-changing commits carried justification, and `scripts/workflow-gate.sh uat` reported UAT required.

## Issues Found

### Blockers

- **The ABAC heading can expose a sensitive condition version** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Html/RoleAssignmentHtmlView.cs:111`
  `RoleAssignmentConditionInput.Create` reads the raw version and checks sensitivity only for `condition`. `ConditionSectionBuilder.cs:70` formats the version before applying the condition mask, and the HTML view writes it into the heading at line 111. Use the masked version from each side and add a whole-document assertion for a sensitive version, including when the condition itself is visible.
- **Rule tables bypass masking for name-matched fields after reordering** — `src/Oocx.TfPlan2Md/Reporting/Tables/ElementTable.cs:238`
  The generic row builder checks sensitivity at each rule's aligned before and after paths. The new table claims that row and rereads both values from state masked by positional index. If a rule moves and its field is marked sensitive on only one side, the value at the other index can enter the HTML and its formatter. Use the aligned row's masking for claimed values and cover a reordered rule with one-sided sensitivity.
- **The UAT materials omit the policy and ABAC views** — `docs/features/171-html-output/work-protocol.md:25`
  The UAT gate reported required. The work item has neither `uat-plan.json` nor `uat-plan.md`. The refreshed HTML demo contains no firewall policy collection group or ABAC condition section, so it leaves those changed views out of the preview. Provide a UAT plan and current rendered output that exercise all five AzureRM resource types.

### Majors

- **Firewall policy tables lose known-after-apply details** — `src/Oocx.TfPlan2Md/Reporting/Tables/ElementTable.cs:237`
  `FirstOrDefault` reduces each claimed attribute to one unknown label and then discards its entire after-side value list. The committed HTML snapshot at line 120 shows one generic marker for `app-to-sql`, while the markdown snapshot names `azurerm_ip_group.new_a` and `azurerm_ip_group.new_b` separately. The collection heading also claims `priority` and `action` rows but reads only state values, so an unknown successor can look like the old value. Preserve known items, individual unknown labels and references, and the before-to-unknown transition.
- **Claimed rows lose inline findings and replacement markers** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/AttributeTableView.cs:30`
  Removing a claimed row from the generic table also removes the only call that writes its finding popover and its `forces replacement` marker. The specialized table writes values without either annotation. A finding on a firewall port remains in the resource findings section but disappears from the port's row. Carry the annotations into the specialized view or retain annotated generic rows, and assert them within the affected resource.
- **Wide rule tables keep a horizontal scroll container in print** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/components/rule-table.css:7`
  The new rule-table region applies `overflow-x: auto` in print, keeps automatic table layout, and prevents wrapping in some cells. The print stylesheet expands disclosures but supplies no print layout for these tables. Columns beyond the printable width can be clipped with no way to scroll. Add a fitting print layout and verify a wide rule table in Chromium print output.
- **The final increment lacks recorded verification** — `docs/features/171-html-output/work-protocol.md:20`
  Record full-suite counts, CoverageEnforcer, build and format results, and a Docker-category result or explicit skip for the completed increment. The evidence in `decisions.md:432–439` ends before the policy, ABAC, and new browser tests. Earlier preview approvals do not exercise those changes.
- **The markdown demo predates the shared renderer changes** — `artifacts/comprehensive-demo.md:3`
  The HTML demo was regenerated from the latest product source commit, `10055c5`, and measures 141,270 bytes. The markdown demo still identifies `960ad9b`, before the shared firewall and ABAC rendering changes. Regenerate the markdown demo artifacts required by the UAT freshness check.

## Decision

`VERDICT: REWORK`
