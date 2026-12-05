## Review verdict routing and 162 retrospective fixes

Internal workflow update (no shipped CLI or user-facing output changes):

- `scripts/code-review.sh` and `scripts/codex-review.sh` retry an empty or unparseable reviewer verdict once, then exit `2` (fall back to another reviewer) and print the denied actions. Exit `1` now follows only a real REWORK verdict that was routed to the Developer. Previously an empty answer exited `1` with nothing routed and no report written.
- Verdict extraction moved to `scripts/review-extract.sh`. It also accepts prose before the JSON and a repeated JSON object, both seen in live agy output.
- The agy read-only allow-list adds `git blame` and `grep`, and the prompt steers the reviewer to its built-in read and search tools. The command denied in 162 could not be identified, so this makes denials rarer but is not proven to remove that cause.
- `scripts/review-report.sh` escapes only `<` outside code, so `>` and `&` no longer show as HTML entities in `code-review.md`.
- Requirements Engineer guidance: search-based success criteria must be case-insensitive and cover badges, URLs, hyphenated forms and table cells. Release Manager guidance: CI reruns and flaky tests are logged in Problems.
- `docs/workflow.md` and the `run-workflow` exit-code table now state that a missing verdict exits `2`.
