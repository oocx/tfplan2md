using System.Collections.Immutable;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting.Drift;

namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Parses command-line arguments into CliOptions.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads every option into its own type; marginally over the threshold with the HTML view switches (docs/features/171-html-output/).")]
internal static class CliParser
{
    /// <summary>
    /// Parses the command-line arguments into a CliOptions object.
    /// </summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>A CliOptions object representing the parsed arguments.</returns>
    /// <exception cref="CliParseException">Thrown when argument parsing fails.</exception>
    public static CliOptions Parse(string[] args)
    {
        string? inputFile = null;
        string? outputFile = null;
        string? htmlOutputFile = null;
        string? outputFormat = null;
        var htmlViews = new HtmlViewSwitches();
        var renderTargetGiven = false;
        string? templatePath = null;
        string? principalMappingFile = null;
        string? networkMappingFile = null;
        var noNetworkNames = false;
        string? reportTitle = null;
        var showSensitive = false;
        var showHelp = false;
        var showVersion = false;
        var showUnchangedValues = false;
        var hideUnchangedOutputs = false;
        var noResolveGuids = false;
        string? unresolvedGuidsFile = null;
        var hideMetadata = false;
        var ignoreAzureIdCaseChanges = true;
        var renderTarget = RenderTarget.AzureDevOps; // Default to Azure DevOps (inline-diff)
        var debug = false;
        var detailsDisplayMode = DetailsDisplayMode.Auto; // Default to Auto (current behavior)
        var driftDisplayMode = DriftDisplayMode.All;

        var codeAnalysisResultsPatterns = new List<string>();
        var driftIgnoreRules = new List<string>();
        var driftIgnoreFiles = new List<string>();
        var summaryNameAttributes = ImmutableArray<string>.Empty;
        string? codeAnalysisMinimumLevel = null;
        string? failOnStaticCodeAnalysisErrorsLevel = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--code-analysis-results":
                    if (i + 1 < args.Length)
                    {
                        codeAnalysisResultsPatterns.Add(args[++i]);
                    }
                    else
                    {
                        throw new CliParseException("--code-analysis-results requires a file pattern argument.");
                    }
                    break;
                case "--code-analysis-minimum-level":
                    if (i + 1 < args.Length)
                    {
                        codeAnalysisMinimumLevel = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--code-analysis-minimum-level requires a severity level argument.");
                    }
                    break;
                case "--fail-on-static-code-analysis-errors":
                    if (i + 1 < args.Length)
                    {
                        failOnStaticCodeAnalysisErrorsLevel = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--fail-on-static-code-analysis-errors requires a severity level argument.");
                    }
                    break;
                case "--help" or "-h":
                    showHelp = true;
                    break;
                case "--version" or "-v":
                    showVersion = true;
                    break;
                case "--show-sensitive":
                    showSensitive = true;
                    break;
                case "--output" or "-o":
                    if (i + 1 < args.Length && args[i + 1].Length > 0)
                    {
                        outputFile = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--output requires a file path argument.");
                    }
                    break;
                case "--format":
                    if (i + 1 < args.Length)
                    {
                        outputFormat = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--format requires a value (markdown or html).");
                    }
                    break;
                case "--html-output":
                    if (htmlOutputFile is not null)
                    {
                        throw new CliParseException("--html-output can be given only once: a run writes one HTML report.");
                    }

                    htmlOutputFile = i + 1 < args.Length && args[i + 1].Length > 0
                        ? args[++i]
                        : throw new CliParseException("--html-output requires a file path argument.");
                    break;
                case "--template" or "-t":
                    if (i + 1 < args.Length)
                    {
                        templatePath = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--template requires a template name argument.");
                    }
                    break;
                case "--report-title":
                    if (i + 1 < args.Length)
                    {
                        var titleCandidate = args[++i];
                        if (string.IsNullOrWhiteSpace(titleCandidate))
                        {
                            throw new CliParseException("--report-title cannot be empty.");
                        }

                        if (titleCandidate.Contains('\n', StringComparison.Ordinal) || titleCandidate.Contains('\r', StringComparison.Ordinal))
                        {
                            throw new CliParseException("--report-title cannot contain newlines.");
                        }

                        reportTitle = titleCandidate;
                    }
                    else
                    {
                        throw new CliParseException("--report-title requires a value.");
                    }
                    break;
                case "--principal-mapping" or "--principals" or "-p":
                    if (i + 1 < args.Length)
                    {
                        principalMappingFile = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--principal-mapping requires a file path argument.");
                    }
                    break;
                case "--network-mapping":
                    if (i + 1 < args.Length)
                    {
                        networkMappingFile = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--network-mapping requires a file path argument.");
                    }
                    break;
                case "--no-network-names":
                    noNetworkNames = true;
                    break;
                case "--show-unchanged-values":
                    showUnchangedValues = true;
                    break;
                case "--summary-name-attributes":
                    if (i + 1 >= args.Length || args[i + 1].StartsWith('-'))
                    {
                        throw new CliParseException("--summary-name-attributes requires a comma-separated list of attribute paths.");
                    }

                    summaryNameAttributes = args[++i]
                        .Split(',', StringSplitOptions.None)
                        .Select(path => path.Trim())
                        .ToImmutableArray();
                    if (summaryNameAttributes.Any(string.IsNullOrWhiteSpace))
                    {
                        throw new CliParseException("--summary-name-attributes cannot contain empty path entries.");
                    }
                    break;
                case "--hide-unchanged-outputs":
                    hideUnchangedOutputs = true;
                    break;
                case "--no-resolve-guids":
                    noResolveGuids = true;
                    break;
                case "--unresolved-guids":
                    if (i + 1 < args.Length)
                    {
                        unresolvedGuidsFile = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--unresolved-guids requires a file path argument.");
                    }
                    break;
                case "--ignore-azure-id-case-changes":
                    ignoreAzureIdCaseChanges = true;
                    break;
                case "--no-ignore-azure-id-case-changes":
                    ignoreAzureIdCaseChanges = false;
                    break;
                case "--hide-metadata":
                    hideMetadata = true;
                    break;
                case "--render-target":
                    if (i + 1 < args.Length)
                    {
                        var targetValue = args[++i];
                        renderTarget = ParseRenderTarget(targetValue);
                        renderTargetGiven = true;
                    }
                    else
                    {
                        throw new CliParseException("--render-target requires a value (github, azuredevops, or bitbucket).");
                    }
                    break;
                case "--large-value-format":
                    throw new CliParseException("--large-value-format is deprecated. Use --render-target instead (github, azuredevops, or bitbucket).");
                case "--debug":
                    debug = true;
                    break;
                case "--details":
                    if (i + 1 < args.Length)
                    {
                        detailsDisplayMode = ParseDetailsDisplayMode(args[++i]);
                    }
                    else
                    {
                        throw new CliParseException("--details requires a value (open, closed, or auto).");
                    }
                    break;
                case "--drift":
                    if (i + 1 < args.Length)
                    {
                        driftDisplayMode = ParseDriftDisplayMode(args[++i]);
                    }
                    else
                    {
                        throw new CliParseException("--drift requires a value (all, relevant, or none).");
                    }
                    break;
                case "--drift-ignore":
                    if (i + 1 < args.Length)
                    {
                        driftIgnoreRules.Add(ParseDriftIgnoreRule(args[++i]));
                    }
                    else
                    {
                        throw new CliParseException("--drift-ignore requires a rule argument.");
                    }
                    break;
                case "--drift-ignore-file":
                    if (i + 1 < args.Length)
                    {
                        driftIgnoreFiles.Add(args[++i]);
                    }
                    else
                    {
                        throw new CliParseException("--drift-ignore-file requires a file path argument.");
                    }
                    break;
                default:
                    if (htmlViews.TryApply(arg))
                    {
                        break;
                    }
                    if (arg.StartsWith('-'))
                    {
                        throw new CliParseException($"Unknown option: {arg}");
                    }
                    if (inputFile is not null)
                    {
                        throw new CliParseException($"Unexpected argument: {arg}. Only one input file can be specified.");
                    }
                    // Positional argument is the input file
                    inputFile = arg;
                    break;
            }
        }

        var outputJobs = OutputJobPlanner.Plan(
            outputFormat,
            outputFile,
            htmlOutputFile,
            inputFile,
            renderTargetGiven,
            templateGiven: templatePath is not null,
            showSensitive);
        htmlViews.RequireHtmlOutput(outputJobs);

        return new CliOptions
        {
            InputFile = inputFile,
            OutputJobs = outputJobs,
            HtmlViews = htmlViews.Views,
            TemplatePath = templatePath,
            ShowSensitive = showSensitive,
            ShowHelp = showHelp,
            ShowVersion = showVersion,
            PrincipalMappingFile = principalMappingFile,
            NetworkMappingFile = networkMappingFile,
            NoNetworkNames = noNetworkNames,
            ShowUnchangedValues = showUnchangedValues,
            SummaryNameAttributes = summaryNameAttributes,
            HideUnchangedOutputs = hideUnchangedOutputs,
            NoResolveGuids = noResolveGuids,
            UnresolvedGuidsFile = unresolvedGuidsFile,
            HideMetadata = hideMetadata,
            IgnoreAzureIdCaseChanges = ignoreAzureIdCaseChanges,
            RenderTarget = renderTarget,
            ReportTitle = reportTitle,
            Debug = debug,
            DetailsDisplayMode = detailsDisplayMode,
            DriftDisplayMode = driftDisplayMode,
            DriftIgnoreRules = driftIgnoreRules,
            DriftIgnoreFiles = driftIgnoreFiles,
            CodeAnalysisResultsPatterns = codeAnalysisResultsPatterns,
            CodeAnalysisMinimumLevel = codeAnalysisMinimumLevel,
            FailOnStaticCodeAnalysisErrorsLevel = failOnStaticCodeAnalysisErrorsLevel
        };
    }

    /// <summary>
    /// Parses the render target value from CLI input.
    /// </summary>
    /// <param name="value">The render target string (case-insensitive).</param>
    /// <returns>The parsed <see cref="RenderTarget"/> enum value.</returns>
    /// <exception cref="CliParseException">Thrown when the value is not recognized.</exception>
    private static RenderTarget ParseRenderTarget(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();

        return normalized switch
        {
            "github" => RenderTarget.GitHub,
            "azuredevops" or "azdo" => RenderTarget.AzureDevOps,
            "bitbucket" => RenderTarget.Bitbucket,
            _ => throw new CliParseException("--render-target must be 'github', 'azuredevops' (alias: azdo), or 'bitbucket'.")
        };
    }

    /// <summary>
    /// Parses the details display mode value from CLI input.
    /// </summary>
    /// <param name="value">The details display mode string (case-insensitive).</param>
    /// <returns>The parsed <see cref="DetailsDisplayMode"/> enum value.</returns>
    /// <exception cref="CliParseException">Thrown when the value is not recognized.</exception>
    private static DetailsDisplayMode ParseDetailsDisplayMode(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();

        return normalized switch
        {
            "open" => DetailsDisplayMode.Open,
            "closed" => DetailsDisplayMode.Closed,
            "auto" => DetailsDisplayMode.Auto,
            _ => throw new CliParseException("--details must be 'open', 'closed', or 'auto'.")
        };
    }

    /// <summary>
    /// Parses the drift display mode value from CLI input.
    /// </summary>
    /// <param name="value">The drift display mode string (case-insensitive).</param>
    /// <returns>The parsed <see cref="DriftDisplayMode"/> value.</returns>
    /// <exception cref="CliParseException">Thrown when the value is not recognized.</exception>
    private static DriftDisplayMode ParseDriftDisplayMode(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "all" => DriftDisplayMode.All,
            "relevant" => DriftDisplayMode.Relevant,
            "none" => DriftDisplayMode.None,
            _ => throw new CliParseException("--drift must be 'all', 'relevant', or 'none'.")
        };
    }

    /// <summary>
    /// Validates one <c>--drift-ignore</c> rule, so an invalid rule fails the run before any input is read.
    /// </summary>
    /// <param name="value">The rule text.</param>
    /// <returns>The rule text unchanged.</returns>
    /// <exception cref="CliParseException">Thrown when the rule is not of the expected form.</exception>
    private static string ParseDriftIgnoreRule(string value)
    {
        return DriftIgnoreRule.TryParse(value, out _)
            ? value
            : throw new CliParseException($"Invalid --drift-ignore rule '{value}': {DriftIgnoreRule.ExpectedForm}");
    }
}
