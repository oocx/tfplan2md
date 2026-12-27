using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Base class for AzureRM resource renderers that compose custom sections onto <see cref="DefaultResourceRenderer"/>
/// or delegate directly when specialized data is not available.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal abstract class AzureRmDelegatingRenderer(string resourceType) : IResourceRenderer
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
    /// Renders a resource composed onto <see cref="DefaultResourceRenderer"/> with provider-neutral customization hooks.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    /// <param name="options">Composition customization options.</param>
    protected static void RenderComposed(
        MarkdownWriter writer,
        ResourceChangeModel change,
        IRenderContext context,
        DefaultResourceRendererOptions options)
    {
        new DefaultResourceRenderer(options).Render(writer, change, context);
    }

    /// <summary>
    /// Determines whether an attribute path belongs to a nested rule collection block such as <c>security_rule</c> or <c>rule</c>.
    /// </summary>
    /// <param name="path">The attribute or element path.</param>
    /// <param name="blockName">The block attribute name.</param>
    /// <returns><c>true</c> if the path is the block or a descendant path under it; otherwise <c>false</c>.</returns>
    protected static bool IsNestedBlockPath(string path, string blockName)
        => string.Equals(path, blockName, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(blockName + "[", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(blockName + ".", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the change rows to show on update and replace: unchanged rows only with
    /// <c>--show-unchanged-values</c> (U1).
    /// Related feature: docs/features/158-name-matched-object-lists/specification.md.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="change">The resource change.</param>
    /// <param name="rows">All change rows.</param>
    /// <param name="context">The render context.</param>
    /// <param name="icon">Reads a row's change icon.</param>
    /// <returns>The rows to show.</returns>
    protected static IReadOnlyList<T> VisibleChanges<T>(ResourceChangeModel change, IReadOnlyList<T> rows, IRenderContext context, Func<T, string?> icon)
    {
        if (context.ShowUnchangedValues || change.Action is not (TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep))
        {
            return rows;
        }

        var visible = new List<T>(rows.Count);
        foreach (var row in rows)
        {
            if (!string.Equals(icon(row), ActionIcons.Unchanged, StringComparison.Ordinal))
            {
                visible.Add(row);
            }
        }

        return visible;
    }
}
