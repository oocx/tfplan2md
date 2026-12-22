#!/usr/bin/env bash
# Publish a 2.x pre-release from feature/171-html-output
# (docs/features/171-html-output/workflow.md §1.4).
#
# Checks the preconditions, sets <Version>, commits, tags and pushes branch and
# tag together. The pushed tag starts .github/workflows/release.yml, which
# publishes a GitHub pre-release and one Docker tag. That cannot be undone
# cleanly, so the default is a dry run that changes nothing.
#
# Usage:
#   scripts/prerelease-2x.sh <version> [--push]
#
#   <version>   2.<minor>.<patch>-(alpha|beta|rc).<n>, for example 2.0.0-beta.1
#   --push      really commit, tag and push; without it nothing is changed
#
# Exit codes: 0 ready (dry run) or published, 1 a precondition failed, 2 usage.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

BRANCH="feature/171-html-output"
REPO="oocx/tfplan2md"
CSPROJ="src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj"
NOTES="docs/features/171-html-output/release-notes.md"

usage() { sed -n '2,17p' "$0"; }

VERSION=""
PUSH=0
while [ $# -gt 0 ]; do
    case "$1" in
        --push) PUSH=1 ;;
        -h|--help) usage; exit 0 ;;
        -*) echo "error: unknown option $1" >&2; exit 2 ;;
        *) [ -z "$VERSION" ] || { echo "error: only one version" >&2; exit 2; }; VERSION="$1" ;;
    esac
    shift
done
[ -n "$VERSION" ] || { usage >&2; exit 2; }
# A version without a suffix would be published as a stable release: "latest" on
# Docker Hub, Homebrew, "Latest" on GitHub. It must never get past this line.
if ! [[ "$VERSION" =~ ^2\.[0-9]+\.[0-9]+-(alpha|beta|rc)\.[0-9]+$ ]]; then
    echo "error: '$VERSION' is not a 2.x pre-release version such as 2.0.0-beta.1" >&2
    exit 2
fi
TAG="v$VERSION"

FAILED=0
check() { # <description> <command...>
    local description="$1"; shift
    if "$@"; then echo "ok    $description"; else echo "FAIL  $description"; FAILED=1; fi
}

on_branch() { [ "$(git branch --show-current)" = "$BRANCH" ]; }
# Both comparisons: a staged edit that the working tree takes back is invisible to "diff HEAD".
tree_is_clean() { git diff --quiet && git diff --cached --quiet; }
is_pushed() { [ "$(git rev-parse HEAD)" = "$(git rev-parse "refs/remotes/origin/$BRANCH")" ]; }
contains_main() { git merge-base --is-ancestor refs/remotes/origin/main HEAD; }
tag_is_free() {
    local remote
    remote="$(git ls-remote --tags origin "refs/tags/$TAG")" || return 1
    [ -z "$remote" ] && ! git rev-parse --verify --quiet "refs/tags/$TAG" >/dev/null
}
notes_name_version() { grep -qF "$VERSION" "$NOTES"; }
notes_are_valid() { scripts/validate-release-notes.sh >/dev/null; }

# A successful PR Validation run with only documentation committed after it. On a
# draft PR the run also ends as "success" although every job was skipped, so the
# "Build and test" job itself must have passed.
ci_is_green() {
    local id sha
    while read -r id sha; do
        [ -n "$sha" ] || continue
        git merge-base --is-ancestor "$sha" HEAD 2>/dev/null || continue
        if git diff --quiet "$sha" HEAD -- . ':(exclude)docs' ':(exclude)website' &&
            [ "$(GH_PAGER=cat gh run view "$id" -R "$REPO" --json jobs \
                --jq '.jobs[] | select(.name == "Build and test") | .conclusion' </dev/null)" = "success" ]; then
            echo "      PR Validation passed on ${sha:0:8}"
            return 0
        fi
    done < <(GH_PAGER=cat gh run list -R "$REPO" --workflow pr-validation.yml --branch "$BRANCH" \
        --status success --limit 20 --json databaseId,headSha --jq '.[] | "\(.databaseId) \(.headSha)"')
    return 1
}

git fetch --quiet --no-tags origin "+refs/heads/main:refs/remotes/origin/main" \
    "+refs/heads/$BRANCH:refs/remotes/origin/$BRANCH"

echo "Preconditions for $TAG at $(git rev-parse --short HEAD):"
check "on $BRANCH" on_branch
check "no uncommitted changes to tracked files" tree_is_clean
check "HEAD is what origin/$BRANCH has" is_pushed
check "the branch contains origin/main" contains_main
check "tag $TAG does not exist, here or on origin" tag_is_free
check "$NOTES names $VERSION" notes_name_version
check "release notes are valid" notes_are_valid
check "full CI passed (only docs/ and website/ changed since)" ci_is_green

if [ "$FAILED" -ne 0 ]; then
    echo "Not ready: fix the failed checks first. Nothing was changed." >&2
    exit 1
fi

if [ "$PUSH" -ne 1 ]; then
    cat <<EOF
Dry run: nothing was changed. With --push this would
  1. set <Version>$VERSION</Version> in $CSPROJ
  2. commit "chore(release): $VERSION" and create tag $TAG
  3. push $BRANCH and $TAG in one atomic push, which starts the release
EOF
    exit 0
fi

sed -i "s#<Version>[^<]*</Version>#<Version>$VERSION</Version>#" "$CSPROJ"
grep -qF "<Version>$VERSION</Version>" "$CSPROJ" || { echo "error: could not set the version in $CSPROJ" >&2; exit 1; }
# No [skip ci] here: GitHub applies it to tag pushes as well, so the release
# workflow would never start. (Stable releases are started by workflow_run instead.)
git commit --quiet -m "chore(release): $VERSION" -- "$CSPROJ"
git tag "$TAG"
git push --atomic origin "HEAD:refs/heads/$BRANCH" "refs/tags/$TAG"
echo "Pushed $TAG. Follow the release: gh run list -R $REPO --workflow release.yml --limit 1"
