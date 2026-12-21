using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Formats the values of one HTML report and collects, per resource, the identifiers behind resolved names for the
/// resource's legend.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.4) and architecture.md (§3.4, identities).
/// </remarks>
/// <param name="formatter">The value formatter, or <c>null</c> to show every value as it is.</param>
/// <param name="secretPolicy">The provider rules for values that stay hidden without a Terraform sensitivity mark.</param>
internal sealed class HtmlValues(IValueDisplayFormatter? formatter, IAttributeSecretPolicy? secretPolicy = null)
{
    /// <summary>The legends of the resources being written, innermost last.</summary>
    private readonly Stack<List<DisplayIdentity>> _legends = new();

    /// <summary>
    /// Starts the values of a resource: names resolve by the resource's rules and their identifiers go to its legend.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The scope; its <see cref="ResourceValueScope.Legend"/> lists the identifiers once the resource is written.</returns>
    internal ResourceValueScope BeginResource(ResourceChangeModel change)
    {
        var legend = new List<DisplayIdentity>();
        _legends.Push(legend);
        return new ResourceValueScope(this, legend, formatter?.BeginResource(change, ShownValues.Of(change, row => IsMasked(change, row))));
    }

    /// <summary>
    /// Returns whether a value must show as <c>(sensitive)</c>: Terraform marks it sensitive, or a provider always hides
    /// it.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="row">The attribute row.</param>
    /// <returns><c>true</c> when the value is hidden.</returns>
    internal bool IsMasked(ResourceChangeModel change, AttributeChangeModel row)
        => row.IsSensitive || (secretPolicy?.IsSecret(change, row) ?? false);

    /// <summary>
    /// Formats a visible value. Never call it with a masked value.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attributePath">The attribute path that selects the formatting.</param>
    /// <param name="value">The value as written in the plan.</param>
    /// <returns>The display value, or <c>null</c> when the value is shown as it is.</returns>
    internal DisplayValue? Format(ResourceChangeModel change, string attributePath, string? value)
        => formatter is null || string.IsNullOrWhiteSpace(value) || IsPlaceholder(value)
            ? null
            : Collect(formatter.Format(change, attributePath, value));

    /// <summary>
    /// Returns the details a provider shows after the resource name on the summary line.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The details, or <c>null</c>.</returns>
    internal DisplayValue? SummaryDetails(ResourceChangeModel change)
        => formatter is null ? null : Collect(formatter.SummaryDetails(change));

    /// <summary>
    /// Returns whether a text is a placeholder of the report rather than a value: masked or known after apply.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns><c>true</c> for a placeholder.</returns>
    internal static bool IsPlaceholder(string value)
        => value.StartsWith("(known after apply", StringComparison.Ordinal) || value.StartsWith("(sensitive", StringComparison.Ordinal);

    /// <summary>
    /// Adds the identifiers of a display value to the legend of the resource being written.
    /// </summary>
    /// <param name="display">The display value.</param>
    /// <returns><paramref name="display"/>.</returns>
    /// <remarks>Also for a value a provider view resolves itself.</remarks>
    internal DisplayValue? Collect(DisplayValue? display)
    {
        if (display is not null && _legends.TryPeek(out var legend))
        {
            legend.AddRange(display.Identities.Where(identity => !legend.Exists(known => DisplayIdentity.SameRow(known, identity))));
        }

        return display;
    }

    /// <summary>
    /// Ends the values of a resource.
    /// </summary>
    private void End() => _legends.Pop();

    /// <summary>
    /// The values of one resource.
    /// </summary>
    /// <param name="owner">The report's values.</param>
    /// <param name="legend">The identifiers behind the resource's resolved names.</param>
    /// <param name="formatterScope">The formatter's own scope, or <c>null</c>.</param>
    internal sealed class ResourceValueScope(HtmlValues owner, List<DisplayIdentity> legend, IDisposable? formatterScope) : IDisposable
    {
        /// <summary>Gets the identifiers behind the resource's resolved names, in order of first use.</summary>
        internal IReadOnlyList<DisplayIdentity> Legend => legend;

        /// <inheritdoc/>
        public void Dispose()
        {
            formatterScope?.Dispose();
            owner.End();
        }
    }
}
