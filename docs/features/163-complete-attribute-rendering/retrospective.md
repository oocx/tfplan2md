# Retrospective: 163-complete-attribute-rendering

## Summary

Feature 163 (#695, #667, #666, #679) shipped as v1.52.0 (merge `42aa13fe`, release
`1179eb7d`). The release itself was clean: PR Validation, main CI and all 16 Release jobs
were green, and the Release Manager logged no problems. The delivery path was not clean.
`state.json` records `attempts.developer = 3` plus a Maintainer-approved fourth attempt, and
13 `open_questions`. Of the commits in `3d2beb17..46292d9e` (the cycle), 8 are `feat`, 1 is
`fix`, 5 are `test` and 33 are `docs`, so most of the churn was review, UAT and artifact
bookkeeping rather than product code.

Three rework loops, each with a different cause:

1. Code review round 1 (4 Major, 4 Minor): the completeness invariant matched values
   anywhere in the document, artifacts were stale, and lint and coverage evidence was
   missing.
2. A Maintainer specification change at UAT (F2a, compact display values), which added
   a whole task (Task 7) after approval.
3. Three CI failures on PR #705 (MD024, MD047, `RegexMatchTimeout`) that existed only
   because the Docker-category lint tests did not run, or timed out, on the developer's
   machine.

## What Went Well

- Round-1 review was effective. It caught a test that could not fail (the invariant
  matched values in sibling resources) and a real product bug (`firewall_policy_id`
  dropped under `--show-unchanged-values`). Round 2 approved after a negative test was
  added (`code-review.md`, round 2).
- The Architect's explicit `SuppressionRule` allowlist plus ADR-013 gave review something
  concrete to check. The round-1 gap (2 of 9 rules undocumented) was found by comparing
  code to docs.
- The round-4 route decision was right and was recorded. The CI fix was test-only, so the
  driver skipped UAT, and the Release Manager logged why (`open_questions`, last entry).
- The Developer logged the root renderer limitation (Large values headings not scoped per
  resource) and the unrelated `azuredevops_group_membership` empty summary segment rather
  than silently widening scope. The latter was then fixed in `66972fdd`.

## What Didn't

### 1. Docker-dependent lint tests failed late (highest cost)

- Evidence: Developer rounds 1 and 2 `Problems`: "Docker CLI is not available ... scripts/markdownlint.sh
  exited 1 ... Docker-category MarkdownLintIntegrationTests returned early locally".
  Round 3: a podman shim appeared, the same test "times out at its 2-minute limit", and
  it was declared unrelated. Round 4 then fixed MD024, MD047 and the regex timeout, all
  surfaced by PR #705 CI. Reviewer round 3 also reported 1 failing test of 2123 and
  accepted it as environment-caused.
- Effect: the green local suite ("2121 passed, 0 skipped") was not the CI signal. The
  Docker tests returned early, so "passed" included tests that did nothing. A fourth
  attempt exceeded the cap and needed Maintainer approval.
- The MD024 pattern was already on `main` (`artifacts/azuredevops-feature-096.md`), so the
  new fixture should have been checked against it once markdownlint ran.

### 2. A test that returns early counts as a pass

Same evidence as above. Nothing in the Developer, Reviewer or `pre-pr-checklist` flow
distinguishes "ran and passed" from "returned early". Round 3 and round 4 reviews both
trusted the unrelated-failure argument.

### 3. Missing tests were accepted at the gate, not fixed

- Evidence: `open_questions`: round-3 review returned REWORK for three untested F2a
  rules (multi-line exclusion, display value over 100 characters, update Before/After
  compact cells). A fourth attempt would exceed the cap, so the Maintainer accepted the
  finding "as-is". Those rules still have no tests after release.
- Effect: a known coverage gap shipped. The cap and the gap collided, and the only
  outlet was a Maintainer override, which was reasonable but leaves no follow-up item.

### 4. Specification change after approval

- Evidence: three `open_questions` raised by the Developer (F2a) supersede an earlier
  Requirements Engineer assumption ("keep resolved descriptors inline"). The Requirements
  Engineer's open question 2 had asked precisely this, and the unattended assumption was
  the opposite of what the Maintainer wanted at UAT.
