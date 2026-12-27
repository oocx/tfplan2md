# Feature 171: HTML output (tfplan2md 2.0) — reviews

Periodic cross-family reviews, alternating between Codex and Antigravity (see
[workflow.md](workflow.md) §1.5). Each review covers only the commits since the previous one.
Add one row per review. Put the full report in `reviews/NN-<reviewer>.md`.

| # | Date | Reviewer (model) | Range | Verdict | Report |
|---|---|---|---|---|---|
| 1 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `2787fe09..bfb6d1e0` | REWORK (1 Blocker, 3 Major), fixed on the branch | [reviews/01-codex.md](reviews/01-codex.md) |
| 2 | 2026-12-20 | Antigravity (`gemini-4-neon`) | `0b56581d..cbc052c7` | APPROVED (2 Major, 3 Minor, 2 Suggestion), fixed on the branch | [reviews/02-gemini.md](reviews/02-gemini.md) |
| 3 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `ae12e38d..0024992c` | REWORK (2 Blocker, 5 Major), fixed on the branch except one Major declined by the maintainer | [reviews/03-codex.md](reviews/03-codex.md) |
| 4 | 2026-12-20 | Antigravity (`gemini-4-neon`) | `c4414bd3..1dafbfb5` | APPROVED (4 Major, 4 Minor, 2 Suggestion), fixed on the branch except the bridge replacement, planned before beta | [reviews/04-gemini.md](reviews/04-gemini.md) |
| 5 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `2698de3b..59c5914a` | REWORK (2 Blocker, 5 Major), fixed on the branch except one Major left to the maintainer | [reviews/05-codex.md](reviews/05-codex.md) |
| 6 | 2026-12-20 | Antigravity (`gemini-4-neon`) | `59c5914a..9fc1ad61` | APPROVED (1 Major, 4 Minor, 1 Suggestion), fixed on the branch except one part of a Minor | [reviews/06-gemini.md](reviews/06-gemini.md) |
| 7 | 2026-12-21 | Codex (`gpt-6.2-sol`) | `9fc1ad61..8c65869c` | REWORK (3 Blocker, 5 Major), fixed on the branch except the UAT plan file, see below | [reviews/07-codex.md](reviews/07-codex.md) |
| 8 | 2026-12-21 | Antigravity (`gemini-4-neon`) | `8c65869c..bec63f76` | REWORK (1 Blocker, 3 Major, 2 Minor, 1 Suggestion), fixed on the branch except the file-size Minor, see below | [reviews/08-gemini.md](reviews/08-gemini.md) |
| 9 | 2026-12-21 | Codex (`gpt-6.2-sol`) | `bec63f76..4e77eabb` | REWORK (3 Blocker, 3 Major, 1 Minor), all fixed on the branch | [reviews/09-codex.md](reviews/09-codex.md) |
| 16 | 2026-12-25 | Codex (`gpt-6.2-sol`) | `d669e5fa..545ee674` | REWORK (2 Blocker, 3 Major, 1 Minor), all fixed on the branch; reviews 10 to 15 are recorded below only | [reviews/16-codex.md](reviews/16-codex.md) |
| 17 | 2026-12-26 | Antigravity (`gemini-4-neon`) | `f0e0990d..556bba81` | APPROVED (4 Minor, 1 Suggestion), all fixed on the branch | [reviews/17-gemini.md](reviews/17-gemini.md) |

**Review #3 fixes** (`8520c8d0`): Azure DevOps provider secrets are hidden in the HTML rows (sentinel
test), the clear verdict names output and action changes, every id goes through one allocator (whole-document
uniqueness and link test), masked drifted collections show `(sensitive)`, the navigator lists merged children,
and the tests compose the production HTML renderer. The snapshot marker is in that commit. **Declined:** "the
default preview loses resource navigation" — the maintainer asked for the navigator to be hidden below the wide
layout, because stacked above the report it pushed the report a long scroll down in the default preview.

**Review #4 fixes:**

