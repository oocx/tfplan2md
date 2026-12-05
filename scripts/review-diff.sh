#!/usr/bin/env bash
# Print the diff under review for embedding in a reviewer prompt, within a size cap.
#
# The full diff goes into the prompt so the review does not depend on the
# reviewer being allowed to run git. A large diff (regenerated snapshots, lock
# files) could push the prompt past the reviewer's context, so files are added
# whole, in diff order, while they fit in REVIEW_DIFF_MAX_BYTES; the rest are
# listed by name with the command that shows them.
#
# Usage:
#   scripts/review-diff.sh <base-ref>
#   REVIEW_DIFF_MAX_BYTES=400000 scripts/review-diff.sh origin/main
set -euo pipefail

BASE="${1:?usage: scripts/review-diff.sh <base-ref>}"
MAX_BYTES="${REVIEW_DIFF_MAX_BYTES:-400000}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RANGE="$BASE...HEAD"

git -C "$REPO_ROOT" diff --stat "$RANGE"
echo

total="$(git -C "$REPO_ROOT" diff "$RANGE" | wc -c)"
if [ "$total" -le "$MAX_BYTES" ]; then
    git -C "$REPO_ROOT" diff "$RANGE"
    exit 0
fi

used=0
omitted=()
while IFS= read -r -d '' file; do
    size="$(git -C "$REPO_ROOT" diff "$RANGE" -- "$file" | wc -c)"
    if [ $((used + size)) -le "$MAX_BYTES" ]; then
        git -C "$REPO_ROOT" diff "$RANGE" -- "$file"
        used=$((used + size))
    else
        omitted+=("$file")
    fi
done < <(git -C "$REPO_ROOT" diff -z --name-only "$RANGE")

echo
echo "## Diff truncated"
echo
echo "The diff is $total bytes; the cap is $MAX_BYTES. These files are not shown"
echo "above. Read each one with \`git diff $RANGE -- <path>\` if it matters:"
echo
printf -- '- %s\n' "${omitted[@]}"
