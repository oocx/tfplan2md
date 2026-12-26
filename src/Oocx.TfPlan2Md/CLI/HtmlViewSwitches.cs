using Oocx.TfPlan2Md.HtmlGeneration;

namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Reads the options that switch single views of the HTML report on and off: <c>--html-&lt;name&gt;</c> and
/// <c>--no-html-&lt;name&gt;</c>. The last form given wins.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags).
/// </remarks>
internal sealed class HtmlViewSwitches
{
    /// <summary>The start of an option that switches a view off.</summary>
    private const string OffPrefix = "--no-html-";

    /// <summary>The start of an option that switches a view on.</summary>
    private const string OnPrefix = "--html-";

    /// <summary>The first option of a view as given, or <c>null</c> for none.</summary>
    private string? _firstOption;

    /// <summary>Gets the views to show.</summary>
    internal HtmlViewOptions Views { get; private set; } = new();

    /// <summary>
    /// Applies a command-line argument if it is an option of a view.
    /// </summary>
    /// <param name="option">The command-line argument.</param>
    /// <returns><c>true</c> when it was applied.</returns>
    internal bool TryApply(string option)
    {
        var on = !option.StartsWith(OffPrefix, StringComparison.Ordinal);
        var prefix = on ? OnPrefix : OffPrefix;
        var views = !option.StartsWith(prefix, StringComparison.Ordinal) ? null : option[prefix.Length..] switch
        {
            "change-map" => Views with { ChangeMap = on },
            "same-changes" => Views with { SameChanges = on },
            "replacement-causes" => Views with { ReplacementCauses = on },
            "network-map" => Views with { NetworkMap = on },
            "traffic-matrix" => Views with { TrafficMatrix = on },
            "access-tree" => Views with { AccessTree = on },
            "conditional-access-flow" => Views with { ConditionalAccessFlow = on },
            "lifecycle-timeline" => Views with { LifecycleTimeline = on },
            "resource-previews" => Views with { ResourcePreviews = on },
            "value-explanations" => Views with { ValueExplanations = on },
            _ => null,
        };
        if (views is null)
        {
            return false;
        }

        Views = views;
        _firstOption ??= option;
        return true;
    }

    /// <summary>
    /// Rejects an option of a view in a run that writes no HTML, where it would have no effect.
    /// </summary>
    /// <param name="jobs">The documents the run writes.</param>
    /// <exception cref="CliParseException">An option was given and no document is HTML.</exception>
    internal void RequireHtmlOutput(IReadOnlyList<OutputJob> jobs)
    {
        if (_firstOption is not null && !jobs.Any(job => job.Format == OutputFormat.Html))
        {
            throw new CliParseException($"{_firstOption} needs HTML output. Add --format html or --html-output.");
        }
    }
}
