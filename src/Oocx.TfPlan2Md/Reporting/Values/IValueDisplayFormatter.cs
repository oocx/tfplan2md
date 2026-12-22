namespace Oocx.TfPlan2Md.Reporting.Values;

/// <summary>
/// Formats attribute values, outputs, drift and resource summary details for a report without markup of its own.
/// </summary>
/// <remarks>
/// The HTML report renders the parts; it never sees the formatters, so it has no dependency on the markdown code.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </remarks>
internal interface IValueDisplayFormatter
{
    /// <summary>
    /// Starts formatting the values of one resource, so that resolved names follow the resource's own rules.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="shownValues">The attribute values the report shows for the resource (path and value), never a
    /// masked one; same-name collisions are decided on them, as the markdown report decides them on its text.</param>
    /// <returns>A scope that ends the resource when disposed.</returns>
    IDisposable BeginResource(ResourceChangeModel change, IReadOnlyList<KeyValuePair<string, string>> shownValues);

    /// <summary>
    /// Formats one visible value of an attribute. Never call it with a masked value.
    /// </summary>
    /// <param name="change">The resource the attribute belongs to.</param>
    /// <param name="attributePath">The attribute path that selects the formatting, such as <c>principal_id</c>.</param>
    /// <param name="value">The value as written in the plan.</param>
    /// <returns>The display value, or <c>null</c> when the value is shown as it is.</returns>
    DisplayValue? Format(ResourceChangeModel change, string attributePath, string value);

    /// <summary>
    /// Returns the details a provider shows after the resource name on the summary line, such as
    /// <c>👤 Jane Doe → 🛡️ Reader on 📁 rg-demo</c>.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The details, or <c>null</c> when the resource has none.</returns>
    DisplayValue? SummaryDetails(ResourceChangeModel change);

    /// <summary>
    /// Formats the visible value of an output, by the attribute it refers to. Never call it with a masked output.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <param name="value">Its value as text.</param>
    /// <returns>The display value, or <c>null</c> when the value is shown as it is.</returns>
    DisplayValue? FormatOutput(OutputChangeModel output, string value);

    /// <summary>
    /// Resolves an identifier in a drifted value to its name. Never call it with a masked value.
    /// </summary>
    /// <param name="resourceType">The type of the drifted resource.</param>
    /// <param name="attributePath">The attribute path the value appears under.</param>
    /// <param name="value">The value as written in the plan.</param>
    /// <returns>The name with its identity, or <c>null</c> when the value is shown as it is. Same-name collisions are the
    /// caller's to decide, because only it knows which values stand together (<see cref="DisplayValue.Resolve"/>).</returns>
    DisplayValue? FormatDrift(string resourceType, string attributePath, string value);

    /// <summary>
    /// Returns the display name of a drifted resource whose address says nothing about it, such as a role assignment.
    /// </summary>
    /// <param name="address">The resource address.</param>
    /// <returns>The name, or <c>null</c> when the address stands alone.</returns>
    DisplayValue? DriftedResourceName(string address);
}
