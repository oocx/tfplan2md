# Feature 171: HTML output (tfplan2md 2.0) — decisions and handoff

**Status:** Living document, append-only decisions · Work item 171 · Branch `feature/171-html-output`

Section numbers are shared by the four documents of this work item: [specification.md](specification.md) (§0, §2), [workflow.md](workflow.md) (§1), [architecture.md](architecture.md) (§3) and [decisions.md](decisions.md) (§4).

## Handoff

Update this section at the end of every session: what was done, how to reproduce it, what
was checked, what remains uncertain, and one suggested next step.

- **2026-12-20** — The workflow, specification and architecture are approved and split into
  this folder. The branch and the draft PR exist. **Next:** §3.7 step 0, which covers the
  PR Artifacts probe page, the review-script changes (`--base`, `--report-only`, `--model`)
  and `scripts/test-2x.sh`.

## 4. Maintainer decisions

When a decision changes, add a dated entry that names the superseded one and why it changed.

| Date | # | Decision |
|---|---|---|
| 2026-12-16 | — | One tfplan2md CLI with a shared semantic report model and independent Markdown and HTML renderers ("Option C"). |
| 2026-12-16 | — | Use our own HTML renderer built on the .NET runtime. Consider a library only if it is lightweight, modern and fully NativeAOT-compatible. |
| 2026-12-16 | — | Suspend the binary size limit for the prototype; define a new limit later. Partly superseded 2026-12-20 by R10 (the gate stays and is raised by the measured delta). |
| 2026-12-16 | — | Skip the regular staged workflow for the prototype and work in short iterations across models. Extended 2026-12-20 to all 2.x pre-release work (§1). |
| 2026-12-16 | — | Evaluate HTML designs against a complete tfplan2md report and keep the existing review features. |
| 2026-12-20 | Q1 | `--show-sensitive` together with HTML output is rejected in 2.0. Markdown-only runs keep it. |
| 2026-12-20 | Q2 | 2.0 may contain breaking changes for markdown users, limited to the list in §2.7. |
| 2026-12-20 | Q3 | Review state (mark reviewed, progress) is deferred past 2.0. |
| 2026-12-20 | Q4 | All 2.x work, including snapshot-neutral refactors, stays on the 2.x branch; rebase onto `main` before every pre-release. |
| 2026-12-20 | — | Target the latest stable Chromium-based browsers only. Interactivity uses modern CSS and declarative HTML wherever possible; JS only where CSS cannot do it (R5, R12, §3.5). |
| 2026-12-20 | — | Local development runs skip the markdown-specific tests. The full suite runs in CI and before every pre-release (§1.2). |
| 2026-12-20 | — | Periodic reviews alternate between Codex (`gpt-6.2-sol`) and Antigravity (`gemini-4-neon`), starting with Codex. `gpt-6.3-astra` only for really difficult reviews or decisions (§1.5). |
| 2026-12-20 | — | Implementation runs in one Opus session (high effort for first-of-a-kind steps, medium otherwise). Sonnet subagents take repetitive work that has a reference to copy, and mechanical tasks (§1.3). |
| 2026-12-20 | — | The PR Artifacts preview is enabled on the `oocx` account and is used for probing and UAT (§0, §1.4, §3.7 step 0). |

## Sources

The architecture combines three independent proposals and an HTML prototype. They are local
to the maintainer's machine and are not part of the repository:

- Gemini proposal: `~/.gemini/antigravity/brain/5e180eff-d142-4195-a32b-4c7886934c94/html-support-architecture.md`
- `.tmp/html-output-architecture.md` (in this checkout, untracked)
- Codex arc42 proposal: `~/.codex/worktrees/offline-report-architecture/tfplan2md/docs/architecture/arc42/html-output-proposal.md`
- Prototype gallery and its note: `docs/prototypes/plan-review.html` and `docs/prototypes/html-report.md` (untracked)
- PR Artifacts findings (third-party, 2026-12-16/17): [Sulat: GitHub PR artifacts](https://news.sulat.com/2026/12/17/github-pr-artifacts/), [About GitHub Noodles](https://docs.github.com/en/github-noodles/about-github-noodles)
