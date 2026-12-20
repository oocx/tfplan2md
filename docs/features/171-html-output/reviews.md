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
| 5 | 2026-12-20 | Codex (`gpt-6.2-sol`) | `2698de3b..59c5914a` | REWORK (2 Blocker, 5 Major), fixed on the branch except one Major left to the maintainer | [reviews/05-codex.md](reviews/05-codex.md) |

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

**Review #5 fixes:**

- `27e6a7d8`: the word diff tokenizes by text element, so a surrogate pair or an emoji sequence is never split
  (Blocker). It compares each line pair once and caps the token matrix at 65,536 cells (Major).
- `12f8cd1c`: a filter or search keeps a merged child that matches when its parent does not (Blocker). The child
  shows, opens and counts as a card of its own, which also fixes the search match that stayed behind a closed parent
  (Major). Print keeps every attribute row and prints the full resource IDs (Major). The light-theme diff markers
  reach 4.5:1, which a browser test measures in both themes (Major).
- `80fca7e3`: html-validate's `no-trailing-whitespace` is off. The line breaks of a large value now sit inside its
  line elements, and a value line may end in spaces.

**Open, for the maintainer:** "Global expansion conflicts with native disclosure controls". Expand all and Collapse
all are CSS overrides of `::details-content`. While one is selected, a card's own toggle changes its `open` state
(and what assistive technology announces) but not what is shown, until "As rendered" is chosen again. CSS cannot set
`open`. A fix needs either the script (set `open` on every card when the mode changes, with the CSS override kept for
the no-script case), which goes beyond "search, clipboard and keyboard only", or dropping the two modes.

**Next review:** #6, Antigravity (`gemini-4-neon`), from `59c5914a` (after a rebase, pass the rebased commit with the subject "docs(171): hand off alpha.2 interactivity before review #5").
