## Faster PR Validation and 160 review-tooling follow-ups

Internal workflow and CI update (no shipped CLI or user-facing output changes):

- PR Validation now runs as parallel jobs (`changes`, `checks`, `website`, `format`, `test-image`, `container-smoke`, `docker-tests`, `build-test` and the native ARM64 job) instead of one sequential `Validate PR` job. The AMD64 test image is built once and shared as an artifact, and a shared `.github/actions/dotnet-restore` action adds the NuGet cache. `build-test` runs `Category!=Docker` and `docker-tests` runs `Category=Docker`, so every test still runs. `dotnet test`, the coverage enforcer and the demo use `--no-build`.
- A change to `pr-validation.yml` or `.github/actions/` runs the full validation. A `.gitignore`-only change does not.
- New `scripts/review-report.sh` renders `code-review.md` (verdict, cost, markdownlint-clean prose) for `code-review.sh` and `codex-review.sh`, and `scripts/review-diff.sh` caps the diff embedded in the review prompt at 400 KB.
- `workflow-gate.sh release-notes` (part of `all`) now fails when `release-notes.md` is missing, and PR Validation runs the same check for every PR. The workflow-tooling path list lives once in `.agents/workflow.json`.
- Workflow-owned wording now says .NET 11.
