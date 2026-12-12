using System;
using System.Collections.Generic;
using System.IO;

namespace Oocx.TfPlan2Md.CodeAnalysis;

/// <summary>
/// Loads and aggregates SARIF files into a unified code analysis model.
/// Related feature: docs/features/056-static-analysis-integration/specification.md.
/// </summary>
internal sealed class CodeAnalysisLoader
{
    private readonly SarifParser _parser;

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeAnalysisLoader"/> class.
    /// </summary>
    /// <param name="parser">The SARIF parser to use for file loading.</param>
    internal CodeAnalysisLoader(SarifParser parser)
    {
        _parser = parser;
    }

    /// <summary>
    /// Loads SARIF inputs from the provided file patterns.
    /// </summary>
    /// <param name="patterns">The file patterns to expand and parse.</param>
    /// <returns>The aggregated load result containing findings and warnings.</returns>
    internal CodeAnalysisLoadResult Load(IReadOnlyList<string> patterns)
    {
        if (patterns.Count == 0)
        {
            return new CodeAnalysisLoadResult
            {
                Model = new CodeAnalysisModel
                {
                    Tools = [],
                    Findings = []
                },
                Warnings = []
            };
        }

        var tools = new List<CodeAnalysisTool>();
        var findings = new List<CodeAnalysisFinding>();
        var warnings = new List<CodeAnalysisWarning>();
        var files = ResolveInputFiles(patterns, warnings);

        foreach (var file in files)
        {
            try
            {
                var model = _parser.ParseFile(file);
                tools.AddRange(model.Tools);
                findings.AddRange(model.Findings);
            }
            catch (Exception ex)
            {
                warnings.Add(new CodeAnalysisWarning
                {
                    FilePath = file,
                    Message = ex.Message
                });
            }
        }

        return new CodeAnalysisLoadResult
        {
            Model = new CodeAnalysisModel
            {
                Tools = tools,
                Findings = findings
            },
            Warnings = warnings
        };
    }

    /// <summary>
    /// Resolves explicit paths and wildcard patterns into a deduplicated, sorted file list while recording
    /// warnings for missing explicit files and invalid wildcard directories.
    /// </summary>
    /// <param name="patterns">Input file paths and wildcard patterns.</param>
    /// <param name="warnings">Destination list for resolution warnings.</param>
    /// <returns>Sorted list of existing files to parse.</returns>
    private static List<string> ResolveInputFiles(IReadOnlyList<string> patterns, List<CodeAnalysisWarning> warnings)
    {
        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pattern in patterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                warnings.Add(new CodeAnalysisWarning
                {
                    FilePath = pattern,
                    Message = "Static code analysis input path cannot be empty."
                });
                continue;
            }

            if (ContainsWildcard(pattern))
            {
                TryAddWildcardFiles(pattern, seenFiles, warnings);
            }
            else
            {
                TryAddExplicitFile(pattern, seenFiles, warnings);
            }
        }

        var sortedFiles = new List<string>(seenFiles);
        sortedFiles.Sort(StringComparer.OrdinalIgnoreCase);
        return sortedFiles;
    }

    /// <summary>
    /// Validates and records a non-wildcard SARIF file path.
    /// </summary>
    /// <param name="path">Explicit file path supplied by the caller.</param>
    /// <param name="seenFiles">Deduplicated set of resolved file paths.</param>
    /// <param name="warnings">Destination list for missing or invalid file warnings.</param>
    private static void TryAddExplicitFile(string path, HashSet<string> seenFiles, List<CodeAnalysisWarning> warnings)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                warnings.Add(new CodeAnalysisWarning
                {
                    FilePath = path,
                    Message = $"Static code analysis results file not found: {path}"
                });
                return;
            }

            seenFiles.Add(fullPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or UnauthorizedAccessException or IOException)
        {
            warnings.Add(new CodeAnalysisWarning
            {
                FilePath = path,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Expands a wildcard pattern and records warnings if its target directory is missing or inaccessible.
    /// Zero matches in an existing directory remain non-fatal.
    /// </summary>
    /// <param name="pattern">Wildcard file pattern.</param>
    /// <param name="seenFiles">Deduplicated set of resolved file paths.</param>
    /// <param name="warnings">Destination list for expansion warnings.</param>
    private static void TryAddWildcardFiles(string pattern, HashSet<string> seenFiles, List<CodeAnalysisWarning> warnings)
    {
        try
        {
            foreach (var file in WildcardExpander.Expand([pattern]))
            {
                seenFiles.Add(file);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException or IOException or NotSupportedException)
        {
            warnings.Add(new CodeAnalysisWarning
            {
                FilePath = pattern,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Determines whether a pattern contains wildcard glob characters.
    /// </summary>
    /// <param name="pattern">Input pattern string.</param>
    /// <returns><c>true</c> if the pattern contains <c>*</c> or <c>?</c>; otherwise <c>false</c>.</returns>
    private static bool ContainsWildcard(string pattern)
        => pattern.Contains('*', StringComparison.Ordinal) || pattern.Contains('?', StringComparison.Ordinal);
}
