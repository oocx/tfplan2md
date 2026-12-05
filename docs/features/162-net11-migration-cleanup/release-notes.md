# Release Notes: .NET 11 Migration Cleanup

No change to tfplan2md output or behavior. This cleanup finishes the move to the .NET 11 SDK and C# 15 in tooling, tests and docs.

## 🛠️ Maintenance

- Updated `Microsoft.CodeAnalysis.NetAnalyzers` to 11.0.100.
- Updated `dotnet-reportgenerator-globaltool` to 5.6.2 (ships `net11.0`) and removed the unused `dotnet-coverage` tool. Husky stays on roll-forward and is documented as an exception.
- Deleted the stale `src/build-meziantou-baseline.txt` build log.
- The Docker markdownlint tests now lint real input (the `--stdin` argument was previously ignored, so 0 files were linted) and check all test plans in one container.
- `scripts/update-test-snapshots.sh` discovers snapshot test classes itself and fails when no snapshot is regenerated.

## 📚 Docs

- README, architecture and development docs now describe .NET 11 and C# 15.
- Updated `docs/testing-strategy.md` for the batched markdownlint tests.
