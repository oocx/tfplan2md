using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// What the plan says about why one resource is replaced or changed.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed class CauseFinding
{
    /// <summary>Gets the resource's own edits that force its replacement.</summary>
    internal List<CauseEdit> Edits { get; } = [];

    /// <summary>Gets the reasons that the plan does not explain, or that lie outside the configuration.</summary>
    internal List<IReadOnlyList<DisplayPart>> Texts { get; } = [];

    /// <summary>Gets the proven causes: an attribute and the replaced or added instances its new value comes from.</summary>
    internal List<(string Attribute, List<ResourceChangeModel> Sources)> Causes { get; } = [];

    /// <summary>Gets or sets a value indicating whether at least one of the reasons is a cause that the plan does not name.</summary>
    internal bool HasGap { get; set; }

    /// <summary>
    /// Adds a reason once.
    /// </summary>
    /// <param name="parts">The text; every second part is code.</param>
    internal void AddText(params IReadOnlyList<string> parts)
    {
        var text = parts.Select((part, index) => index % 2 == 0 ? DisplayPart.Plain(part) : DisplayPart.Code(part)).ToList();
        if (!Texts.Exists(known => known.Select(part => part.Text).SequenceEqual(parts, StringComparer.Ordinal)))
        {
            Texts.Add(text);
        }
    }
}
