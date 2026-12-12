# Retrospective: 170-reduce-binary-size

## Summary

Feature 170 shrank the static linux-musl-x64 binary from 7,984,896 to 5,470,688 bytes
(1,893,844 with LZMA), and v1.54.2 shipped with the linux-x64 asset at 1,854,877 bytes
against 3,585,551 in 1.54.1. The size goals were reached without behaviour loss
(17,940 comparison runs, 0 differences). All of the friction came from the delivery
process, not from the design: `attempts.developer` reached 3 (four Developer entries), the
Code Reviewer ran four times, the Release Manager twice, and the UAT Tester twice.
Evidence: `work-protocol.md`, `state.json`, the commit range `22b8c12f..9b155aa7`
(`docs: add design` through `chore(release): 1.54.2`), `code-review.md`, `uat-report.md`.
The CI run record (`scripts/check-workflow-status.sh list`) was not queried here; CI
facts below come from the Release Manager entries (runs 49028124212, 49029414290,
49035112633, release run 49036525605).

## What Went Well

- Specification and design hit the numeric limits (5,500,000 and 2,000,000 bytes) with
  only 29 KB headroom, and the Architect's throwaway builds predicted the size shortfall
  early. No size rework was needed after the Developer's first pass.
- Behavioural equivalence was proven mechanically (recorded JSON compatibility cases from
  the 1.54.1 binary, 17,940 old-versus-new runs), which let later rework rounds
  reuse the UAT approval and the measured sizes with a clear argument.
- Developer round 2 caught and logged the stale Docker image problem honestly.
- The Release Manager's second entry corrected the first one's wrong claim in the log.
- The release itself (first real LZMA pack and `verify-release-binary.sh`) passed.

## What Didn't

1. **CI test flake treated as a fix (cost: a full release cycle).** The first Release
   Manager pass called a passing re-run of run 49028124212 a result, although run
   49029414290 failed the same way. It then completed its stage while PR 721 was
   unmerged. Two Developer rounds, two code reviews, and a second Release Manager pass
   followed. Source: Release Manager entries 1 and 2, Developer round 3.
2. **Stale test image gave a false Docker pass.** `scripts/prepare-test-image.sh` returns
   early when `tfplan2md-test:latest` exists, so the first "Docker tests: ran, 20 passed"
   tested a pre-feature binary. Found only in Developer round 2 by luck. The script
   header even says "ensure the image is available", with no staleness check.
3. **Review finding valid by design but not reproducible, cost one attempt.** The round 3
   blocker (shared-console race) did not occur with TUnit 1.9.26 (0 overlaps in 4 runs,
   Developer round 4). It was still a correct hardening and the reviewer's remedy was
   harmless, but it needed a fourth Developer attempt beyond the cap of three, granted by
   the Maintainer. The reviewer did not state whether the race was reproducible.
4. **UAT re-scheduled although nothing user-visible changed.** `uat_required()` in
   `scripts/workflow-lib.sh` diffs `origin/main...HEAD` against the trigger paths, so any
   rework on a feature that touched output re-triggers UAT. The second UAT pass only
   argued that the approval carried over (31 footer lines differ). About 38k tokens, 1 min.
5. **Log entries bypassed or missed.** The second UAT pass had no script-written entry at
   first, the second Release Manager entry was hand-written (so the stage did not
   advance, and the entry text was later edited in the uncommitted diff), and the first
   Developer round 3 attempt used a wrong role name (`wp-append.sh` rejected it; a
   separate commit followed). The hand-edit violates the rule that `work-protocol.md` is
   append-only through `wp-append.sh`.
6. **Superseded `open_questions` stayed in state.json.** Four of six questions were
   answered by the specification's Decisions (Release Manager round 2 says so), yet they
   remain, show at every gate, and made the retrospective trigger fire. There is no
   script path to close a question.
7. **`scripts/next-issue-number.sh` hung for minutes** fetching all `copilot/*` branches
   in the shallow clone (Requirements Engineer entry). The number came from the session
   hook cache instead.
8. **Cost accounting is inconsistent.** Requirements Engineer has three Cost lines
   (one `unavailable`, two figures); the Release Manager round 1 entry carried
   `see final report` before it was replaced.

## Improvement Opportunities

| # | Priority | Change | File | Verification |
|---|----------|--------|------|--------------|
| 1 | High | Release Manager must not treat a passing re-run as resolution. If a job failed and a re-run passed, record "flake, cause unknown", check the failing test names against the last 3 runs, and do not complete the stage until the PR is merged. | `.agents/roles/release-manager.md` (Boundaries) | `scripts/validate-agents.py` passes; a sync to `.claude/agents/` shows the text |
| 2 | High | Make the test image carry the build identity: compare the image's source-tree label (for example `git rev-parse HEAD` plus dirty flag) to the working tree and rebuild when it differs. Or let `run-docker-tests.sh` pass `--force`. | `scripts/prepare-test-image.sh`, `scripts/run-docker-tests.sh` | Run twice after touching a `src/` file; the second run must rebuild. Add a case to `scripts/tests/` |
| 3 | Medium | `uat_required` should return false when the diff since the recorded UAT approval touches no trigger path (record the approved commit in `state.json` at the gate; diff against it). | `scripts/workflow-lib.sh`, `scripts/workflow-gate.sh`, `scripts/test-workflow-driver.sh` | Driver test: approved item, then a test-only commit, then `workflow-next.sh` must skip `uat-tester` |
| 4 | Medium | Code Reviewer: for concurrency or race findings state whether it was reproduced, and classify an unreproduced one as Minor with a "hardening" label unless a failing run exists. | `.agents/roles/code-reviewer.md` | `validate-agents.py`; next review with such a finding shows the label |
| 5 | Medium | Add `wp-append.sh --resolve-question <n> --by <ref>` that marks or removes superseded questions, and have the Release Manager use it after checking against the specification Decisions. | `scripts/wp-append.sh`, `.agents/roles/release-manager.md`, `scripts/test-workflow-driver.sh` | Driver test: after resolving, the retrospective trigger and gate listing no longer show the question |
| 6 | Low | Make `workflow-next.sh` refuse to advance when the last entry's role does not match and tell roles to call `wp-append.sh` after a failure instead of hand-editing; add a check in `workflow-gate.sh work-protocol` that the file contains only script-formatted entries (a hash or marker line per entry). | `scripts/workflow-gate.sh`, `scripts/wp-append.sh` | A hand-edited entry makes `workflow-gate.sh work-protocol` fail in `test-workflow-driver.sh` |
| 7 | Low | `next-issue-number.sh`: add a timeout (`timeout 20 git fetch ...`) and skip the copilot scan on expiry. | `scripts/next-issue-number.sh` | Run with a slow remote simulated (`GIT_SSH_COMMAND=sleep`); it returns in under 30 s with the warning |

## Automation Opportunities

- A pre-merge check in `workflow-gate.sh` that every CI run on the PR head has
  concluded success, and that no earlier run on the same PR failed with the same job
  name unrelated to a code change (items 1 and 8 of What Didn't).
- A CI guard that fails when a PR's Docker test run used an image older than the PR
  head, replacing the manual `--force` advice (item 2).
- Normalise Cost lines: `wp-append.sh` should accept exactly one Cost per entry and
  reject `see final report`.

## Checklist

- [x] Evidence read: work-protocol, state.json, commit range, code-review, uat-report
- [x] Findings clustered by theme, each with file and verification
- [x] CI record queried directly: no, taken from Release Manager entries (stated above)
- [x] No Workflow Engineer run started; the Maintainer decides
