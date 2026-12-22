# Feature 171: HTML output (tfplan2md 2.0) — development workflow

**Status:** Approved by the maintainer 2026-12-20 · Work item 171 · Branch `feature/171-html-output`

Section numbers are shared by the four documents of this work item: [specification.md](specification.md) (§0, §2), [workflow.md](workflow.md) (§1), [architecture.md](architecture.md) (§3) and [decisions.md](decisions.md) (§4).

## 1. Development workflow for 2.x pre-releases

### 1.1 Branch and work item

- **One work item, one long-lived branch:** `feature/NNN-html-output`, folder
  `docs/features/NNN-html-output/` (reserve `NNN` with the `next-issue-number` skill).
- The folder holds `specification.md` (§2 of this file), `architecture.md` (§3), a
  `decisions.md` log (dated, append-only, superseding entries reference the old one — the
  convention from the prototype note), and `release-notes.md` (rewritten per pre-release).
- No `state.json` stages and no per-change role hand-offs on the branch. `work-protocol.md`
  only records pre-releases and gate outcomes.
- **Open a draft PR to `main` on day one.** The PR is the single place to attach UAT HTML
  artifacts and, when it is asked for, to watch CI. PR Validation and UAT artifact validation
  skip draft PRs (decision 2026-12-20, §4), so pushes to the branch start no CI runs. To run
  the full CI, mark the PR ready for review (`gh pr ready 722 -R oocx/tfplan2md`); return it to
  draft with `gh pr ready 722 -R oocx/tfplan2md --undo` once CI is green. **Safe order:** push
  while the PR is a draft, wait until the runs of that push have finished, then mark it ready, and
  do not push again until the full run has finished. Judge the run by its own jobs, by run ID:
  `Build and test` and the Docker, ARM64 and formatting jobs must have run. A green `Validate PR`
  alone proves nothing, because it also passes when a draft run skipped every job. CodeQL (GitHub's
  default setup) still runs on every push.

### 1.2 Iteration loop (per change)

Maintainer + one session (any model), short cycles, same as the prototype:

1. Pick one item from the parity checklist (§2.4) or quick-win list (§2.5).
2. Implement with tests. Rules that stay in force: conventional commits, docs updated with
   code, markdown snapshot changes only with `SNAPSHOT_UPDATE_OK` and a reason.
   **Local runs skip the markdown-specific tests** (`scripts/test-2x.sh`, a
   `--treenode-filter` wrapper around `test-with-timeout.sh`): it skips `MarkdownGeneration`
   rendering/snapshot tests, `RenderTargets`, markdown end-to-end and Docker tests, markdownlint
   and the HtmlRenderer/ScreenshotGenerator dev-tool tests. It runs Architecture, CLI,
   Parsing, Platforms, Providers' model tests, the shared `Reporting` tests (they move there
   with the code) and all HTML tests. CI does not run on the draft PR (§1.1), so run the full suite
   locally (`scripts/test-2x.sh --all`) before each push. Red markdown tests do not block the
   next change, but they must be fixed before a pre-release.
3. Regenerate the HTML demo (`artifacts/comprehensive-demo.html`) and show it.
4. Commit. Tick the checklist item.

Dropped on the branch: Requirements Engineer/Architect hand-offs, per-change Code Reviewer,
per-change UAT, Release Manager, retrospective.

### 1.3 Models and effort for implementation

Claude models are Opus 5.6 (`claude-opus-5-6`) and Sonnet 5.6 (`claude-sonnet-5-6`), since
2026-12-21 (§4).

One Opus session does the work itself. It hands only well-defined, repetitive tasks to Sonnet
subagents. There is no separate "advisor" and "developer": a cold-started developer agent
would have to re-learn what the session already knows. The alternating cross-family reviews
(§1.5) provide the second opinion.

