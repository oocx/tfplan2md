using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Explains values such as well-known ports, address ranges and schedules: the value becomes a button that opens a short
/// explanation on hover, keyboard focus or click. Equal explanations share one popover, written once at the end of the
/// report.
/// </summary>
/// <remarks>
/// Everything comes from the value itself or from data compiled into the binary (R6). Only shown values reach this class:
/// a masked value is never explained and never compared with (R7).
/// Related feature: docs/features/171-html-output/specification.md (§2.5), specification-html-insights.md (view 10),
/// architecture.md (§3.5.1).
/// </remarks>
/// <param name="ids">The element ids.</param>
/// <param name="explainers">The kinds of values to explain besides ports; empty when the view is off.</param>
/// <param name="networkNames">The names of networks and addresses; <c>null</c> or empty when the view is off.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Collects every kind of explanation for the shared popovers (docs/features/171-html-output/).")]
internal sealed class ExplanationPopovers(ElementIds ids, IReadOnlyList<IValueExplainer> explainers, NetworkNames? networkNames = null)
{
    /// <summary>The explanations in the order of first use.</summary>
    private readonly List<ValueExplanation> _explanations = [];

    /// <summary>The explanations by what they say.</summary>
    private readonly Dictionary<string, ValueExplanation> _byContent = new(StringComparer.Ordinal);

    /// <summary>
    /// Finds the explanation of a shown value.
    /// </summary>
    /// <param name="resourceType">The Terraform type of the resource.</param>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The value, never a masked one.</param>
    /// <param name="other">The value on the other side of the change, or <c>null</c> when there is none to show.</param>
    /// <param name="beforeSide">Whether <paramref name="value"/> is the value before the change.</param>
    /// <returns>The explanation, or <c>null</c>.</returns>
    internal ValueExplanation? Find(string resourceType, string path, string? value, string? other = null, bool beforeSide = false)
    {
        if (Explain(resourceType, path, value) is not { } side)
        {
            return null;
        }

        // Each port keeps a popover of its own: there is nothing to compare between two ports.
        if (side.Ports is null && !string.Equals(value, other, StringComparison.Ordinal)
            && Explain(resourceType, path, other) is { Ports: null } otherSide)
        {
            var (before, after) = beforeSide ? (side, otherSide) : (otherSide, side);
            return Register(before.Key + "\n" + after.Key, "ex", null, [before, after], Compare(before, after));
        }

        return Register(side.Key, side.Ports is null ? "ex" : "pt", side.Ports is null ? null : side.Value, [side], []);
    }

    /// <summary>
    /// Finds the explanation of an address with a name, wherever it stands.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The explanation, or <c>null</c> when the view is off.</returns>
    internal ValueExplanation? FindAddress(string address)
        => networkNames?.IsEmpty != false ? null : Find(string.Empty, "address", address);

    /// <summary>
    /// Writes the popover of every explanation. Call it once, after the last resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    internal void WriteAll(HtmlWriter html)
    {
        foreach (var explanation in _explanations)
        {
            ExplanationView.WritePopover(html, explanation);
        }
    }

    /// <summary>
    /// Explains one value.
    /// </summary>
    /// <param name="resourceType">The Terraform type of the resource.</param>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The explained value, or <c>null</c> when nothing is known about it.</returns>
    private ExplainedValue? Explain(string resourceType, string path, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var ports = WellKnownPorts.IsPortAttribute(path) ? WellKnownPorts.Explain(value) : null;
        var descriptions = new List<(IValueExplainer Explainer, ValueDescription Description)>();
        foreach (var explainer in explainers)
        {
            if (explainer.Describe(resourceType, path, value) is { } description)
            {
                descriptions.Add((explainer, description));
            }
        }

        var address = networkNames is null ? null : ExplainedAddress.Find(value, networkNames);
        return ports is null && address is null && descriptions.Count == 0 ? null : new ExplainedValue(value, ports, descriptions) { Address = address };
    }

    /// <summary>
    /// Compares two explained values.
    /// </summary>
    /// <param name="before">The value before the change.</param>
    /// <param name="after">The value after the change.</param>
    /// <returns>One sentence per kind that says more than the two explanations.</returns>
    private static List<string> Compare(ExplainedValue before, ExplainedValue after)
        => before.Descriptions
            .Where(entry => after.Descriptions.Exists(other => ReferenceEquals(other.Explainer, entry.Explainer)))
            .Select(entry => entry.Explainer.Compare(before.Value, after.Value))
            .OfType<string>()
            .ToList();

    /// <summary>
    /// Returns the explanation with some content, creating it on first use.
    /// </summary>
    /// <param name="content">What identifies the content.</param>
    /// <param name="prefix">The prefix of its id.</param>
    /// <param name="port">The port value, or <c>null</c> when it explains no port.</param>
    /// <param name="sides">The explained values.</param>
    /// <param name="comparison">The sentences that compare them.</param>
    /// <returns>The explanation.</returns>
    private ValueExplanation Register(string content, string prefix, string? port, IReadOnlyList<ExplainedValue> sides, IReadOnlyList<string> comparison)
    {
        if (!_byContent.TryGetValue(content, out var explanation))
        {
            explanation = new ValueExplanation(port is null ? ids.Next(prefix) : ids.Create(prefix, port), port, sides, comparison);
            _byContent.Add(content, explanation);
            _explanations.Add(explanation);
        }

        return explanation;
    }
}
