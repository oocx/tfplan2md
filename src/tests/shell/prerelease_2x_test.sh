#!/usr/bin/env bash
# Tests scripts/prerelease-2x.sh in a scratch repository with a local origin and a stub for gh, so nothing real is
# tagged or pushed.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

BRANCH="feature/171-html-output"
CSPROJ="src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj"
FAILED=0
fail() { echo "FAIL: $*"; FAILED=1; }

export GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@example.invalid GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@example.invalid
export GIT_CONFIG_GLOBAL=/dev/null
git init -q --bare "$WORK/origin.git"
git init -q -b main "$WORK/repo"
cd "$WORK/repo"
mkdir -p scripts "$(dirname "$CSPROJ")" docs/features/171-html-output bin
cp "$REPO_ROOT/scripts/prerelease-2x.sh" scripts/
printf '#!/bin/sh\nexit 0\n' > scripts/validate-release-notes.sh
# gh run list prints one run of HEAD, gh run view prints the conclusion of its "Build and test" job.
printf '#!/bin/sh\ncase "$2" in list) echo "1 $(git rev-parse HEAD)" ;; view) echo "${CI_RESULT:-success}" ;; esac\n' > bin/gh
chmod +x scripts/*.sh bin/gh
export PATH="$PWD/bin:$PATH"
echo '<Version>1.0.0</Version>' > "$CSPROJ"
echo '# 2.0.0-beta.1' > docs/features/171-html-output/release-notes.md
echo original > other.txt
git add . && git commit -qm init
git remote add origin "$WORK/origin.git"
git push -q origin main
git switch -qc "$BRANCH" && git push -q origin "$BRANCH"
START="$(git rev-parse HEAD)"

run() { scripts/prerelease-2x.sh "$@" > "$WORK/out" 2>&1; }

if run 2.0.0; then fail "a stable version must be refused"; fi
run 2.0.0-beta.1 || { fail "the dry run must pass"; cat "$WORK/out"; }
[ "$(git rev-parse HEAD)" = "$START" ] && [ -z "$(git tag)" ] || fail "the dry run must change nothing"
if CI_RESULT=skipped run 2.0.0-beta.1; then fail "a run on a draft PR, with skipped jobs, is not a green CI"; fi

# A staged edit that the working tree takes back: git diff HEAD does not see it.
echo changed > other.txt && git add other.txt && echo original > other.txt
if run 2.0.0-beta.1 --push; then fail "a staged change must be refused"; fi
git restore --staged other.txt

run 2.0.0-beta.1 --push || { fail "the push must pass"; cat "$WORK/out"; }
[ "$(git diff --name-only HEAD~1 HEAD)" = "$CSPROJ" ] || fail "the release commit must change only the version file"
grep -q '<Version>2.0.0-beta.1</Version>' "$CSPROJ" || fail "the version must be set"
[ "$(git ls-remote origin refs/tags/v2.0.0-beta.1 | cut -f1)" = "$(git rev-parse HEAD)" ] || fail "the tag must be pushed"
if git log -1 --format=%B | grep -qi 'skip ci'; then fail "[skip ci] would skip the release workflow"; fi
if run 2.0.0-beta.1; then fail "an existing tag must be refused"; fi

[ "$FAILED" -eq 0 ] && echo "All tests passed."
exit "$FAILED"