| Work | Model / effort | Where it runs |
|---|---|---|
| First-of-a-kind design: the PR Artifacts probe (§3.7 step 0), extracting the shared model, `HtmlWriter` and the security rules, the first provider view model + HTML view, the CSS structure, hard bugs | Opus, **high** | Main session |
| Normal implementation following an established pattern: parity checklist items, sections, generic views, tests | Opus, **medium** | Main session |
| Repetitive work with a reference to copy (e.g. "NSG HTML view, built like the firewall view, these tests must pass"), snapshot/test scaffolding, CSS for one component | Sonnet | Subagent with a precise brief; parallel only when the subagents touch different files |
| Mechanical work: regenerating demos, scanning test or CI output, renaming across files | Sonnet (or Haiku) | Subagent |
| Reviews | Codex `gpt-6.2-sol` / Antigravity `gemini-4-neon`, alternating; `gpt-6.3-astra` only for hard cases | Review scripts (§1.5) |

- **Why Opus, not Sonnet, for the early steps:** they carry hidden rules. Masking happens
  before rendering, every attribute is shown even without a special view, markdown output stays
  byte-identical while code moves, and nothing is fetched from the network. Missing one of
  these produces code that looks right but is subtly wrong, which costs more to undo than the
  savings. Once the first provider view exists as a pattern, the remaining provider views go to
  Sonnet.
- **One session per delivery step**, not one endless session. This document plus a short
  handoff section in `decisions.md` lets each new session start cheaply.
- Raise effort to high only for first-of-a-kind steps, then go back to medium.
- Fable stays out of the normal loop. It is the Claude-side escalation, used as rarely as Astra.

### 1.4 Pre-release (when the maintainer decides)

The existing pipeline already supports this: a pushed `v*` tag triggers `release.yml`, a
version with `-` is marked as GitHub pre-release, and Docker gets only
`oocx/tfplan2md:<version>` (no `latest`, `major`, `minor`). Versionize does not run off `main`.

Per pre-release (automate as `scripts/prerelease-2x.sh`):

1. Rebase the branch onto `origin/main`; **full** test run, markdown tests included; mark the
   PR ready for review so CI runs (§1.1), wait for it to be green, then return it to draft.
2. A review (§1.5) if commits arrived since the last one.
3. Maintainer UAT: attach the comprehensive-demo HTML to the draft PR as a PR Artifact,
   pinned to the head commit (`gh pr-artifact publish <pr> artifacts/comprehensive-demo.html`).
   Check it in the Artifacts tab preview and in Chrome/Edge opened from disk, with
   scripts enabled and disabled.
4. Set `<Version>2.0.0-alpha.N</Version>`, update `release-notes.md`, commit
   `chore(release): 2.0.0-alpha.N`, tag `v2.0.0-alpha.N`, push branch and tag.

`scripts/prerelease-2x.sh <version>` checks the preconditions of steps 1 to 3 that a script can check and does a dry
run; with `--push` it does step 4. The release commit must **not** say `[skip ci]`: GitHub applies it to the tag push
as well, and `release.yml` would never start. (Stable releases are not affected, because `workflow_run` starts them.)
If a release job fails, use "Re-run failed jobs" on the run. Do not start `release.yml` by hand for a pre-release:
its build jobs check out the ref of the run, which would be `main`.

Naming: `alpha.N` while parity is incomplete → `beta.N` once parity is complete →
`rc.N` once scope is frozen → `2.0.0`.

**To verify before alpha.1** (pipeline paths never exercised for a non-`main` tag):
release-note discovery (`gh release list` may pick an interleaved 1.x release as "previous"),
website deploy skip (already gated on `is_prerelease`), Homebrew/winget publishing for
pre-releases, and SLSA provenance for tags not on `main`.

### 1.5 Reviews by other model families

Periodic, not per change. Reviewers alternate between the two CLIs available on WSL:

