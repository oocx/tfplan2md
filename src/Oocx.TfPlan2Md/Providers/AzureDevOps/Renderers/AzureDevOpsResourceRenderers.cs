using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Base class for Azure DevOps resource renderers that delegate to <see cref="DefaultResourceRenderer"/>.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal class AzureDevOpsDelegatingRenderer(string resourceType) : IResourceRenderer
{
    /// <summary>
    /// Default fallback renderer.
    /// </summary>
    private readonly DefaultResourceRenderer _defaultRenderer = new();

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    public virtual void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        _defaultRenderer.Render(writer, change, context);
    }

    /// <summary>
    /// Determines whether a resource is updated or replaced, the actions on which unchanged items are hidden (U1).
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> for update and replace.</returns>
    protected static bool IsUpdateOrReplace(ResourceChangeModel change)
        => change.Action is TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep;

    /// <summary>
    /// Returns the change rows to show: unchanged rows only with <c>--show-unchanged-values</c> (U1).
    /// Related feature: docs/features/158-name-matched-object-lists/specification.md.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="rows">All change rows.</param>
    /// <param name="context">The render context.</param>
    /// <param name="icon">Reads a row's change icon.</param>
    /// <returns>The rows to show.</returns>
    protected static IReadOnlyList<T> VisibleChanges<T>(IReadOnlyList<T> rows, IRenderContext context, Func<T, string?> icon)
        => context.ShowUnchangedValues
            ? rows
            : rows.Where(row => !string.Equals(icon(row), ActionIcons.Unchanged, StringComparison.Ordinal)).ToList();
}
