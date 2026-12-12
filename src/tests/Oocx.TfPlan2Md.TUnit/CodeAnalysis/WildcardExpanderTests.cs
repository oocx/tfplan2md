
using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CodeAnalysis;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CodeAnalysis;

[NotInParallel]
public class WildcardExpanderTests
{
    [Test]
    public void Expand_SinglePattern_ReturnsMatchingFiles()
    {
        // Arrange
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var file1 = Path.Combine(testDir, "a.sarif");
        var file2 = Path.Combine(testDir, "b.sarif");
        File.WriteAllText(file1, "{}");
        File.WriteAllText(file2, "{}");

        try
        {
            // Act
            var files = WildcardExpander.Expand(new[] { Path.Combine(testDir, "*.sarif") });

            // Assert
            files.Should().Contain(file1);
            files.Should().Contain(file2);
        }
        finally
        {
            File.Delete(file1);
            File.Delete(file2);
            Directory.Delete(testDir);
        }
    }

    [Test]
    public void Expand_MultiplePatterns_ReturnsAllMatches()
    {
        // Arrange
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var file1 = Path.Combine(testDir, "a.sarif");
        var file2 = Path.Combine(testDir, "b.sarif");
        var file3 = Path.Combine(testDir, "c.txt");
        File.WriteAllText(file1, "{}");
        File.WriteAllText(file2, "{}");
        File.WriteAllText(file3, "test");

        try
        {
            // Act
            var files = WildcardExpander.Expand(new[] { Path.Combine(testDir, "*.sarif"), Path.Combine(testDir, "*.txt") });

            // Assert
            files.Should().Contain(file1);
            files.Should().Contain(file2);
            files.Should().Contain(file3);
        }
        finally
        {
            File.Delete(file1);
            File.Delete(file2);
            File.Delete(file3);
            Directory.Delete(testDir);
        }
    }

    /// <summary>
    /// Verifies recursive glob patterns search nested directories.
    /// </summary>
    [Test]
    public void Expand_RecursivePattern_ReturnsNestedFiles()
    {
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        var nestedDir = Path.Combine(testDir, "nested");
        Directory.CreateDirectory(nestedDir);
        var file1 = Path.Combine(testDir, "root.sarif");
        var file2 = Path.Combine(nestedDir, "nested.sarif");
        File.WriteAllText(file1, "{}");
        File.WriteAllText(file2, "{}");

        try
        {
            var files = WildcardExpander.Expand(new[] { Path.Combine(testDir, "**", "*.sarif") });

            files.Should().Contain(file1);
            files.Should().Contain(file2);
        }
        finally
        {
            File.Delete(file1);
            File.Delete(file2);
            Directory.Delete(nestedDir);
            Directory.Delete(testDir);
        }
    }

    /// <summary>
    /// Verifies bare filenames resolve against the current working directory.
    /// </summary>
    [Test]
    public void Expand_BareFileName_ResolvesAgainstCurrentDirectory()
    {
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var scanFile = Path.Combine(testDir, "scan.sarif");
        File.WriteAllText(scanFile, "{}");
        var originalDirectory = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(testDir);

            var files = WildcardExpander.Expand(["scan.sarif"]);

            files.Should().ContainSingle().Which.Should().Be(Path.GetFullPath(scanFile));
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            File.Delete(scanFile);
            Directory.Delete(testDir);
        }
    }

    /// <summary>
    /// Verifies bare wildcard globs resolve against the current working directory.
    /// </summary>
    [Test]
    public void Expand_BareGlob_ResolvesAgainstCurrentDirectory()
    {
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var file1 = Path.Combine(testDir, "a.sarif");
        var file2 = Path.Combine(testDir, "b.sarif");
        var other = Path.Combine(testDir, "c.txt");
        File.WriteAllText(file1, "{}");
        File.WriteAllText(file2, "{}");
        File.WriteAllText(other, "text");
        var originalDirectory = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(testDir);

            var files = WildcardExpander.Expand(["*.sarif"]);

            files.Should().BeEquivalentTo([Path.GetFullPath(file1), Path.GetFullPath(file2)]);
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            File.Delete(file1);
            File.Delete(file2);
            File.Delete(other);
            Directory.Delete(testDir);
        }
    }

    /// <summary>
    /// Verifies dot-relative filenames resolve against the current working directory.
    /// </summary>
    [Test]
    public void Expand_DotRelativeFileName_ResolvesAgainstCurrentDirectory()
    {
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var scanFile = Path.Combine(testDir, "scan.sarif");
        File.WriteAllText(scanFile, "{}");
        var originalDirectory = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(testDir);

            var files = WildcardExpander.Expand(["./scan.sarif"]);

            files.Should().ContainSingle().Which.Should().Be(Path.GetFullPath(scanFile));
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            File.Delete(scanFile);
            Directory.Delete(testDir);
        }
    }

    /// <summary>
    /// Verifies wildcard expansion preserves files whose names differ only by case on case-sensitive filesystems.
    /// </summary>
    [Test]
    public void Expand_CaseDistinctFilesOnCaseSensitiveFilesystem_ReturnsBothPaths()
    {
        var testDir = Path.Combine(GetTempRoot(), Path.GetRandomFileName());
        Directory.CreateDirectory(testDir);
        var lowerFile = Path.Combine(testDir, "scan.sarif");
        var upperFile = Path.Combine(testDir, "Scan.sarif");

        try
        {
            File.WriteAllText(lowerFile, "{}");
            if (File.Exists(upperFile))
            {
                var single = WildcardExpander.Expand([Path.Combine(testDir, "*.sarif")]);
                single.Should().ContainSingle();
                return;
            }

            File.WriteAllText(upperFile, "{}");

            var files = WildcardExpander.Expand([Path.Combine(testDir, "*.sarif")]);

            files.Should().BeEquivalentTo([Path.GetFullPath(lowerFile), Path.GetFullPath(upperFile)]);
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
    /// Gets a unique temporary directory under the repository .tmp directory.
    /// </summary>
    /// <returns>The absolute directory path.</returns>
    private static string GetTempRoot()
    {
        var tempRoot = Path.Combine(GetRepoRoot(), ".tmp", "wildcard-expander-tests");
        Directory.CreateDirectory(tempRoot);
        return tempRoot;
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
