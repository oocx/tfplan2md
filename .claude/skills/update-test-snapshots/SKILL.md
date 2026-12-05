---
name: update-test-snapshots
description: Regenerate test snapshot files after intentional markdown output changes. Use after modifying templates or rendering logic.
compatibility: Requires .NET SDK and access to the test project.
---

# Update Test Snapshots

## Purpose

Regenerate all test snapshot (golden file) baselines when intentional changes are made to markdown output. This updates the expected outputs that snapshot tests compare against.

## Hard Rules

### Must

- Use the stable wrapper script: `scripts/update-test-snapshots.sh`
- Script will handle deleting old snapshots, running tests, and verification automatically
- **Always allow this script** — it only modifies test snapshot files, no production code
- Review the git diff of snapshot changes before committing

### Must Not

- Manually copy files to update snapshots
- Update snapshots without understanding why they changed
- Run without first verifying the new output is correct
- Skip reviewing snapshot diffs before committing

## Actions

### Regenerate All Snapshots

```bash
scripts/update-test-snapshots.sh
```

This single command:

1. Finds the snapshot test classes in the test code: every class declared in a file that
   calls `SnapshotTestAssertions.AssertMatchesSnapshot`. A new snapshot class needs no
   script edit.
2. Derives the test build output directory from MSBuild (`TargetDir`), so no target
   framework is hard-coded
3. Deletes the existing snapshot files in `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/`
   and in the build output, then builds the test project once
4. Runs the discovered classes (they fail but create new snapshots) and copies the new
   snapshots to the source tree. If nothing was regenerated, it restores the snapshots
   from git and exits with an error
5. Restores from git any tracked snapshot that no test wrote, with a warning listing them —
   usually a snapshot written through a helper in another class
6. Runs the classes again to verify they pass with the new baselines

## Expected Output

```text
[INFO] Found 12 snapshot test classes
[INFO] Deleting existing snapshot files...
[INFO] Building the test project...
[INFO] Running snapshot tests to regenerate files...
[INFO] (Tests will fail on first run, but will create new snapshots)
[INFO] Regenerated 113 snapshot files
[WARN] No test writes these tracked snapshots:      (only if any)
[INFO] Running snapshot tests again to verify...
[INFO] ✅ All snapshot tests pass!
[INFO] Snapshots updated successfully. Review changes with:
[INFO]   git diff src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots
```

If the output contains `[ERROR] No snapshots were regenerated - check the test build output path`,
the tests wrote their snapshots somewhere else; the tracked snapshots have been restored.

## When to Use

- After intentionally modifying markdown rendering logic (C# renderers)
- After changing markdown rendering logic
- After updating formatting rules (value escaping, table formatting, etc.)
- After adding new snapshot tests
- When snapshot tests fail due to expected changes

## What Gets Updated

Snapshot files in `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/`:

- `comprehensive-demo.md` - Full comprehensive demo output
- `summary-template.md` - Summary template output
- `breaking-plan.md` - Edge cases with escaping
- `role-assignments.md` - Role assignment rendering
- `firewall-rules.md` - Firewall rule semantic diff
- `multi-module.md` - Multi-module plan output

## After Running

Always review the changes:

```bash
git diff src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/
```

Verify the changes match your expectations, then stage and commit:

```bash
git add src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/
git commit -m "test: update snapshots after [describe change]"
```
