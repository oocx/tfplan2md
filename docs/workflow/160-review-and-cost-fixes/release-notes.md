## Cross-family review and workflow cost fixes

Internal workflow and tooling update (no shipped CLI or user-facing output changes):

- Fixed the cross-family code review in `scripts/code-review.sh`: `agy` no longer receives a bare `--print`, read-only `git`, `ls` and `cat` commands are allowed in plan mode, and the diff is embedded in the prompt. A CLI usage error now exits 3 without a retry, and an absent CLI or transient failure exits 2. Added `--self-test` and `--print-command`, and the reviewer's token and duration figures are recorded.
- `scripts/agent-doctor.sh` checks `claude` and `gemini`/`agy` and has `--reviewer-smoke`, which `run-workflow` runs before the first Developer attempt. `scripts/workflow-gate.sh` requires an open question for a `same-family-fallback` review. New `scripts/test-review-tooling.sh` covers this and runs in PR Validation.
- Cut rework cost: UAT artifact freshness ignores `src/tests/`, `uat_trigger_paths` now includes `Providers/`, `Platforms/` and snapshots, `scripts/uat-run.sh` has `--check-only`, `state.json.lock` is git-ignored, and `scripts/wp-append.sh` accepts `--tokens` and `--duration`.
- `scripts/update-test-snapshots.sh` restores snapshots it does not regenerate, `scripts/validate-snapshot-changes.sh` now watches the real TUnit snapshot path (the CI check had been a no-op), and `scripts/generate-release-screenshots.sh` crops to the size limit.
