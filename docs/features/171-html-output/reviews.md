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

**Next review:** #5, Codex (`gpt-6.2-sol`), from `2698de3b` (after a rebase, pass the rebased commit with the subject "fix(html): open row groups only when rows follow").