- Effect: Task 7, two further review rounds, a second UAT round (PRs #133 and AzDO 118)
  and replacement of the UAT plan.

### 5. Same-family code review twice

Both round 3 and round 4 `Problems` read `reviewer: same-family-fallback` (Gemini out of
quota). Round 3's finding was useful, so the cost is mostly the loss of independence on
the largest rework. This is an environmental issue, so no change is proposed beyond
tracking it.

### 6. Review and UAT cost churn on the large item

Round 1 review used about 1.5M tokens and round 2 about 2.1M (`Cost` lines). The
Developer's round-1 log lists "Docs updated: ... (none skipped)" across five global docs,
and round 2 re-touched four of them. No Cost line exists for the Requirements Engineer,
Architect, Developer round 1/2, UAT Tester or Release Manager entries, so total cost
cannot be stated.

## Improvement Opportunities

| # | Priority | Change location | Change | Verification |
|---|----------|-----------------|--------|--------------|
| 1 | High | `.agents/skills/pre-pr-checklist/SKILL.md` (and the Developer role verify step) | Require that Docker-category tests actually execute before PR: run the Docker lint tests in isolation and state "ran, N passed", not just the suite total. If Docker or podman is absent, mark "NOT RUN LOCALLY" in the work protocol rather than "passed". | In the next item that changes fixtures or snapshots, the Developer entry names the Docker tests run; a CI-only MD0xx failure no longer appears in `attempts`. |
| 2 | High | `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintIntegrationTests.cs` and the test base | Make Docker-category tests report Skipped (visible in the summary) instead of returning early when Docker is missing. The lint sweep that times out under podman should be batched as in item 162 (`b37925e5`). | `dotnet test` summary shows a non-zero skipped count on a machine without Docker; the per-container timeout disappears with batching. |
| 3 | Medium | `src/Oocx.TfPlan2Md/MarkdownGeneration/` Large values renderer | Scope Large values headings per resource (or per attribute path) so two resources with the same large attribute do not produce MD024 siblings. Both round-4 notes flag this as the real cause. File as a feature or fix item. | New snapshot with two sibling resources sharing a large attribute lints clean without module splitting. |
| 4 | Medium | `.agents/roles/developer.md` and `scripts/` rework cap handling | When a review Major is accepted by the Maintainer for lack of attempts, record it as a follow-up (`state.json` open question is not enough). Add the three missing F2a tests as a small follow-up item. | A follow-up item exists under `docs/` that references round-3 finding 1; the three tests exist. |
| 5 | Medium | `.agents/roles/requirements-engineer.md` | When an assumption changes what a user sees in the output (inline vs Large values, here), mark it as a UAT-risk and include it in the spec approval summary so the Maintainer answers it at the spec gate, not after implementation. | The spec-approval summary lists user-visible assumptions; no post-approval spec change of this kind appears in the next feature. |
| 6 | Low | `scripts/wp-append.sh` callers (role files) | Make the `--cost`/Cost line mandatory for every role entry, or state it is unavailable. | Cost is present on all entries of the next work item's protocol. |

## Automation Opportunities

- A pre-push check (script or `scripts/workflow-gate.sh` preflight) that fails when the
  Docker-category tests did not execute (zero Docker tests run). Improvement 1 and 2 cover
  the human and test-harness halves.
- A guard test or lint step that renders every snapshot fixture and runs MD024/MD047
  through the repo's offline `markdownlint-cli2`, which the Developer already used manually
  (round 2) and found 0 errors, so it is cheap and deterministic.

## Checklist

- [x] Release verified by Release Manager (v1.52.0, all 16 jobs green)
- [x] `state.json`, `work-protocol.md`, `code-review.md`, `uat-report.md` inspected
- [x] PR commit range and cycle commits inspected
- [x] Findings clustered by theme with evidence, location and verification
- [x] Cost gaps stated rather than estimated
- [ ] Follow-up work items filed (Maintainer decides; Workflow Engineer not started)
