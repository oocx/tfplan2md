#!/usr/bin/env bash
set -euo pipefail

# Checks that a release binary converts the demo plan into the committed report.
# All platforms are compared with the same file, so their reports also equal each other.
# PR Validation keeps the file current: CliComprehensiveDemoSnapshotTests writes it with the same options.
#
# Usage: scripts/verify-release-binary.sh <command...>
#   scripts/verify-release-binary.sh artifacts/linux-x64/tfplan2md
#   scripts/verify-release-binary.sh docker run --rm -v "$PWD:/work" -w /work <image> artifacts/linux-musl-x64/tfplan2md

if [[ $# -lt 1 ]]; then
  echo "Usage: $0 <command...>" >&2
  exit 2
fi

# The command may contain paths relative to the caller's folder, so it has to be the repository root.
if [[ ! -f examples/comprehensive-demo/plan.json ]]; then
  echo "Run $0 from the repository root." >&2
  exit 2
fi

expected="src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/cli-comprehensive-demo.md"

# A relative folder inside the repository works for every command: Windows binaries do not know
# Git Bash paths such as /tmp, and a container sees only the mounted repository.
mkdir -p .tmp
work_dir="$(mktemp -d .tmp/release-check.XXXXXX)"
trap 'rm -rf "$work_dir"' EXIT

# The images run as another user than the host, so the folder has to be writable for everyone.
chmod 0777 "$work_dir"

# Write to a file, because Windows consoles re-encode standard output.
"$@" --hide-metadata \
  --principal-mapping examples/comprehensive-demo/demo-principals.json \
  --output "$work_dir/report.md" \
  examples/comprehensive-demo/plan.json

# Line endings depend on the platform and on git's settings; nothing else may differ.
tr -d '\r' < "$work_dir/report.md" > "$work_dir/actual.md"
tr -d '\r' < "$expected" > "$work_dir/expected.md"

if [[ ! -s "$work_dir/expected.md" ]] || ! diff --unified "$work_dir/expected.md" "$work_dir/actual.md"; then
  echo "The report of '$*' differs from $expected" >&2
  exit 1
fi

echo "Release binary check passed: $*"
