# Feature 171: HTML output (tfplan2md 2.0) — reviews

Periodic cross-family reviews, alternating between Codex and Antigravity (see
[workflow.md](workflow.md) §1.5). Each review covers only the commits since the previous one.
Add one row per review. Put the full report in `reviews/NN-<reviewer>.md`.

| # | Date | Reviewer (model) | Range | Verdict | Report |
|---|---|---|---|---|---|
| 1 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `2787fe09..bfb6d1e0` | REWORK (1 Blocker, 3 Major), fixed on the branch | [reviews/01-codex.md](reviews/01-codex.md) |
| 2 | 2026-12-20 | Antigravity (`gemini-4-neon`) | `0b56581d..cbc052c7` | APPROVED (2 Major, 3 Minor, 2 Suggestion), fixed on the branch | [reviews/02-gemini.md](reviews/02-gemini.md) |
| 3 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `ae12e38d..0024992c` | REWORK (2 Blocker, 5 Major), fixed on the branch except one Major declined by the maintainer | [reviews/03-codex.md](reviews/03-codex.md) |

**Review #3 fixes** (`8520c8d0`): Azure DevOps provider secrets are hidden in the HTML rows (sentinel
test), the clear verdict names output and action changes, every id goes through one allocator (whole-document
uniqueness and link test), masked drifted collections show `(sensitive)`, the navigator lists merged children,
and the tests compose the production HTML renderer. The snapshot marker is in that commit. **Declined:** "the
default preview loses resource navigation" — the maintainer asked for the navigator to be hidden below the wide
layout, because stacked above the report it pushed the report a long scroll down in the default preview.

**Next review:** #4, Antigravity (`gemini-4-neon`), from the commit "docs: log review #3 for 171 and its fixes"
(after a rebase, pass the rebased commit with that subject).
