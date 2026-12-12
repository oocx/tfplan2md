using System.IO;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CodeAnalysis;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CodeAnalysis;

/// <summary>
/// Tests for loading SARIF inputs into aggregated models.
/// Related feature: docs/features/056-static-analysis-integration/test-plan.md.
/// </summary>
public class CodeAnalysisLoaderTests
{
    /// <summary>
    /// Verifies empty pattern lists produce empty models.
    /// </summary>
    [Test]
    public void Load_NoPatterns_ReturnsEmptyModel()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());

        var result = loader.Load([]);

        result.Model.Tools.Should().BeEmpty();
        result.Model.Findings.Should().BeEmpty();
        result.Warnings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies invalid SARIF files surface warnings instead of throwing.
    /// </summary>
    [Test]
    public void Load_InvalidSarif_AddsWarning()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var tempFile = GetTempPath("invalid-sarif.json");
        File.WriteAllText(tempFile, "not-json");

        try
        {
            var result = loader.Load([tempFile]);

            result.Warnings.Should().ContainSingle();
            result.Warnings[0].FilePath.Should().Be(tempFile);
            result.Model.Findings.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies missing explicit file paths record a warning instead of silently succeeding.
    /// </summary>
    [Test]
    public void Load_MissingExplicitFile_AddsWarning()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var missingPath = GetTempPath("does-not-exist-169.sarif");
        if (File.Exists(missingPath))
        {
            File.Delete(missingPath);
        }

        var result = loader.Load([missingPath]);

        result.Warnings.Should().ContainSingle();
        result.Warnings[0].FilePath.Should().Be(missingPath);
        result.Model.Findings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies an empty JSON object is treated as structurally invalid SARIF and records a warning.
    /// </summary>
    [Test]
    public void Load_EmptyJsonObject_AddsWarning()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var tempFile = GetTempPath("empty-object-169.sarif");
        File.WriteAllText(tempFile, "{}");

        try
        {
            var result = loader.Load([tempFile]);

            result.Warnings.Should().ContainSingle();
            result.Warnings[0].FilePath.Should().Be(tempFile);
            result.Model.Findings.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies wildcard patterns targeting nonexistent directories record a warning instead of throwing.
    /// </summary>
    [Test]
    public void Load_NonexistentGlobDirectory_AddsWarning()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var missingGlob = Path.Combine(GetRepoRoot(), ".tmp", "nonexistent-dir-169", "*.sarif");

        var result = loader.Load([missingGlob]);

        result.Warnings.Should().ContainSingle();
        result.Warnings[0].FilePath.Should().Be(missingGlob);
        result.Model.Findings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies zero-match wildcard globs in existing directories succeed with no warnings.
    /// </summary>
    [Test]
    public void Load_ExistingDirectoryZeroMatchGlob_ReturnsEmptyWithoutWarnings()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var emptyDir = Path.Combine(GetRepoRoot(), ".tmp", "empty-sarif-dir-169");
        Directory.CreateDirectory(emptyDir);

        try
        {
            var result = loader.Load([Path.Combine(emptyDir, "*.sarif")]);

            result.Warnings.Should().BeEmpty();
            result.Model.Findings.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(emptyDir);
        }
    }

    /// <summary>
    /// Verifies valid SARIF files with empty runs succeed without warnings.
    /// </summary>
    [Test]
    public void Load_ValidEmptyRunsSarif_ReturnsEmptyWithoutWarnings()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var tempFile = GetTempPath("valid-empty-runs-169.sarif");
        File.WriteAllText(tempFile, "{\"version\":\"2.1.0\",\"runs\":[]}");

        try
        {
            var result = loader.Load([tempFile]);

            result.Warnings.Should().BeEmpty();
            result.Model.Tools.Should().BeEmpty();
            result.Model.Findings.Should().BeEmpty();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies mixed valid and missing files preserve valid findings while still recording warnings.
    /// </summary>
    [Test]
    public void Load_MixedValidAndMissingFiles_PreservesFindingsAndRecordsWarning()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var validFile = Path.Combine(GetRepoRoot(), "src", "tests", "Oocx.TfPlan2Md.TUnit", "TestData", "valid-sarif.sarif");
        var missingFile = GetTempPath("mixed-missing-169.sarif");
        if (File.Exists(missingFile))
        {
            File.Delete(missingFile);
        }

        var result = loader.Load([validFile, missingFile]);

        result.Model.Findings.Should().ContainSingle();
        result.Warnings.Should().ContainSingle();
        result.Warnings[0].FilePath.Should().Be(missingFile);
    }

    /// <summary>
    /// Verifies explicit SARIF files differing only by case are both loaded on case-sensitive filesystems.
    /// </summary>
    [Test]
    public void Load_CaseDistinctFilesOnCaseSensitiveFilesystem_LoadsAllFiles()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var testDir = Path.Combine(GetRepoRoot(), ".tmp", "code-analysis-loader-tests", Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var lowerFile = Path.Combine(testDir, "scan.sarif");
        var upperFile = Path.Combine(testDir, "Scan.sarif");

        try
        {
            File.WriteAllText(lowerFile, CreateSingleFindingSarif("CKV_LOWER"));
            if (File.Exists(upperFile))
            {
                var singleResult = loader.Load([lowerFile, upperFile]);
                singleResult.Warnings.Should().BeEmpty();
                singleResult.Model.Findings.Should().ContainSingle();
                return;
            }

            File.WriteAllText(upperFile, CreateSingleFindingSarif("CKV_UPPER"));

            var result = loader.Load([lowerFile, upperFile]);

            result.Warnings.Should().BeEmpty();
            result.Model.Findings.Select(f => f.RuleId).Should().BeEquivalentTo(["CKV_LOWER", "CKV_UPPER"]);
        }
        finally
        {
            if (File.Exists(lowerFile))
            {
                File.Delete(lowerFile);
            }

            if (File.Exists(upperFile))
            {
                File.Delete(upperFile);
            }

            if (Directory.Exists(testDir))
            {
                Directory.Delete(testDir);
            }
        }
    }

    /// <summary>
    /// Verifies equivalent paths referencing the exact same file are still deduplicated.
    /// </summary>
    [Test]
    public void Load_EquivalentPathsToSameFile_DeduplicatesFindings()
    {
        var loader = new CodeAnalysisLoader(new SarifParser());
        var testDir = Path.Combine(GetRepoRoot(), ".tmp", "code-analysis-loader-tests", Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var file = Path.Combine(testDir, "scan.sarif");
        var relativeSameFile = Path.Combine(testDir, ".", "scan.sarif");

        try
        {
            File.WriteAllText(file, CreateSingleFindingSarif("CKV_DUP"));

            var result = loader.Load([file, relativeSameFile]);

            result.Warnings.Should().BeEmpty();
            result.Model.Findings.Should().ContainSingle();
            result.Model.Findings[0].RuleId.Should().Be("CKV_DUP");
        }
        finally
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }

            if (Directory.Exists(testDir))
            {
                Directory.Delete(testDir);
            }
        }
    }

    /// <summary>
    /// Creates a minimal valid SARIF payload containing one finding for the specified rule ID.
    /// </summary>
    /// <param name="ruleId">The rule identifier for the finding.</param>
    /// <returns>The serialized SARIF JSON string.</returns>
    private static string CreateSingleFindingSarif(string ruleId)
        => $$"""
        {
          "version": "2.1.0",
          "runs": [
            {
              "tool": { "driver": { "name": "Checkov" } },
              "results": [
                {
                  "ruleId": "{{ruleId}}",
                  "level": "warning",
                  "message": { "text": "Finding {{ruleId}}" }
                }
              ]
            }
          ]
        }
        """;

    /// <summary>
    /// Gets a temporary file path under the repository .tmp directory.
    /// </summary>
    /// <param name="fileName">The file name to create.</param>
    /// <returns>The absolute file path.</returns>
    private static string GetTempPath(string fileName)
    {
        var tempRoot = Path.Combine(GetRepoRoot(), ".tmp", "code-analysis-loader-tests");
        Directory.CreateDirectory(tempRoot);
        return Path.Combine(tempRoot, fileName);
    }

    /// <summary>
    /// Resolves the repository root to keep file IO inside the workspace.
    /// </summary>
    /// <returns>Absolute path to the repo root.</returns>
    private static string GetRepoRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, ".git")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
