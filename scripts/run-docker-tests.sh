#!/usr/bin/env bash
# Run the Docker-category tests and say whether they really ran.
#
# The Docker-category tests (container tests and markdownlint tests) return early,
# and are reported as passed, when Docker or their image is missing. A green suite
# total therefore does not show that they ran. In feature 163 three CI-only
# failures (MD024, MD047, a timeout) got through that way.
#
# This script checks every precondition first, so an early return cannot happen,
# then runs only the Docker category and prints one line to copy into the
# work protocol:
#
#   Docker tests: ran, N passed
#   Docker tests: ran, N passed, F failed
#   Docker tests: NOT RUN LOCALLY (<reason>)
#
# Usage:
#   scripts/run-docker-tests.sh [--no-build] [--timeout-seconds <n>]
#
# Exit codes:
#   0  the tests ran and passed
#   1  the tests ran and at least one failed, or the run timed out
#   2  NOT RUN LOCALLY: Docker, podman or an image is missing
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
TEST_PROJECT="src/tests/Oocx.TfPlan2Md.TUnit/"
LINT_FIXTURE="$REPO_ROOT/src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintFixture.cs"
TEST_IMAGE="tfplan2md-test:latest"

BUILD_ARGS=()
TIMEOUT=600

while [ $# -gt 0 ]; do
    case "$1" in
        --no-build)        BUILD_ARGS=(--no-build); shift ;;
        --timeout-seconds) TIMEOUT="$2"; shift 2 ;;
        -h|--help)         sed -n '2,24p' "$0"; exit 0 ;;
        *) echo "unknown argument: $1" >&2; exit 2 ;;
    esac
done

not_run() {
    echo
    echo "Docker tests: NOT RUN LOCALLY ($1)"
    echo "Record exactly that line in the work protocol. Do not count the suite total as covering them."
    exit 2
}

command -v docker > /dev/null 2>&1 || not_run "no docker command; install Docker or a podman docker shim"
docker version > /dev/null 2>&1 || not_run "'docker version' failed; is the daemon or podman machine running?"

# Read the markdownlint image from the fixture, so this script cannot drift from it.
LINT_IMAGE="$(sed -n 's/.*MarkdownLintImage = "\([^"]*\)".*/\1/p' "$LINT_FIXTURE" | head -1)"
[ -n "$LINT_IMAGE" ] || not_run "cannot read MarkdownLintImage from $LINT_FIXTURE"

if ! docker image inspect "$LINT_IMAGE" > /dev/null 2>&1; then
    echo "Pulling $LINT_IMAGE"
    docker pull "$LINT_IMAGE" > /dev/null || not_run "cannot pull $LINT_IMAGE"
fi

"$SCRIPT_DIR/prepare-test-image.sh" || not_run "scripts/prepare-test-image.sh failed"
docker image inspect "$TEST_IMAGE" > /dev/null 2>&1 || not_run "$TEST_IMAGE is missing after prepare-test-image.sh"

LOG="$(mktemp)"
trap 'rm -f "$LOG"' EXIT

set +e
"$SCRIPT_DIR/test-with-timeout.sh" --timeout-seconds "$TIMEOUT" -- \
    dotnet test --project "$TEST_PROJECT" --configuration Release "${BUILD_ARGS[@]}" \
    -- --treenode-filter "/**[Category=Docker]" 2>&1 | tee "$LOG"
STATUS=${PIPESTATUS[0]}
set -e

# Microsoft.Testing.Platform summary: "total: N", "failed: N", "succeeded: N", "skipped: N".
count() { grep -oiE "^[[:space:]]*$1:[[:space:]]*[0-9]+" "$LOG" | tail -1 | grep -oE '[0-9]+' || echo 0; }
TOTAL="$(count total)"
FAILED="$(count failed)"
PASSED="$(count succeeded)"

echo
if [ "$STATUS" = "124" ]; then
    echo "Docker tests: ran, TIMED OUT after ${TIMEOUT}s"
    exit 1
fi
if [ "$TOTAL" = "0" ]; then
    echo "Docker tests: ran, but 0 tests were selected (exit $STATUS). The filter or the build is wrong."
    exit 1
fi
if [ "$STATUS" != "0" ] || [ "$FAILED" != "0" ]; then
    echo "Docker tests: ran, $PASSED passed, $FAILED failed (exit $STATUS)"
    exit 1
fi
echo "Docker tests: ran, $PASSED passed"
