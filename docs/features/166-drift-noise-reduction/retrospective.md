# Retrospective: 166-drift-noise-reduction

## Summary

Feature 166 (drift noise reduction: parent-collection classification, read-back grouping,
`--drift-ignore` / `--drift-ignore-file`) shipped as release v1.53.0 (Release workflow run
47672605470 succeeded; PR Validation run 47670090330 passed on the first attempt). Evidence:
`state.json` shows `attempts.developer = 1` (one code-review rework), three gates
(`spec`, `uat` approved; `arch` n/a), and 21 recorded open questions, most with visible
assumptions. Friction was moderate and concentrated in four places: a Developer round that
reported incomplete evidence, test-first drift, an inconsistent design UAT row, and one
commit-hash-dependent flaky test. Cost figures from the work protocol: Requirements Engineer
694k tokens / 16 min (the largest single item), Architect 199k / 9 min, Developer 152k / 49
min, Code Reviewer 320k / 426 s and 187k / 188 s, Developer round 2 109k / 8 min, UAT 45k,
Release Manager 73k.

## What Went Well

- Rework was one loop only. Code review round 1 (4 Major, 3 Minor) was fixed test-first with
  11 new cases, each run red first, and round 2 approved with no findings.
- Open questions were recorded with assumptions instead of blocking, and the spec surfaced
  that #669 proposals 1 and 2 had already shipped in Feature 145 before any code was written.
- The Developer's snapshot run found a real MD009 bug (trailing space on empty attention
  values) and fixed it with a verified-red regression test.
- Existing drift snapshots stayed byte-identical; the refactor commit
  (`74cf6f35`) was separated from feature commits.
- Release was clean: no CI re-runs or flakes.

## What Didn't

1. **Incomplete evidence in the first Developer entry.** The round-1 entry omitted coverage,
   `dotnet format` and Release-build results; the review counted that as a Major
   (work-protocol, Developer round 2: "The round-1 entry omitted coverage, format and
   Release build evidence, which the review counted as a Major").
2. **Test-first not kept.** Developer round 1: "for Tasks 5, 6 and 8-10 the implementation
   was written before the tests were run red" and Tasks 3+4 and 8-11 each landed as one
   commit, against the one-commit-per-task design.
3. **Design inconsistencies reached the Developer.** UAT row 3 in `design.md` could not
   produce its own expected wording (both elements are "differs"); and the Architect's
   "empty counts as not present" rule for added elements let an NSG rule swapping
   `source_address_prefixes` for `source_address_prefix` match its child, found only in code
   review and fixed by overriding the design (design.md still says the old rule).
4. **Flaky unrelated test.** `FirewallPolicyRuleCollectionGroupTemplateTests.Render_UnchangedRulesAndCollections_HiddenByDefault`
   asserts the report does not contain `"c1"`, but the report metadata includes the short
   commit hash (`7c1cdea`), so it fails for hashes containing `c1`.
5. **Tooling hazards.** The Write tool and heredocs converted ` ` escapes in C# into
   literal NBSP characters; attention entries silently stopped rendering until fixed.
6. **Costly spec stage.** The Requirements Engineer used 694k tokens, with scope revision
   (207k) and a late Q9 rule-file change (220k) at the spec gate; the initial request
   mis-described #669, which cost a scope reconciliation.
7. **UAT report stale.** `uat-report.md` still reads "Awaiting Maintainer decision /
   Pending" after the release, although the `uat` gate is approved.

## Improvement Opportunities

| Priority | Change | Location | Verification |
|----------|--------|----------|--------------|
| High | Fix the flaky test: assert on a token that cannot occur in a commit hash (e.g. rule name `rule-c1-unique`), or strip the metadata line before asserting | `src/tests/Oocx.TfPlan2Md.TUnit/Providers/AzureRM/FirewallPolicyRuleCollectionGroupTemplateTests.cs` (line ~237, `NotContain("c1")`) | Run the test with a fixed commit hash containing `c1` (e.g. via the metadata override) and expect pass |
| Medium | Make the Developer role require the evidence block (tests, format, Release build, coverage) in every work-protocol entry, including round 1, not only after review | `.agents/roles/developer.md` (Definition of Done) | Next feature: round-1 Developer entry lists all four results; code review raises no "missing evidence" finding |
| Medium | Add an Architect checklist item: every UAT row must be traceable to a fixture that produces its expected wording, and every equality or comparison rule needs a swap example (field A replaced by field B) | `.agents/roles/architect.md` | Developer logs no "design inconsistent" problem in the next feature |
| Low | Record when a Developer-round design assumption is overridden, and have the Architect update `design.md` (or note it as superseded) so the design matches the shipped behaviour | `.agents/roles/developer.md` (hand-back rule) and `docs/features/166-drift-noise-reduction/design.md` §5 | `design.md` section 5 matches `DriftValueComparer` behaviour |
| Low | Warn in the Developer role against creating C# `\uXXXX` escapes through Write or heredocs, and require grepping for literal NBSP after such edits | `.agents/roles/developer.md` or `AGENTS.md` coding rules | grep for U+00A0 in `src/**/*.cs` is part of the pre-PR checklist and returns nothing |
| Low | Update the UAT report to the final decision before release | `uat-report.md` (UAT Tester) | `uat-report.md` shows Approved when the `uat` gate is approved |

## Automation Opportunities

- Add a pre-PR script check that fails on literal U+00A0 in `src/**/*.cs`
  (`pre-pr-checklist` skill / `scripts/`); verify by planting one.
- Extend `scripts/workflow-gate.sh work-protocol` to warn when a Developer entry lacks the
  strings `coverage`, `format` and `Release build`; verify by running it against the
  round-1 entry text of this item.
- Add a gate warning when `uat-report.md` still contains "Pending" while `gates.uat` is
  `approved`.

## Checklist

- [x] Release verified (v1.53.0, Release run 47672605470 success)
- [x] `work-protocol.md`, `state.json`, `code-review.md`, `uat-report.md`, git log and CI inspected
- [x] Findings clustered by theme with location and verification
- [x] No follow-up Workflow Engineer run started automatically; Maintainer decides
