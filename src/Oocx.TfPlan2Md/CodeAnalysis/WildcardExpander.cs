using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Oocx.TfPlan2Md.CodeAnalysis;

/// <summary>
/// Expands file patterns (wildcards) to matching file paths.
/// Related feature: docs/features/056-static-analysis-integration/specification.md.
/// </summary>
internal static class WildcardExpander
{
    /// <summary>
    /// Gets the filesystem path comparer for deduplicating and sorting SARIF file paths
    /// without collapsing distinct case-different filenames on case-sensitive filesystems.
    /// </summary>
    internal static StringComparer PathComparer
        => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    /// Expands a set of file patterns (e.g., *.sarif, path/**/*.sarif) to matching files.
    /// </summary>
    /// <param name="patterns">The file patterns to expand.</param>
    /// <returns>Sorted list of matching file paths.</returns>
    public static IReadOnlyList<string> Expand(IEnumerable<string> patterns)
    {
        var files = new HashSet<string>(PathComparer);
        foreach (var pattern in patterns)
        {
            foreach (var file in ExpandPattern(pattern))
            {
                files.Add(Path.GetFullPath(file));
            }
        }
        return files.OrderBy(f => f, PathComparer).ToList();
    }

    /// <summary>
    /// Expands a single file pattern to matching files.
    /// </summary>
    /// <param name="pattern">The file pattern (supports *, **, ? wildcards).</param>
    /// <returns>Matching file paths.</returns>
    private static IEnumerable<string> ExpandPattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            yield break;
        }

        if (pattern.Contains("**"))
        {
            var root = ResolveRecursiveRoot(pattern);
            var filePattern = Path.GetFileName(pattern);
            foreach (var file in Directory.EnumerateFiles(root, filePattern, SearchOption.AllDirectories))
            {
                yield return file;
            }
        }
        else
        {
            var directory = Path.GetDirectoryName(pattern);
            var filePattern = Path.GetFileName(pattern);
            // Path.GetDirectoryName returns "" (not null) for bare filenames/globs like "scan.sarif" or "*.sarif".
            var root = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : directory;
            foreach (var file in Directory.EnumerateFiles(root, filePattern, SearchOption.TopDirectoryOnly))
            {
                yield return file;
            }
        }
    }

    /// <summary>
    /// Resolves the root directory for recursive patterns containing **.
    /// </summary>
    /// <param name="pattern">The pattern containing a recursive segment.</param>
    /// <returns>The resolved root directory.</returns>
    private static string ResolveRecursiveRoot(string pattern)
    {
        var recursiveIndex = pattern.IndexOf("**", StringComparison.Ordinal);
        if (recursiveIndex <= 0)
        {
            return Directory.GetCurrentDirectory();
        }

        var rootCandidate = pattern[..recursiveIndex].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.IsNullOrWhiteSpace(rootCandidate)
            ? Directory.GetCurrentDirectory()
            : rootCandidate;
    }
}
