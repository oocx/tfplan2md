using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The explanation of a value or of a changed value, shown in one popover.
/// </summary>
/// <param name="Id">The popover's id.</param>
/// <param name="Port">The value when it is a port; otherwise <c>null</c>.</param>
/// <param name="Sides">The explained value, or the values before and after the change.</param>
/// <param name="Comparison">Sentences that compare the two values.</param>
internal sealed record ValueExplanation(string Id, string? Port, IReadOnlyList<ExplainedValue> Sides, IReadOnlyList<string> Comparison);

/// <summary>
/// A value with everything the report knows about it.
/// </summary>
/// <param name="Value">The value.</param>
/// <param name="Ports">The well-known ports in it, or <c>null</c>.</param>
/// <param name="Descriptions">What each explainer says about it.</param>
internal sealed record ExplainedValue(
    string Value,
    IReadOnlyList<(string Ports, string Text)>? Ports,
    List<(IValueExplainer Explainer, ValueDescription Description)> Descriptions)
{
    /// <summary>Gets the descriptions as one text.</summary>
    internal string Text => string.Join(", ", Descriptions.Select(entry => entry.Description.Text));

    /// <summary>Gets what identifies the explanation: one value can mean different things in different attributes.</summary>
    internal string Key => Value + "\n" + Text;

    /// <summary>Gets the named networks of an address, or <c>null</c>.</summary>
    internal ExplainedAddress? Address { get; init; }
}

/// <summary>
/// The named networks of an address.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </summary>
/// <param name="Name">The name of the address, or <c>null</c> if only smaller networks inside the range have one.</param>
/// <param name="Inside">The networks inside the range.</param>
/// <param name="Names">All names.</param>
internal sealed record ExplainedAddress(AddressName? Name, IReadOnlyList<NamedNetwork> Inside, NetworkNames Names)
{
    /// <summary>
    /// Finds the networks of an address.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="names">All names.</param>
    /// <returns>The networks, or <c>null</c> if the value is no address or no network fits.</returns>
    internal static ExplainedAddress? Find(string value, NetworkNames names)
    {
        var name = names.Find(value);
        var inside = names.Inside(value);
        return name is null && inside.Count == 0 ? null : new ExplainedAddress(name, inside, names);
    }
}
