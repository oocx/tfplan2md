using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Identity scopes of the writer: resolves the markers of a resource or drift entry and places its legend.
/// </summary>
/// <remarks>
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
internal sealed partial class MarkdownWriter
{
    /// <summary>
    /// Gets or sets the run's identity marker table. When set, every <see cref="BeginResource"/> and
    /// <see cref="BeginIdentityScope"/> scope is finalized on dispose: its markers are resolved and its
    /// <c>🆔 Identifiers</c> legend is written. When <c>null</c> (identity resolution off), output is unchanged.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
    /// </summary>
    internal IdentityMarkerTable? IdentityMarkerTable { get; set; }

    /// <summary>
    /// Starts an identity output scope that is not a resource, such as one drift entry.
    /// </summary>
    /// <returns>A scope that finalizes the identity markers written inside it on dispose.</returns>
    public IDisposable BeginIdentityScope() => new IdentityScope(this, _builder.Length);

    /// <summary>
    /// Writes the legend anchor: the place where the current scope's <c>🆔 Identifiers</c> legend goes. Writes nothing
    /// when identity resolution is off.
    /// </summary>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter IdentityLegendAnchor()
    {
        if (IdentityMarkerTable is not null)
        {
            _builder.Append(IdentityMarkers.Anchor[0]).Append('\n');
        }

        return this;
    }

    /// <summary>
    /// Finalizes the identity markers written since <paramref name="start"/>.
    /// </summary>
    /// <param name="start">The scope's start position.</param>
    private void FinalizeIdentityScope(int start)
    {
        if (IdentityMarkerTable is null || start > _builder.Length)
        {
            return;
        }

        var text = _builder.ToString(start, _builder.Length - start);
        if (!IdentityMarkers.ContainsAny(text))
        {
            return;
        }

        var finalized = IdentityLegendFinalizer.Finalize(text, IdentityMarkerTable);
        _builder.Length = start;
        _builder.Append(finalized);
    }

    /// <summary>
    /// Finalizes the identity markers of a non-resource scope when disposed.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="start">The position where the scope's output starts.</param>
    private sealed class IdentityScope(MarkdownWriter writer, int start) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() => writer.FinalizeIdentityScope(start);
    }
}
