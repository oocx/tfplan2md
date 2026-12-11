using System.Collections.Immutable;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using Oocx.TfPlan2Md.RenderTargets;

namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Represents the parsed command-line options.
/// </summary>
internal record CliOptions
{
    /// <summary>
    /// Gets the input file path. If null, read from stdin.
    /// </summary>
    public string? InputFile { get; init; }

    /// <summary>
    /// Gets the list of code analysis SARIF file patterns provided via CLI.
    /// Related feature: docs/features/056-static-analysis-integration/specification.md.
    /// </summary>
    public IReadOnlyList<string> CodeAnalysisResultsPatterns { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the minimum severity level for code analysis findings to include.
    /// Related feature: docs/features/056-static-analysis-integration/specification.md.
    /// </summary>
    public string? CodeAnalysisMinimumLevel { get; init; }

    /// <summary>
    /// Gets the severity level at which to fail on code analysis findings.
    /// Related feature: docs/features/056-static-analysis-integration/specification.md.
    /// </summary>
    public string? FailOnStaticCodeAnalysisErrorsLevel { get; init; }

    /// <summary>
    /// Gets the output file path. If null, write to stdout.
    /// </summary>
    public string? OutputFile { get; init; }

    /// <summary>
    /// Gets the selected built-in template name.
    /// </summary>
    public string? TemplatePath { get; init; }

    /// <summary>
    /// Gets the optional custom report title provided via the CLI.
    /// Related feature: docs/features/020-custom-report-title/specification.md.
    /// </summary>
    /// <value>
    /// Custom level-1 heading text for the generated report. When null, templates fall back to their defaults.
    /// </value>
    public string? ReportTitle { get; init; }

    /// <summary>
    /// Gets a value indicating whether to show sensitive values unmasked.
    /// </summary>
    public bool ShowSensitive { get; init; }

    /// <summary>
    /// Gets a value indicating whether to show help information.
    /// </summary>
    public bool ShowHelp { get; init; }

    /// <summary>
    /// Gets a value indicating whether to show version information.
    /// </summary>
    public bool ShowVersion { get; init; }

    /// <summary>
    /// Gets the optional principal mapping file path.
    /// </summary>
    public string? PrincipalMappingFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether unchanged attribute values are included in the output.
    /// Related feature: docs/features/014-unchanged-values-cli-option/specification.md.
    /// </summary>
    public bool ShowUnchangedValues { get; init; }

    /// <summary>
    /// Gets the ordered generic resource name paths supplied by the caller.
    /// An empty list leaves the built-in candidate order in effect.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </summary>
    public ImmutableArray<string> SummaryNameAttributes { get; init; } = ImmutableArray<string>.Empty;

    /// <summary>
    /// Gets a value indicating whether outputs with a no-op action should be omitted.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </summary>
    public bool HideUnchangedOutputs { get; init; }

    /// <summary>
    /// Gets a value indicating whether identity resolution is turned off: generic GUID names, drift names,
    /// summary identities, known-after-apply names and identifier legends. Existing attribute-specific resolutions
    /// then render in their inline formats with the ID beside the name, as before feature 147.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Turning resolution off).
    /// </summary>
    public bool NoResolveGuids { get; init; }

    /// <summary>
    /// Gets the path of the JSON file that receives the standalone GUIDs resolution could not name, or <c>null</c>.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Unresolved GUIDs).
    /// </summary>
    public string? UnresolvedGuidsFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether tfplan2md metadata should be hidden from the report header.
    /// Related feature: docs/features/029-report-presentation-enhancements/specification.md.
    /// </summary>
    public bool HideMetadata { get; init; }

    /// <summary>
    /// Gets a value indicating whether attribute change rows where before and after values
    /// are Azure resource IDs that differ only in casing are suppressed.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </summary>
    public bool IgnoreAzureIdCaseChanges { get; init; }

    /// <summary>
    /// Gets the target platform for markdown rendering.
    /// Related feature: docs/features/047-provider-code-separation/specification.md.
    /// </summary>
    public RenderTarget RenderTarget { get; init; }

    /// <summary>
    /// Gets a value indicating whether debug diagnostic information should be appended to the report.
    /// Related feature: docs/features/038-debug-output/specification.md.
    /// </summary>
    /// <remarks>
    /// When enabled, debug output includes:
    /// <list type="bullet">
    /// <item><description>Principal mapping diagnostics (load status, type counts, failed resolutions)</description></item>
    /// <item><description>Template resolution decisions (which template was used for each resource type)</description></item>
    /// </list>
    /// The debug information is appended to the markdown report as a separate "Debug Information" section.
    /// </remarks>
    public bool Debug { get; init; }

    /// <summary>
    /// Gets the display mode for resource details blocks.
    /// Related feature: docs/features/092-details-display-mode/specification.md.
    /// </summary>
    public DetailsDisplayMode DetailsDisplayMode { get; init; }

    /// <summary>
    /// Gets the display mode for drift detected outside Terraform's planned changes.
    /// Related feature: docs/features/145-drift-rendering/specification.md.
    /// </summary>
    public DriftDisplayMode DriftDisplayMode { get; init; }

    /// <summary>
    /// Gets the drift ignore rules given with <c>--drift-ignore</c>, in command-line order. Each rule was validated
    /// while parsing.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
    /// </summary>
    public IReadOnlyList<string> DriftIgnoreRules { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the drift ignore rule files given with <c>--drift-ignore-file</c>, in command-line order. The files are
    /// read during composition, so parsing stays free of file I/O.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
    /// </summary>
    public IReadOnlyList<string> DriftIgnoreFiles { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Parses command-line arguments into CliOptions.
/// </summary>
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
        string? templatePath = null;
        string? principalMappingFile = null;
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
                    if (i + 1 < args.Length)
                    {
                        outputFile = args[++i];
                    }
                    else
                    {
                        throw new CliParseException("--output requires a file path argument.");
                    }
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

        return new CliOptions
        {
            InputFile = inputFile,
            OutputFile = outputFile,
            TemplatePath = templatePath,
            ShowSensitive = showSensitive,
            ShowHelp = showHelp,
            ShowVersion = showVersion,
            PrincipalMappingFile = principalMappingFile,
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

/// <summary>
/// Exception thrown when CLI parsing fails.
/// </summary>
public class CliParseException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class.
    /// </summary>
    public CliParseException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public CliParseException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class with a specified error message and inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of this exception.</param>
    public CliParseException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
