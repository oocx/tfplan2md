using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Provider-neutral customization hooks for composing resource renderers on <see cref="DefaultResourceRenderer"/>.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal sealed record DefaultResourceRendererOptions
{
    /// <summary>
    /// Gets a value indicating whether resource-type-specific icon lookup is enabled for attribute tables and large values.
    /// </summary>
    /// <value>
    /// <c>true</c> to pass <see cref="ResourceChangeModel.Type"/> during icon lookup; otherwise <c>false</c>.
    /// </value>
    public bool UseResourceTypeForAttributeIcons { get; init; }

    /// <summary>
    /// Gets a value indicating whether the "_No attribute changes._" message is suppressed when child resource groups are present.
    /// </summary>
    /// <value>
    /// <c>true</c> to suppress the no-attribute-changes fallback for no-op parent resources with child groups; otherwise <c>false</c>.
    /// </value>
    public bool SuppressNoAttributeChangesForNoOpParents { get; init; }

    /// <summary>
    /// Gets a value indicating whether <see cref="DefaultResourceRenderer"/> should suppress its standard inline tags badges section.
    /// </summary>
    /// <value>
    /// <c>true</c> when a custom renderer renders tags in its own layout; otherwise <c>false</c>.
    /// </value>
    public bool SuppressTagsBadges { get; init; }

    /// <summary>
    /// Gets an optional delegate that resolves the HTML summary text for the resource card.
    /// </summary>
    /// <value>
    /// A delegate returning custom summary HTML, or <c>null</c> to use default summary resolution.
    /// </value>
    public Func<ResourceChangeModel, IRenderContext, string?>? ResolveSummary { get; init; }

    /// <summary>
    /// Gets an optional predicate that determines whether the details element should open automatically in auto mode.
    /// </summary>
    /// <value>
    /// A predicate returning <c>true</c> when auto details display mode should open the block; otherwise <c>false</c>.
    /// </value>
    public Func<ResourceChangeModel, IRenderContext, bool>? ShouldOpenDetails { get; init; }

    /// <summary>
    /// Gets an optional delegate invoked immediately before the standard attribute table.
    /// </summary>
    /// <value>
    /// An action rendering custom metadata or pre-table sections, or <c>null</c>.
    /// </value>
    public Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? RenderPreTableSection { get; init; }

    /// <summary>
    /// Gets an optional delegate invoked immediately after the standard attribute table.
    /// </summary>
    /// <value>
    /// An action rendering custom sections (tables, conditions, output values), or <c>null</c>.
    /// </value>
    public Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? RenderAdditionalSection { get; init; }

    /// <summary>
    /// Gets an optional delegate invoked after the large values and the <c>🆔 Identifiers</c> legend, before inline
    /// actions.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (open question 17).
    /// </summary>
    /// <value>
    /// An action rendering trailing sections, or <c>null</c>.
    /// </value>
    public Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? RenderTrailingSection { get; init; }

    /// <summary>
    /// Gets an optional context-aware predicate excluding attribute or element paths already rendered or intentionally suppressed.
    /// </summary>
    /// <value>
    /// A predicate receiving the change model, render context, and attribute path; returns <c>true</c> to exclude from the standard table and large values.
    /// </value>
    public Func<ResourceChangeModel, IRenderContext, string, bool>? ExcludePath { get; init; }

    /// <summary>
    /// Gets an optional predicate indicating that custom sections rendered primary content and "_No attribute changes._" should not be emitted.
    /// </summary>
    /// <value>
    /// A predicate returning <c>true</c> when custom layout rendered content; otherwise <c>false</c>.
    /// </value>
    public Func<ResourceChangeModel, IRenderContext, bool>? SuppressNoChangesMessage { get; init; }

    /// <summary>
    /// Gets an optional predicate controlling whether a child resource group is rendered by <see cref="DefaultResourceRenderer"/>.
    /// </summary>
    /// <value>
    /// A predicate returning <c>true</c> to render the child group or <c>false</c> to skip it when a custom renderer renders it directly.
    /// </value>
    public Func<ResourceChangeModel, ChildResourceGroup, bool>? ShouldRenderChildGroup { get; init; }
}
