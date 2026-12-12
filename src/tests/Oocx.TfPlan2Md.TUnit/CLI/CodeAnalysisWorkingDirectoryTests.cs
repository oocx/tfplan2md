using System.IO;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// End-to-end CLI tests that depend on the current working directory for bare SARIF inputs.
/// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 9).
/// </summary>
[NotInParallel]
public class CodeAnalysisWorkingDirectoryTests
{
    /// <summary>
    /// Verifies a bare SARIF filename without directory prefix resolves against the working directory.
    /// </summary>
    [Test]
    public async Task Main_WithBareSarifFilenameAndFailOn_ReturnsExitCode10()
    {
        var inputPath = ProgramMainTests.GetTestDataPath("minimal-plan.json");
        var validSarif = ProgramMainTests.GetTestDataPath("valid-sarif.sarif");
        var workDir = ProgramMainTests.GetTempPath(Path.Combine("cwd-bare-file-169", Path.GetRandomFileName()));
        Directory.CreateDirectory(workDir);
        var localSarif = Path.Combine(workDir, "scan.sarif");
        File.Copy(validSarif, localSarif);
        var outputPath = Path.Combine(workDir, "out.md");
        var originalDir = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(workDir);

            var result = await ProgramMainTests.RunMainAsync([
                inputPath,
                "--code-analysis-results",
                "scan.sarif",
                "--fail-on-static-code-analysis-errors",
                "high",
                "--output",
                outputPath
            ]);

            result.ExitCode.Should().Be(10);
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDir);
            File.Delete(localSarif);
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }

            Directory.Delete(workDir);
        }
    }

    /// <summary>
    /// Verifies a bare SARIF wildcard glob without directory prefix resolves against the working directory.
    /// </summary>
    [Test]
    public async Task Main_WithBareSarifGlobAndFailOn_ReturnsExitCode10()
    {
        var inputPath = ProgramMainTests.GetTestDataPath("minimal-plan.json");
        var validSarif = ProgramMainTests.GetTestDataPath("valid-sarif.sarif");
        var workDir = ProgramMainTests.GetTempPath(Path.Combine("cwd-bare-glob-169", Path.GetRandomFileName()));
        Directory.CreateDirectory(workDir);
        var localSarif = Path.Combine(workDir, "scan.sarif");
        File.Copy(validSarif, localSarif);
        var outputPath = Path.Combine(workDir, "out.md");
        var originalDir = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(workDir);

            var result = await ProgramMainTests.RunMainAsync([
                inputPath,
                "--code-analysis-results",
                "*.sarif",
                "--fail-on-static-code-analysis-errors",
                "high",
                "--output",
                outputPath
            ]);

            result.ExitCode.Should().Be(10);
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDir);
            File.Delete(localSarif);
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }

            Directory.Delete(workDir);
        }
    }
}
