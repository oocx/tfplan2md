# Tasks: 163 Retrospective Fixes

Source: the improvements in
[163's retrospective](../../features/163-complete-attribute-rendering/retrospective.md),
and the open items in [164's tasks](../164-review-verdict-and-retro-162-fixes/tasks.md).

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | New `scripts/run-docker-tests.sh`: checks Docker (or a podman shim) and both images first, runs only `Category=Docker`, and prints `Docker tests: ran, N passed`, `... failed`, `TIMED OUT` or `NOT RUN LOCALLY (<reason>)`, with exit 0, 1 or 2. It reads the markdownlint image from `MarkdownLintFixture.cs`, so the two cannot drift. | ✅ Done | Retro improvement 1 and the first automation idea. In 163 the Docker tests returned early and counted as passed, which hid MD024, MD047 and a timeout until PR CI. Because the script checks every precondition before running, an early return cannot happen. Run here under podman: `Docker tests: ran, 15 passed` in 38 s. |
| High | Developer role, `pre-pr-checklist` and `run-dotnet-tests`: run `scripts/run-docker-tests.sh` and copy its line into the work protocol. A Docker-category failure or timeout is the Developer's to fix, not "environment, unrelated". | ✅ Done | Retro improvement 1. The Developer's round-3 entry called the timeout unrelated, and the next round fixed three CI failures. |
| High | Code Reviewer: a missing `Docker tests:` line is a Major when `src/` or test data changed. Never accept a failing Docker-category test as caused by the environment. | ✅ Done | Retro finding 2: reviews in rounds 3 and 4 both accepted the "unrelated" argument. |
| High | Docker-category tests report Skipped instead of passing early, and the podman timeout is checked. | ➡️ Handed off: [#708](https://github.com/oocx/tfplan2md/issues/708) | Retro improvement 2. Developer-owned C# test code, so it needs a feature or fix item. The script above covers the process side until then. |
| Medium | `wp-append.sh --accept-finding "..." --follow-up "#N"` stores the finding in `state.json` → `accepted_findings` and refuses to run without a follow-up. `workflow-next.sh` names it in the blocked message. `workflow-gate.sh status` lists accepted findings. The Release Manager lists them in the PR. | ✅ Done | Retro improvement 4, workflow half. In 163 the Maintainer accepted three untested rules at the cap and the only record was an open question. A follow-up is now required to accept a finding. The change sits in the driver and scripts, not in `developer.md` as the retro suggested, because the driver records the acceptance and the Developer does not. |
| Medium | Tests for the three F2a rules (round-3 Major finding 1). | ➡️ Handed off: [#707](https://github.com/oocx/tfplan2md/issues/707) | Retro improvement 4, product half. Developer-owned test code. |
| Medium | Large values headings scoped per resource, so sibling resources do not produce MD024. | ➡️ Handed off: [#706](https://github.com/oocx/tfplan2md/issues/706) | Retro improvement 3. Product renderer change. |
| Medium | `wp-append.sh --question ... --visible` marks a question whose answer changes the visible output. At a gate, `workflow-next.sh` lists those first under their own heading. The Requirements Engineer uses `--visible` and shows each option's output in the spec. The driver asks each one on its own. | ✅ Done | Retro improvement 5. 163's open question 2 asked exactly the F2a question, but the assumption was the opposite of what the Maintainer wanted and came back at UAT as Task 7. |
| Low | Every work-protocol entry needs a Cost line. `workflow-gate.sh work-protocol` fails an entry without one, for items created from 2026-12-06. `wp-append.sh --cost-unavailable "<why>"` records an honest gap, and `review-report.sh` writes it when the reviewer CLI reports no usage. | ✅ Done | Retro improvement 6. Five 163 entries had no cost, so the total could not be stated. The driver was already told to record cost, but the instruction alone did not make it happen. The cut-off date keeps items already in flight from being blocked. |
| Low | Guard test that renders every snapshot fixture and lints it offline with `markdownlint-cli2`. | ⏸️ Deferred | Retro automation idea 2. `Lint_AllTestPlans_PassAllRules` already lints every TestData plan in one container run, and `run-docker-tests.sh` now makes sure it really runs. Revisit if an MD0xx failure reaches CI again. |
| Low | Same-family review fallback (Gemini out of quota) in 163 rounds 3 and 4. | ⏸️ Tracking only | Retro finding 5. Environmental. The existing gate check already requires the open question, and 163 recorded it. |
| Medium | `DocumentationAlignmentTests` regex timeout flake (164, handed off). | ✅ Done elsewhere | Fixed in 163 round 4 with `RegexOptions.NonBacktracking`. |
| Low | `workflow-gate.sh` guard against HTML entities in `code-review.md` (164). | ⏸️ Deferred | Carried over. No entity has shown up since. |
| Low | The `gemini` CLI branch of `code-review.sh` has never been run (161, 164). | ⏸️ Deferred | Carried over. No `gemini` CLI here, and the `agy` path is the one in use. |
| Low | arc42 installer warning (`152-skill-frontmatter`). | ⏸️ Deferred | Carried over. Still not reproduced. |

## Verification

- `scripts/test-workflow-driver.sh`: 104 passed, 0 failed. Against the old `wp-append.sh`,
  `workflow-gate.sh` and `workflow-next.sh`, the new cases fail (6 failures).
- `scripts/test-review-tooling.sh`: 47 passed, 0 failed (new case: a review without usage
  figures records the cost as unavailable).
- `scripts/run-docker-tests.sh` under podman 6.2.1: `Docker tests: ran, 15 passed`.
- `scripts/validate-agents.py`: 0 errors, 0 warnings. `scripts/sync-agent-config.sh --check`: in sync.
- No C# changed, so `dotnet test` was not run.
