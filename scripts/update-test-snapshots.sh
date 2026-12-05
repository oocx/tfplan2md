#!/usr/bin/env bash
# Update Test Snapshots Script
#
# Purpose: Regenerate all test snapshot files when intentional markdown changes are made.
# The script finds the snapshot test classes in the test code (every class declared in a
# file that calls SnapshotTestAssertions.AssertMatchesSnapshot), deletes the existing
# snapshots, runs those classes to write new ones, and copies them back to the source
# tree. Snapshots that no test writes are restored from git, so the script never deletes
# a snapshot it does not rewrite. Nothing here names a test class or a target framework,
# so adding a snapshot class or upgrading .NET needs no edit.
#
# Usage: scripts/update-test-snapshots.sh

set -euo pipefail

GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m'

log_info() { echo -e "${GREEN}[INFO]${NC} $*"; }
log_warn() { echo -e "${YELLOW}[WARN]${NC} $*"; }
log_error() { echo -e "${RED}[ERROR]${NC} $*" >&2; }

REPO_ROOT="$(git rev-parse --show-toplevel)"
TEST_PROJECT_DIR="$REPO_ROOT/src/tests/Oocx.TfPlan2Md.TUnit"
TEST_PROJECT="$TEST_PROJECT_DIR/Oocx.TfPlan2Md.TUnit.csproj"
SNAPSHOTS_DIR="$TEST_PROJECT_DIR/TestData/Snapshots"
DISCOVERY_PATTERN='SnapshotTestAssertions.AssertMatchesSnapshot('

if [[ ! -d "$SNAPSHOTS_DIR" ]]; then
  log_error "Snapshots directory not found: $SNAPSHOTS_DIR"
  exit 1
fi

# Run dotnet from src/ so src/global.json selects the Microsoft.Testing.Platform runner.
cd "$REPO_ROOT/src"

# restore_tracked_snapshots: put back every tracked snapshot the run deleted.
restore_tracked_snapshots() {
  local deleted
  mapfile -t deleted < <(git -C "$REPO_ROOT" ls-files --deleted -- "$SNAPSHOTS_DIR")
  if [[ ${#deleted[@]} -gt 0 ]]; then
    git -C "$REPO_ROOT" checkout -- "${deleted[@]}"
  fi
}

# run_snapshot_tests <class>: run one test class without building; returns the test exit code.
run_snapshot_tests() {
  dotnet test --project "$TEST_PROJECT" --no-build \
    --treenode-filter "/*/*/$1/*" \
    --output Normal
}

# 1. Discover the snapshot test classes from the test code (class declarations only, not
#    the word "class" in comments). SA1649 is suppressed in the test project, so class
#    names come from the file contents, not the file names.
mapfile -t SNAPSHOT_CLASSES < <(
  grep -rlF --include='*.cs' --exclude-dir=bin --exclude-dir=obj "$DISCOVERY_PATTERN" "$TEST_PROJECT_DIR" \
    | xargs -r grep -ohE '^[[:space:]]*((public|internal|private|protected|sealed|static|partial|abstract|file)[[:space:]]+)*class [A-Za-z_][A-Za-z0-9_]*' \
    | sed -E 's/.*class //' \
    | sort -u
)

if [[ ${#SNAPSHOT_CLASSES[@]} -eq 0 ]]; then
  log_error "No snapshot test classes found (no test file calls $DISCOVERY_PATTERN...)"
  exit 1
fi
log_info "Found ${#SNAPSHOT_CLASSES[@]} snapshot test classes"

# 2. Derive the build output directory from MSBuild instead of hard-coding the framework.
TARGET_DIR="$(dotnet msbuild "$TEST_PROJECT" -getProperty:TargetDir | tr -d '\r')"
if [[ -z "$TARGET_DIR" ]]; then
  log_error "Could not determine the test build output directory (TargetDir)"
  exit 1
fi
BIN_SNAPSHOTS="${TARGET_DIR%/}/TestData/Snapshots"

# 3. Delete the snapshots in the source tree and in the build output, so no stale copy survives.
log_info "Deleting existing snapshot files..."
rm -f "$SNAPSHOTS_DIR"/*.md
if [[ -d "$BIN_SNAPSHOTS" ]]; then
  rm -f "$BIN_SNAPSHOTS"/*.md
fi

# 4. Build once. A build failure stops the script with its own error.
log_info "Building the test project..."
build_status=0
dotnet build "$TEST_PROJECT" || build_status=$?
if [[ $build_status -ne 0 ]]; then
  log_error "Test project build failed (exit code $build_status); restoring snapshots from git"
  restore_tracked_snapshots
  exit "$build_status"
fi

# 5. Run each class. Tests fail on this run because their snapshots are missing; they write new ones.
log_info "Running snapshot tests to regenerate files..."
log_info "(Tests will fail on first run, but will create new snapshots)"
for test_class in "${SNAPSHOT_CLASSES[@]}"; do
  run_snapshot_tests "$test_class" || true
done

# 6. Copy the regenerated snapshots to the source tree.
regenerated=0
if [[ -d "$BIN_SNAPSHOTS" ]]; then
  regenerated=$(find "$BIN_SNAPSHOTS" -maxdepth 1 -type f -name '*.md' | wc -l)
fi
if [[ $regenerated -eq 0 ]]; then
  log_error "No snapshots were regenerated - check the test build output path ($BIN_SNAPSHOTS)"
  restore_tracked_snapshots
  exit 1
fi
cp -f "$BIN_SNAPSHOTS"/*.md "$SNAPSHOTS_DIR/"
log_info "Regenerated $regenerated snapshot files"

# 7. Restore tracked snapshots that no test wrote (feature 159 lost the relevant-attrs-*.md
#    snapshots this way and they had to be restored by hand).
mapfile -t not_regenerated < <(git -C "$REPO_ROOT" ls-files --deleted -- "$SNAPSHOTS_DIR")
if [[ ${#not_regenerated[@]} -gt 0 ]]; then
  log_warn "No test writes these tracked snapshots:"
  printf '         %s\n' "${not_regenerated[@]}"
  restore_tracked_snapshots
fi

# 8. Verify. Exit code 8 means the filter matched no test (a non-test class declared in a
#    discovered file); that is a warning. Any other failure stops the script.
log_info "Running snapshot tests again to verify..."
for test_class in "${SNAPSHOT_CLASSES[@]}"; do
  status=0
  run_snapshot_tests "$test_class" || status=$?
  if [[ $status -eq 8 ]]; then
    log_warn "$test_class ran no tests (not a test class)"
  elif [[ $status -ne 0 ]]; then
    log_error "Snapshot tests still failing after regeneration ($test_class)."
    log_error "This may indicate a non-deterministic issue in the code."
    exit 1
  fi
done

log_info "✅ All snapshot tests pass!"
log_info ""
log_info "Snapshots updated successfully. Review changes with:"
log_info "  git diff $SNAPSHOTS_DIR"