| Review # | Reviewer | CLI | Model (`.agents/tiers.json` → `deep`) |
|---|---|---|---|
| 1, 3, 5, … | Codex | `codex` via `scripts/codex-review.sh` | `gpt-6.2-sol` |
| 2, 4, 6, … | Antigravity | `agy` via `scripts/code-review.sh --reviewer gemini` | `gemini-4-neon` |

- **When:** after each completed delivery step (§3.7) and before every pre-release if there
  are unreviewed commits. The maintainer can ask for one at any time.
- **Scope:** only the commits since the previous review (`<last-reviewed-sha>..HEAD`), not the
  whole branch diff against `main`.
- **Log:** `docs/features/NNN-html-output/reviews.md`, one row per review (number, date,
  reviewer and model, range, verdict, link to the report). The last row says who is next.
- **Escalation:** for a really difficult review or architecture decision, use Codex with
  `gpt-6.3-astra` instead of Sol. It uses up the 5-hour Codex quota quickly, so only use it
  when the maintainer asks for it or the reason is noted in `reviews.md`.
- If the family whose turn it is wrote most of the reviewed changes, swap the order for that
  review, so the reviewer is never the author.
- Findings are fixed on the branch as ordinary commits. There is no REWORK routing through
  `state.json`.
- **Script flags (added in step 0):** both review scripts take `--base <ref>` (review
  `<ref>...HEAD` instead of `origin/main...HEAD`), `--report-only` (write the report and print
  the verdict, never read or change `state.json`/`work-protocol.md`, never route REWORK; exit 1
  still means REWORK) and `--model <id>` (codex `-m`, agy/claude `--model`), plus `--report <file>`
  for the report path. A 2.x review always passes the model explicitly:

  ```bash
  scripts/codex-review.sh --report-only --model gpt-6.2-sol --base <last-reviewed-sha> \
      --report docs/features/171-html-output/reviews/01-codex.md docs/features/171-html-output
  scripts/code-review.sh --reviewer gemini --report-only --model gemini-4-neon --base <last-reviewed-sha> \
      --report docs/features/171-html-output/reviews/02-gemini.md docs/features/171-html-output
  ```

  An explicit `--base` must be an ancestor of HEAD. After a rebase the last reviewed SHA is
  gone from the branch, and the scripts refuse it (exit 4) instead of silently reviewing a
  wider range. Pass the rebased commit with the same subject (`reviews.md` records the subject
  next to the SHA), found with `git log --format='%h %s' origin/main..HEAD`. Exit 4 always
  means "called wrongly, no review ran"; only exit 1 means REWORK.

  `.agents/tiers.json` still says `gpt-5.6-sol` for `deep.codex`; that one-line fix belongs on
  `main`, because 1.x uses the same file, and is left to the maintainer. The scripts always pass
  `-m`, so they never fall back to the local Codex default (currently `gpt-6.3-astra` in
  `~/.codex/config.toml`).

### 1.6 Coexistence with 1.x

- 1.x keeps the full workflow on `main`. The branch rebases onto `main` at least before every
  pre-release, so 1.x fixes flow into 2.x. (Tags of earlier pre-releases keep their commits
  alive after a rebase.)
- **Divergence risk:** 2.x restructures `MarkdownGeneration`, which 1.x keeps changing.
  Decision (Q4): all 2.x work, including snapshot-neutral refactors, stays on the branch.
  Reconsider upstreaming the extraction steps if a rebase becomes painful.
- 1.x security fixes after 2.0: keep a `release/1.x` branch only if needed; not created up front.

### 1.7 Final 2.0

Back to the normal workflow for the last mile: spec approval of the final specification,
Code Reviewer, UAT, Release Manager. Set `<Version>2.0.0</Version>` (the "pre-set version"
path in `ci.yml` tags it without Versionize), rebase-merge, retrospective. Before the merge,
decide whether the draft-PR CI skip in `pr-validation.yml` and `uat-validate.yml` stays for
1.x-style work or is reverted.