- `676cc01c`: summary details are read by segments. The changed-attribute names no longer survive behind merged child counts (R7), and the API operation display name is kept.
- `3b9a544b`: same-name identities show their IDs, decided per resource on the shown values with the markdown rule. Legend rows compare IDs without case.
- `2391ef65`: the role assignment summary keeps names with `|`, `\` or `<`.
- `b1328122`: snapshots cover invoke actions and action status.
- `2698de3b`: no empty row groups, nested headers use `scope="row"`, stale doc comments are fixed, and the html-validate step also covers `TestData/Html`.

**Open, by plan:** the review recommends replacing the markdown-to-parts bridge (`MarkdownValueDisplayFormatter`, `MarkupDisplayParser`, `BuildDetailsHtml`) with formatters that return `DisplayValue` before beta. It is planned that way (see the Handoff).

**Review #5 fixes:**

- `27e6a7d8`: the word diff tokenizes by text element, so a surrogate pair or an emoji sequence is never split
  (Blocker). It compares each line pair once and caps the token matrix at 65,536 cells (Major).
- `12f8cd1c`: a filter or search keeps a merged child that matches when its parent does not (Blocker). The child
  shows, opens and counts as a card of its own, which also fixes the search match that stayed behind a closed parent
  (Major). Print keeps every attribute row and prints the full resource IDs (Major). The light-theme diff markers
  reach 4.5:1, which a browser test measures in both themes (Major).
- `80fca7e3`: html-validate's `no-trailing-whitespace` is off. The line breaks of a large value now sit inside its
  line elements, and a value line may end in spaces.

**Open, for the maintainer:** "Global expansion conflicts with native disclosure controls". Expand all and Collapse
all are CSS overrides of `::details-content`. While one is selected, a card's own toggle changes its `open` state
(and what assistive technology announces) but not what is shown, until "As rendered" is chosen again. CSS cannot set
`open`. A fix needs either the script (set `open` on every card when the mode changes, with the CSS override kept for
the no-script case), which goes beyond "search, clipboard and keyboard only", or dropping the two modes. **Decided** by the maintainer: the script sets `open` on every card, with the CSS override as the
no-script fallback (`6c3c844a`, decisions §4).

**Review #6 fixes:**

- `e02c8519`: a large value with no changed lines (unchanged, or equal once JSON is indented) previews its first
  lines instead of an empty box (Major). Upper-case port attribute names (`PORT`, `HTTP_PORT`, `WEBSITES_PORT`) are
  recognised. Print hides the script's copy buttons. Expand all also applies on a radio `change` without a click,
  and the browser test covers a click on the checked option (Suggestion).
- `8f0395bf`: the id invariant also resolves `interestfor`, `popovertarget` and `commandfor` targets in every
  TestData report. The 1,000-resource size plan gives each updated virtual machine a changed 40-line script, so
  line diffs, word highlights and previews count towards the 4 MB budget.

**Declined:** the early stop in `WordDiff.Compare` before tokenizing. Tokenizing is linear in the line length, and the
65,536-cell cap already bounds the quadratic part; a token count cannot be bounded from the length without tokenizing.

**Review #7 fixes** (AzureRM provider views, §3.7 step 4):

- `eac18769`: a rule cell masks both sides when a claimed row is sensitive, when the secret policy masks it, or when
  Terraform marks the field sensitive at the rule's position on either side, so a moved rule cannot show a value
  from its unmarked side (Blocker). A sensitive ABAC `condition_version` stays out of the condition heading in both
  formats without `--show-sensitive` (Blocker). Both are in `AzureRmViewSecrets_NeverReachHtml`. Policy rule cells keep
  every unknown item with its referenced resource, as markdown does, and an unknown heading priority or action shows
  its label (Major). Claimed rows keep their replacement markers and finding popovers in rule tables, headers, the
  description and the condition heading (`ClaimedRuleRows_KeepTheirReplacementMarker`, Major). Printed rule tables
  take the page width and wrap (`Print_FitsAWideRuleTableToThePage`, Major).
- `33c56959`: the markdown demo artifacts are regenerated; only their generation header changed (Major).
- The final verification is recorded in the 2026-12-21 Handoff in [decisions.md](decisions.md) (Major).

**Partly done:** "the UAT materials omit the policy and ABAC views" (Blocker). The demo has neither resource, so five
more PR Artifacts sit next to the demo on the PR: the policy group, both firewall collections, the NSG and two role
assignment reports. No `uat-plan.json` was written: 171's UAT is the maintainer's PR Artifacts preview
([workflow.md](workflow.md), per pre-release step 3), not the markdown UAT plan.

**Found while fixing:** the markdown firewall policy view shows a rule field that Terraform marks sensitive only at
the rule's old position (`TestData/Html/azurerm-view-secrets-plan.json`). The bug is in markdown and predates 171,
so it is left for its own fix.

**Review #8 fixes** (AzureRM preview feedback and the review #7 fixes):

- `3966ab4f`: a collection heading's priority or action shows `(sensitive)` when its claimed row is masked or Terraform
  marks it sensitive at the collection's position on either side, so a collection that moved cannot show it from its
  unmarked side (Blocker). `azurerm-view-secrets-plan.json` gains a moved collection whose action is sensitive only at
  its old position, which `AzureRmViewSecrets_NeverReachHtml` covers. Only a rule table whose cells carry `data-label`
  becomes cards; the role assignment's condition summary and referenced IDs stay tables
  (`ConditionTables_StayTablesOnANarrowScreen`, Major). A merged ports part keeps its `ports` label when the addresses
  are empty (Major). `HtmlRuleTableTests` covers the path rows, same-name resource IDs and unknown heading values, and
  `Print_FitsAWideRuleTableToThePage` now prints the NSG table both as cards (480 px) and as a table (900 px) (Major).
  Two different IDs with the same name anywhere in a cell keep their readable form, which also covers a kept and an
  added ID. Each cell value is formatted once (Suggestion). An unknown priority of a created collection shows
  `(known after apply)` without an added mark, as markdown shows it (Minor). This also fixes a parity gap: on create,
  the HTML heading used to leave the unknown priority out.

**Not done:** splitting `ElementTable.cs` (589 lines) and `ElementTableView.cs` below the ~300-line guideline (Minor).
`ElementTable.cs` was already 558 lines before this range. A split would move the JSON path and sensitivity helpers,
which three views and the review #7 masking fixes use, so it belongs in its own refactoring commit before beta.

**Next review:** #9, Codex (`gpt-6.2-sol`), from `bec63f76`.

**Review #9 fixes** (`ddc9a398`, demo in `8d1a0317`):

- Blocker: the name of a list object in an unmarked `sensitive_body` or `sensitive_output` was in the row labels. Reproduced
  (6 occurrences), then fixed: paths in these payloads use positions. The sentinel plan has two resources for it.
- Blocker: a JSON property name with consecutive dots could stop the report. Rows whose path does not start with the group's
  path now keep their whole path. Tests cover dots, brackets and empty names.
- Blocker: `SNAPSHOT_UPDATE_OK` with its justification is in `ddc9a398`.
- Major: JSON text payloads keep nested values known only after apply, and show empty objects and lists that change.
- Major: a list with a large item beside short ones is no table, because the cell would show only the link.
- Major: the demo is regenerated from the reviewed source.
- Minor: R4 names the documentation link as the only external `href`.

**Review #10** (Antigravity `gemini-4-neon` from `4e77eabb`: review #9 fixes, AzApi feedback rounds, Azure AD and
MsGraph views; [report](reviews/10-gemini.md)): REWORK, 1 Blocker, 4 Major, 1 Minor, 1 Suggestion. All were checked
against the code and are valid.

- Blocker: an `azuread_group` update with a member known only after apply claimed the list but compared nothing, so
  removed members were lost and added ones read as unchanged. The list now stays in the attribute table with both sides.
- Major: `.member-table` showed its hidden "Change" header, ignored "Changed attributes only" and printed icons without
  labels. All three are fixed, with a browser test for the first two.
- Major: the claimed `members` row lost its findings and replacement marker. The table caption shows them now; child
  rows are no longer looked up against the group.
- Major: group headings dropped `properties.` although the rows kept it (Graph bodies, colliding AzApi paths).
- Major: no verification record for the Azure AD commits and an outdated parity list. The 2026-12-21 Handoff in
  [decisions.md](decisions.md) and specification §2.4 are updated.
- Minor: the moved payload tests use the `Reporting` namespace. **Not done:** `AzApiJsonTextExpander.cs` and
  `JsonPayloadListTableBuilder.cs` stay slightly over 300 lines; both were that long before the move.
- Suggestion: two member IDs with the same mapped name now show their IDs.

**Next review:** #11, Codex (`gpt-6.2-sol`), from `83f5e47d`.

**Review #11** (Codex `gpt-6.2-sol` from `83f5e47d`: review #10 fixes and the Azure DevOps views;
[report](reviews/11-codex.md)): REWORK, 1 Blocker, 3 Major. All were checked against the code and are valid. Fixed in
`02598551`, with `HtmlAzureDevOpsViewTests`.

- Blocker: a large plain variable that took the position of a secret one stopped the report (`KeyNotFoundException`).
  The generic secret rule reads positions and registers no link target there; the variable table now shows that value
  in the cell.
- Major: a build definition variable whose secret was rotated read as unchanged and was left out, because its
  `secret_value` was not compared. It is now a changed row with both values hidden.
- Major: a membership resource with members known only after apply reported all previous members as removed in the
  group's table. Those members now stay out of the table; the resource's own card shows both sides.
- Major: no HTML test for build definition jobs or the user entitlement summary. Added.
- Major: no verification record for the Azure DevOps views: the 2026-12-22 Handoff in [decisions.md](decisions.md).

**Review #12** (Antigravity `gemini-4-neon` from `02598551^`: review #11 fixes and the beta parity step;
[report](reviews/12-gemini.md)): REWORK, 1 Blocker, 1 Major, 2 Minor, 2 Suggestions. All were checked against the code
and are valid. Fixed in `d9d05c6e`. No markdown difference and no leaked value was found.

- Blocker: no commit of the range had `SNAPSHOT_UPDATE_OK`. It is in `d9d05c6e` with the reasons.
- Major: a role assignment principal that is not in the mapping but named by the plan itself lost its name, popover and
  legend row, because the view's own formatting ran first. The shared formatters now run first.
- Minor: a known-after-apply chip kept the Terraform name when the reference was shown earlier without a display name.
- Minor: the formatter now caches a value only for the resource it belongs to.
- Suggestion, done: the summary line counts for same-name collisions. Before, two principals with one name could read
  alike when only one of them had changed.
- Suggestion, **not done:** fewer `stacked` classes. They are on a few tables per report and save next to nothing; the
  1,000-resource size stays a point for the release readiness session.

**Next review:** #13, Codex (`gpt-6.2-sol`), from `d9d05c6e`.

**Review #13** (Codex `gpt-6.2-sol` from `d9d05c6e^`: review #12 fixes and the release readiness step;
[report](reviews/13-codex.md)): REWORK, 1 Blocker, 4 Major. All were checked against the code; four are valid and fixed,
one is rejected. No hidden value and no markdown difference was found.

- Blocker: `scripts/prerelease-2x.sh` missed a staged edit that the working tree takes back, and would have released it.
  It now checks the index as well and commits only the version file. `src/tests/shell/prerelease_2x_test.sh` runs the
  script against a scratch repository, also in CI.
- Major: the "Changed attributes only" browser test no longer looked at generic attribute rows. It now checks that every
  changed row stays visible.
- Major: `scripts/update-test-snapshots.sh` could leave HTML snapshots deleted when a run failed early. An exit trap
  restores them.
- Major: the committed demo was older than the renderer. Regenerated.
- Major, **rejected:** compare a pre-release with the previous pre-release even when a rebase took its tag off the branch.
  `release-notes.md` is rewritten for every pre-release and describes it completely. Compared with the nearest tag in the
  branch's history, only this file is new, so the release shows only these notes. Compared with the older beta, the notes
  of every 1.x release since then would be added.

**Next review:** #14, Antigravity (`gemini-4-neon`), from the commit "chore(release): refuse staged changes in the 2.x
pre-release script", which holds the first review #13 fixes and is not reviewed yet.

**Review #14** (Antigravity `gemini-4-neon` from `3edc6eeb^`: review #13 fixes, the 1.54.3 merge with `1d94fdc1`, and the
per-side rule in HTML; [report](reviews/14-gemini.md)): REWORK, 1 Blocker, 1 Major, 2 Minor. All were checked against the
code and are valid. No change of the 173 fix was lost in the merge.

- Blocker, HTML part fixed: a secret condition inside a JSON text body was shown when the new state marks the body and
  another value of it changes. The condition section now reads the expanded body, where equal values share their marks.
- Blocker, markdown part **open, also in 1.54.3:** in the same case the "Before" column of the body table shows unchanged
  secret values. Reproduced with 1.54.3. It needs a fix on `main`, so the markdown of both versions stays the same.
- Major: a value that is sensitive and known only after apply (`🔒(known after apply)`) was dropped from Azure DevOps variable
  tables, build definition blocks and firewall headings, and a JSON text body read as removed. One shared helper now
  reads the label in all places.
- Minor, fixed: a variable matched by position (its name is known only after apply) that stops being secret kept its new
  public value hidden. Each side now follows its own state. The markdown table already showed the value.
- Found while checking, **open, also in 1.54.2 and 1.54.3:** a variable group with two variables of the same name ends
  with "Argument_AddingDuplicateWithKey" and no report, in both formats.
- Minor, **not done:** `AzApiJsonTextExpander.cs` has 348 lines, above the 300-line guideline.

**Next review:** #15, Codex (`gpt-6.2-sol`), from the commit "fix(html): hide conditions in JSON text bodies and keep
unknown sensitive values".

**Update 2026-12-23:** the two points marked as open in 1.54.3 under review #14 are fixed in 1.54.4 and merged here (`db5ded41`).

**Review #15** (Antigravity `gemini-4-neon` from `31909d09`: review #14 fixes, the 1.54.4 merge and the documentation of the
summary comment; [report](reviews/15-gemini.md)): APPROVED, 1 Major, 2 Minor, 1 Suggestion. It was the turn of Codex, which had
reached its usage limit; the maintainer chose Antigravity instead. No secret leak was found.

- Major, fixed: when a variable name occurs more than once and one of the variables is secret, a public value that becomes known
  only after apply was shown as removed. The check now reads the marks of the plan instead of the hidden rows. New resources
  keep the variables table, because neither format lists their unknown values.
- Minor, fixed: a large value of a repeated name was in the report twice.
- Minor, fixed for `AzureDevOpsVariableTable.cs` (287 lines, rows moved to `AzureDevOpsVariableRows.cs`); **not done** for
  `AzApiJsonTextExpander.cs`.
- Suggestion, partly done: the drift test of AzApi JSON text now covers HTML too. The separator between joined summaries is not
  needed: every summary starts with an empty line (seen in the test run on GitHub).
- Seen while checking, **also in 1.54.4, open:** the markdown variables table shows a value that becomes known only after apply
  as removed, without the text "known after apply".

**Next review:** #16, Codex (`gpt-6.2-sol`), from the commit "fix(html): keep unknown values of repeated variable names".

**Review #16** (Codex `gpt-6.2-sol`, `d669e5fa..545ee674`: the new navigator and the Terraform 1.16 and 1.17 plan data;
[report](reviews/16-codex.md)): REWORK, 2 Blocker, 3 Major, 1 Minor. Each finding was checked against the code; all six are valid.

**Review #16 fixes:**

- Blocker, fixed in both formats: "Replacement forced by" printed every part of a replace path. A key below a sensitive
  attribute is now left out, and so is an object that selects an element of a set; the name of the attribute stays. The
  older markdown summary ("recreate … changed: force replacement") had the same leak. No plan of Terraform with such a path is
  known; the test plans are hand-written.
- Blocker, fixed as far as possible: `35add64f` changed 18 HTML snapshots without the marker that the snapshot rule asks for.
  The maintainer had approved that navigator (decision of 2026-12-24), and the commit is already pushed, so the marker with
  this reason is in the commit of these fixes.
- Major, fixed: with a secret and a public variable of the same name, the HTML report hid the old value of the public one and
  the text "known after apply". Such variables now keep the variables table, and each one shows its own values.
- Major, fixed: on Bitbucket, an address with a `|` split the table cell. Pipes in code spans of table rows are now escaped.
  This was wrong for every table with such a value, not only for the Checks section.
- Major, fixed with the script: a link to a resource that a filter or the search hides now removes both and shows the resource.
  Without scripts the filter stays, and the link leads nowhere.
- Minor, fixed: the tooltip of a navigator entry is the full address, with the module and the key of a deposed object.

**Next review:** #17, Antigravity (`gemini-4-neon`), from the commit "fix: handle the findings of review #16".

**Review #17** (Antigravity `gemini-4-neon`, `f0e0990d..556bba81`: secrets in JSON text of every attribute, and step 1 of the new
views; [report](reviews/17-gemini.md)): APPROVED, 4 Minor, 1 Suggestion. Each finding was checked against the code; all five are
valid. A test failed before each fix.

**Review #17 fixes:**

- Minor, fixed: masking a JSON text read every other text of the resource too. One with half of a surrogate pair (`\ud800`) ended
  the run. Only values that masking can change are read now.
- Minor, fixed: the preview of a resource without name, group and location had an empty line.
- Minor, fixed: a name whose configuration references one instance (`azurerm_subnet.app[0].name`) had no preview when the resource
  has several instances, because Terraform also lists the reference without the instance.
- Minor, fixed: "1 more addresses" is now "1 more address".
- Suggestion, done: only an attribute named exactly `cron_expression` is explained as a schedule, not `my_cron_expression`.

**Next review:** #18, Codex (`gpt-6.2-sol`), from the commit "fix: handle the findings of review #17".

**Review #18** (Codex `gpt-6.2-sol`, `91e0cb54..c82ab1cd`: the faster test suite and step 2 of the new views;
[report](reviews/18-codex.md)): REWORK, 3 Blocker, 3 Major. Each finding was checked against the code; all six are valid. A test failed
before each fix, except for the example report.

**Review #18 fixes:**

- Blocker, fixed: the report ended with an error when a changed resource got one new value from an added resource and another one from a
  replaced resource, and the added one came first. Such an added resource is now drawn too, after the replacements.
- Blocker, fixed: an attribute that refers to a replaced resource and to a local value named the resource as the proven cause. It now says
  that the value can come from either. The same was wrong for several resources with fewer new values than references.
- Blocker, fixed: a drawing had no table with the same data (rule 5 of the specification). Each one now has a closed table below it.
- Major, fixed: a replacement path through an element of a set was not followed. The report shows the attribute, never the value that selects
  the element. This was already fixed in the working copy when the review ended.
- Major, fixed: a group whose resources have all changes of another group and more was not listed there as different.
- Major, fixed as far as it applies: the example report was generated before step 2 and is regenerated. Its plan has no five equal changes
  and no replacement that leads to another one, so it shows neither view, and changing it would change the markdown demo reports and their snapshots. The preview
  report of step 2 on the pull request shows both.
- Found while checking the first one, fixed: a resource with two causes showed the new values of both below the first cause. Each place now
  names only the value that comes from there, and says when another resource gives a further one.

**Next review:** #19, Antigravity (`gemini-4-neon`), from the commit "fix(html): handle the findings of review #18".

**Review #19** (Antigravity `gemini-4-neon`, `fca5efd3..afe406fe`: step 3 of the new views; [report](reviews/19-gemini.md)): REWORK,
2 Blocker, 5 Major, 3 Minor, 1 Suggestion. Each finding was checked against the code; all are valid. A test failed before each fix of
the code, except for the comparison of two unknown values, which had no visible effect.

**Review #19 fixes:**

- Blocker, fixed: the commit of the new views changed two HTML snapshots without `SNAPSHOT_UPDATE_OK`. It is in the commit "fix(html): handle
  the findings of review #19", with the reason. The wrong sentence in one of them is gone (first Major).
- Blocker, fixed: a new storage rule with a sensitive filter counted as the renamed form of a removed rule, so the note that it deletes data could
  be missing. Only filters that can be read completely show that a rule was renamed.
- Major, fixed: the policy flow called a block that is known only after apply "more settings", although it showed the block as such.
- Major, fixed: the note about two peered networks could belong to a resource without a card. It was counted, but nowhere to be read.
- Major, fixed: a session control was missing if its switch or its interval was sensitive or known only after apply. A control that is on without a
  value is now shown as "Not understood".
- Major, fixed differently: unreadable days since the last move are named, and stays in a tier are not compared then. The proposed change would also have
  hidden the note about earlier deletion, which does not depend on them.
- Major, done: the demo reports are generated after the last change of the code.
- Minor, fixed: two values known only after apply no longer count as equal. A subnet that moves with a new name hides no other subnet of
  its old network. A peering whose scope cannot be read is not compared, and the map says so.
- Suggestion, done: the configuration of the plan is read once for all policies, and only if a value is known after apply.
- Found while checking, fixed: a sensitive tier limit hid the note about earlier deletion. The remark about more settings pointed to the table, which does not
  show unchanged ones.

**Next review:** #20, Codex (`gpt-6.2-sol`), from the commit "fix(html): handle the findings of review #19".

**Review #20** (Codex `gpt-6.2-sol`, `3b87b3fc..522648e8`: step 4 of the new views, and the changes to step 3 after review #19;
[report](reviews/20-codex.md)): REWORK, 2 Blocker, 5 Major. Each finding was checked against the code; all are valid. A test failed before each
fix of the code.

**Review #20 fixes:**

- Blocker, fixed: whether a subnet or a rule was in the card of its parent said whether the sensitive name of a parent was equal to another name. Sensitive
  names are no longer compared. An ID or the configuration still proves the parent.
- Blocker, fixed: a rule whose old security group cannot be read was missing on the side before the change. The matrix could then say
  "Blocked → Allowed" although the traffic may have been allowed already. Both sides now have the rules that may belong to the group. The
  same is true for a group with a sensitive ID.
- Major, fixed: the access tree left out known resources inside a resource group that has no role assignment of its own. It shows up to four such
  scopes at every level and counts the others.
- Major, fixed: two roles with the same name and different IDs counted as the same role. IDs are now compared if both are known. The note about Owner and
  the two administrator roles depends on the ID too, so a custom role with such a name has no note.
- Major, fixed: `Storage` and `Storage.WestUS` had rows that overlapped. The larger tag now has "all other addresses".
- Major, fixed: the explanation of a rule with an unreadable `access` was about ICMPv6. It now gives the real reason.
- Major, done: the demo reports are generated after the last change of the code.
- Found while checking, fixed: the separate check of single packets was too strict for members of two application security groups.

**Review #21** (2026-12-27, Antigravity `gemini-4-neon`, `97e4f0f8..be85f46e`, [report](reviews/21-gemini.md)): REWORK with 1 Blocker, 3 Major, 1 Minor
and 1 Suggestion. All were right and are handled:

- Blocker, done: commit `dacc9a52` changed four snapshots without `SNAPSHOT_UPDATE_OK`. The commit that handles this review explains them.
- Major, fixed: the popover of an address was a tooltip although a script adds a copy button to its resource ID. Such a popover is now a named group,
  like the ones for IDs. It also stays open until the reader closes it.
- Major, fixed: the name of a virtual network from the plan could hold a line break, and break a markdown table if it stood before the name of a subnet.
- Major, done: there are tests now for the search, the widths of the tables and the popovers in the browser, for names in the traffic matrix and in
  review notes, and for the HTML of all example plans with and without names.
- Minor, fixed: if a public address moves from one resource to another, a file entry with the ID of the old one could name the new one.
- Suggestion, done: the script reads the skip token as text in every case.

**Next review:** #22, Codex (`gpt-6.2-sol`), from the commit "fix: handle the findings of review #21".
