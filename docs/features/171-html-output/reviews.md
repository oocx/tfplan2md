# Feature 171: HTML output (tfplan2md 2.0) — reviews

Periodic cross-family reviews, alternating between Codex and Antigravity (see
[workflow.md](workflow.md) §1.5). Each review covers only the commits since the previous one.
Add one row per review. Put the full report in `reviews/NN-<reviewer>.md`.

| # | Date | Reviewer (model) | Range | Verdict | Report |
|---|---|---|---|---|---|
| 1 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `2787fe09..bfb6d1e0` | REWORK (1 Blocker, 3 Major), fixed on the branch | [reviews/01-codex.md](reviews/01-codex.md) |

**Next review:** #2, Antigravity (`gemini-4-neon`), from the last commit of the review #1
fixes, subject "docs: log review #1 for 171 and its fixes" (after a rebase, pass the rebased
commit with that subject).
