using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Formats values for a report without markup of its own, with the formatters of the markdown report: semantic icons,
/// readable Azure resource IDs and resolved names, with the same rules and the same identifier legend.
/// </summary>
/// <remarks>
/// The formatters return parts; this class only decides the same-name collisions of a resource, which the markdown
/// report decides on its finished text (feature 147, ADR-014).
/// Related feature: docs/features/171-html-output/specification.md (§2.4).
/// </remarks>
/// <param name="values">The value formatters of the run.</param>
/// <param name="icons">The icon providers of the run.</param>
/// <param name="renderers">The resource renderers, for summary lines that a renderer builds while it renders.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Connects the value formatters, icons and renderers of a run with the format-neutral display parts.")]
internal sealed class ValueDisplayFormatter(
    ValueFormatterRegistry values,
    IconProviderRegistry? icons,
    ResourceRendererRegistry? renderers = null) : IValueDisplayFormatter
{
    /// <summary>No colliding names: outside a resource, no name is compared with another one.</summary>
    private static readonly HashSet<string> NoCollisions = [];

    /// <summary>Resolves drifted values as the markdown report does.</summary>
    private readonly DriftIdentityFormatter _drift = new(values.Identity);

    /// <summary>The innermost resource being formatted; each one knows the resource around it.</summary>
    private ResourceScope? _resource;

    /// <inheritdoc/>
    public IDisposable BeginResource(ResourceChangeModel change, IReadOnlyList<KeyValuePair<string, string>> shownValues)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(shownValues);
        var resource = new ResourceScope(this, change, values.Identity?.BeginResource(change.Type, change.Address), _resource);
        _resource = resource;
        resource.DecideCollisions(shownValues);
        return resource;
    }

    /// <inheritdoc/>
    public DisplayValue? Format(ResourceChangeModel change, string attributePath, string value)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(value);
        var display = _resource is { } resource && resource.IsFor(change) ? resource.Format(attributePath, value) : FormatParts(change, attributePath, value);
        return IsPlain(display, value) ? null : display?.Resolve(Colliding);
    }

    /// <inheritdoc/>
    public DisplayValue? SummaryDetails(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return RawSummaryDetails(change)?.Resolve(Colliding);
    }

    /// <inheritdoc/>
    public DisplayValue? FormatOutput(OutputChangeModel output, string value)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(value);

        // Outputs have no identifier legend, so the formatters keep the ID next to the name, as in markdown.
        using var suspended = values.Identity?.Suspend();
        var attribute = string.IsNullOrWhiteSpace(output.ReferencedAttributeName) ? output.Name : output.ReferencedAttributeName;
        var display = MarkdownHelpers.AttributeDisplay(attribute, value, output.ProviderName, null, values, icons);
        return IsPlain(display, value) ? null : display?.Resolve(NoCollisions);
    }

    /// <inheritdoc/>
    public DisplayValue? FormatDrift(string resourceType, string attributePath, string value)
        => _drift.Resolve(value, attributePath, resourceType);

    /// <inheritdoc/>
    public DisplayValue? DriftedResourceName(string address) => _drift.ResourceName(address);

    /// <summary>
    /// Returns the summary details before same-name collisions are decided.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The details, or <c>null</c>.</returns>
    private DisplayValue? RawSummaryDetails(ResourceChangeModel change)
        => renderers?.GetRenderer(change.Type) is ISummaryDetailsSource source
            ? source.BuildSummaryDetails(change, values, icons)
            : change.SummaryDetails;

    /// <summary>Gets the colliding names of the resource being formatted.</summary>
    private HashSet<string> Colliding => _resource?.Colliding ?? NoCollisions;

    /// <summary>
    /// Returns whether formatting changed nothing, so the value is shown as the plan has it.
    /// </summary>
    /// <param name="display">The formatted value.</param>
    /// <param name="value">The value as written in the plan.</param>
    /// <returns><c>true</c> when the formatted value is the value itself as code.</returns>
    private static bool IsPlain(DisplayValue? display, string value)
        => display is { Parts: [{ Kind: DisplayPartKind.Code, Identity: null } only] } && string.Equals(only.Text, value.Trim(), StringComparison.Ordinal);

    /// <summary>
    /// Formats a value with the formatters of the run.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attributePath">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The parts, or <c>null</c> for an empty value.</returns>
    private DisplayValue? FormatParts(ResourceChangeModel change, string attributePath, string value)
        => MarkdownHelpers.AttributeDisplay(attributePath, value, change.ProviderName, null, values, icons);

    /// <summary>
    /// The formatted values and same-name collisions of one resource.
    /// </summary>
    /// <param name="owner">The formatter.</param>
    /// <param name="change">The resource.</param>
    /// <param name="identityScope">The identity resolver's scope for the resource, or <c>null</c>.</param>
    /// <param name="outer">The resource around this one, or <c>null</c>.</param>
    private sealed class ResourceScope(ValueDisplayFormatter owner, ResourceChangeModel change, IDisposable? identityScope, ResourceScope? outer) : IDisposable
    {
        /// <summary>The parts of each formatted value, by attribute path and value.</summary>
        private readonly Dictionary<(string Path, string Value), DisplayValue?> _formatted = [];

        /// <summary>Gets the names that more than one ID of the resource resolves to.</summary>
        internal HashSet<string> Colliding { get; private set; } = NoCollisions;

        /// <summary>
        /// Decides the same-name collisions of the resource from the values the report shows, before it writes the
        /// first one. The summary line counts too: it can name an identity that no changed attribute has.
        /// </summary>
        /// <param name="shownValues">The attribute paths and values, never a masked one.</param>
        internal void DecideCollisions(IReadOnlyList<KeyValuePair<string, string>> shownValues)
            => Colliding = DisplayIdentityReference.CollidingNames(shownValues
                .SelectMany(shown => Format(shown.Key, shown.Value)?.Parts ?? [])
                .Concat(owner.RawSummaryDetails(change)?.Parts ?? [])
                .Select(part => part.Identity)
                .OfType<DisplayIdentityReference>());

        /// <summary>
        /// Returns whether this is the scope of a resource, so values of another one are never cached here.
        /// </summary>
        /// <param name="other">The resource.</param>
        /// <returns><c>true</c> for the resource of this scope.</returns>
        internal bool IsFor(ResourceChangeModel other) => ReferenceEquals(change, other);

        /// <summary>
        /// Formats a value, once per resource.
        /// </summary>
        /// <param name="attributePath">The attribute path.</param>
        /// <param name="value">The value.</param>
        /// <returns>The parts, or <c>null</c> for an empty value.</returns>
        internal DisplayValue? Format(string attributePath, string value)
        {
            if (!_formatted.TryGetValue((attributePath, value), out var display))
            {
                display = owner.FormatParts(change, attributePath, value);
                _formatted[(attributePath, value)] = display;
            }

            return display;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            identityScope?.Dispose();
            if (ReferenceEquals(owner._resource, this))
            {
                owner._resource = outer;
            }
        }
    }
}
