# Tasks: Review Verdict and 162 Retrospective Fixes

Source: the workflow findings in
[162's retrospective](../../features/162-net11-migration-cleanup/retrospective.md)
(findings 1, 2, 3 and 5 there), and the open items in
[161's tasks](../161-ci-speed-and-160-followups/tasks.md).

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | `code-review.sh`: an answer with no parseable verdict is retried once, then exits `2` (fall back) and names the denied actions. It never exits `1` without a routed rework. | ✅ Done | In 162, agy returned `"response":""` with `denied_actions: Bash`. The script exited 1, "treating as REWORK", but routed nothing and wrote no report. The driver reads exit 1 as "already routed to the Developer". Stub tests in `test-review-tooling.sh` cover an empty answer in self-test and in a full review: exit 2, two calls, denied actions printed, `state.json` unchanged, no `code-review.md`. These tests fail on the old script. |
| High | `codex-review.sh` had the same defect: an unparseable verdict exited 1 without routing. It now retries once and exits `2`. | ✅ Done | Found while updating the exit-code docs. A stub `codex` that writes an empty answer covers it. The test fails on the old script. |
| High | Verdict extraction (now `scripts/review-extract.sh`) also accepts prose before the JSON and a repeated JSON object in agy's `response`. | ✅ Done | Both live agy probes on this branch (`.tmp/164/agy-grep-probe.json`, `agy-pipe-probe.json`) returned that shape. The old extractor rejected both. That would have been a false REWORK, and is now a fallback. A `prose` stub covers it. Moving it to its own script keeps `code-review.sh` at 296 lines, under the ~300-line rule. |
| Medium | agy's read-only allow list adds `git blame` and `grep`. The prompt tells the reviewer to use its built-in read and search tools and not the shell. | ✅ Done | Live probe: `grep -c tfplan2md README.md` ran with no denial. `rg` was left out on purpose: `rg --pre` runs arbitrary programs, and agy grants are command prefixes. The actual command denied in 162 cannot be recovered, because agy reports only `Bash`. A piped command was not denied in the probe either. So the change makes denials rarer but cannot be shown to remove 162's cause. The retry and the fallback are the real fix. |
| Medium | `review-report.sh` escapes only `<`, as `\<`, outside code spans and fences. `&` and `>` stay as written. | ✅ Done | The rendering had one pass of escaping, not two. But `&amp;` and `&gt;` show up in the raw file and inside code spans (162: `SC8 &amp; Scope item 3`, `reports.Count &gt; 0`). Fenced code was escaped too. The fixture now has `a > b & c`, a code span with `>`, `&&` and `<`, and a fence with `List<T>`. It checks there are no entities and still runs markdownlint 0.20.0. Sample: `.tmp/164/sample-code-review.md`. |
| Medium | Requirements Engineer: search-based success criteria must be case-insensitive and cover badges and URLs, hyphenated forms and table cells. Run them on `main` and list the expected hits. | ✅ Done | 162's SC8 pattern missed the README `.NET-10.0` badge and the `architecture.md` table rows. That cost a rework round. |
| Low | Release Manager: a CI rerun or a flaky test goes in the work-protocol `--problems` field with the run ID, job, test and reason, never `None`. | ✅ Done | 162's `Build and test` rerun for a regex timeout was logged as `None`. The Retrospective found it only from the run history. |
| Low | `docs/workflow.md` and the `run-workflow` exit-code table now say that a missing verdict exits 2, and only a real REWORK verdict exits 1. | ✅ Done | The doc said "treats anything else as REWORK", which is no longer true and never matched the driver's table. |
| Medium | `DocumentationAlignmentTests` regex timeout flake (`implement.*IProviderModule\|IProviderModule.*extend`, `Singleline`, 1 s timeout). | ➡️ Handed off | Developer-owned C# test code (162 retrospective finding 4, improvement 4). Needs its own feature or fix item. |
| Low | `workflow-gate.sh` guard against `&amp;`, `&gt;` or `&lt;` in `code-review.md`. | ⏸️ Deferred | The renderer no longer emits entities, and a test pins that. A guard would catch only entities the reviewer wrote itself. Revisit if one shows up. |
| Low | 162's `design.md` still names `MarkdownLintFixture` as the parser host. | ⏸️ Not ours | Architect-owned. Noted in 162's retrospective only. |
| Low | The `gemini` CLI branch of `code-review.sh` has never been run. | ⏸️ Deferred | Carried over from 161. There is still no `gemini` CLI here. The `agy` path is the one that runs, and its live self-test passed on this branch. |
| Low | arc42 installer warning (`152-skill-frontmatter`). | ⏸️ Deferred | Carried over from 161. Still not reproduced. |

## Verification

- `scripts/test-review-tooling.sh`: 46 passed, 0 failed. Against the old
  `code-review.sh`, `review-report.sh` and `codex-review.sh`, the new cases fail
  (11 failures).
- `scripts/test-workflow-driver.sh`: 95 passed, 0 failed.
- `scripts/code-review.sh --self-test --reviewer gemini` (live agy, `gemini-4-neon`): ok.
- `scripts/validate-agents.py`: 0 errors. `scripts/sync-agent-config.sh --check`: in sync.
- markdownlint-cli2 0.20.0 on the changed docs and the sample report: 0 errors.
- No C# changed, so `dotnet test` was not run.
