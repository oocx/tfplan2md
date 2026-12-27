using System.Collections.Immutable;
using Oocx.TfPlan2Md.HtmlGeneration;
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
    /// Gets the documents to write from the one report model, markdown first. A job without a path writes to stdout.
    /// Related feature: docs/features/171-html-output/specification.md (§2.3).
    /// </summary>
    public IReadOnlyList<OutputJob> OutputJobs { get; init; } = [new OutputJob(OutputFormat.Markdown, null)];

    /// <summary>
    /// Gets the switchable views of the HTML report.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags).
    /// </summary>
    public HtmlViewOptions HtmlViews { get; init; } = new();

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
    /// Gets the path of the JSON file with the names of networks and addresses, or <c>null</c>.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    public string? NetworkMappingFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether networks and addresses are shown without names, also without those from the plan.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    public bool NoNetworkNames { get; init; }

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
