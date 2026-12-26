using Oocx.TfPlan2Md.HtmlGeneration.Explanations;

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
}
