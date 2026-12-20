using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Shared composition and header helpers for Azure Firewall rule collection renderers.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal static class FirewallCollectionRendererSupport
{
    /// <summary>
    /// Header attribute names rendered in the summary bar when unchanged or single-sided.
    /// </summary>
    private static readonly HashSet<string> HeaderAttributeNames = new(StringComparer.Ordinal) { "name", "priority", "action" };

    /// <summary>
    /// Resolves the preferred diff format for a render context.
    /// </summary>
    /// <param name="context">Render context.</param>
    /// <returns>The resolved <see cref="LargeValueFormat"/>.</returns>
    internal static LargeValueFormat ResolveLargeValueFormat(IRenderContext context)
        => ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget);

    /// <summary>
    /// Determines whether an attribute path is consumed by the rule collection custom sections
    /// (excluding header attributes that actually changed on update/replace).
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="changedHeaders">Set of changed header scalar names.</param>
    /// <returns><c>true</c> if the path should be excluded from the standard attribute table; otherwise <c>false</c>.</returns>
    internal static bool ShouldExcludePath(string path, HashSet<string> changedHeaders)
    {
        if (string.Equals(path, "rule", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("rule[", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("rule.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return HeaderAttributeNames.Contains(path) && !changedHeaders.Contains(path);
    }

    /// <summary>
    /// Identifies top-level collection header attributes whose before/after values differ on two-sided changes. A changed
    /// sensitive header shows <c>(sensitive)</c> on both sides, so the raw values decide and it moves to the attribute
    /// table as a masked change row (docs/issues/167-rendering-fixes/analysis.md, scope D, code review round 5).
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <returns>Set of changed header attribute names that belong in the Before/After attribute table.</returns>
    internal static HashSet<string> GetChangedHeaderAttributes(ResourceChangeModel change)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        if (change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget)
        {
            return changed;
        }

        foreach (var attribute in change.AttributeChanges)
        {
            if (HeaderAttributeNames.Contains(attribute.Name)
                && AttributeChangeDetection.IsChanged(change, attribute))
            {
                changed.Add(attribute.Name);
            }
        }

        return changed;
    }

    /// <summary>
    /// Writes a collection header bar showing unchanged collection name, priority, and action fields.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="name">Collection name.</param>
    /// <param name="priority">Formatted priority value.</param>
    /// <param name="action">Formatted action value.</param>
    /// <param name="changedHeaders">Set of changed header field names omitted from the bar.</param>
    internal static void WriteHeaderBar(
        MarkdownWriter writer,
        string? name,
        string? priority,
        string? action,
        HashSet<string> changedHeaders)
    {
        var parts = new List<string>(3);
        if (!changedHeaders.Contains("name") && !string.IsNullOrEmpty(name))
        {
            parts.Add($"**Collection:** `{MarkdownHelpers.EscapeMarkdown(name)}`");
        }

        if (!changedHeaders.Contains("priority") && !string.IsNullOrEmpty(priority))
        {
            parts.Add($"**Priority:** `{MarkdownHelpers.EscapeMarkdown(priority)}`");
        }

        if (!changedHeaders.Contains("action") && !string.IsNullOrEmpty(action))
        {
            parts.Add($"**Action:** {action}");
        }

        if (parts.Count > 0)
        {
            writer.Paragraph(string.Join(" | ", parts));
            writer.BlankLine();
        }
    }

    /// <summary>
    /// Resolves heading and side for single-sided actions (<c>create</c>, <c>delete</c>, <c>forget</c>).
    /// </summary>
    /// <param name="action">Terraform action.</param>
    /// <param name="createHeading">Heading to emit on create actions.</param>
    /// <param name="heading">Resolved section heading.</param>
    /// <param name="useBefore">True to read before-state rows; false for after-state rows.</param>
    /// <returns><c>true</c> for single-sided actions; <c>false</c> for two-sided diff actions.</returns>
    internal static bool TryResolveSingleSideHeading(string action, string createHeading, out string heading, out bool useBefore)
    {
        if (string.Equals(action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase))
        {
            heading = createHeading;
            useBefore = false;
            return true;
        }

        if (string.Equals(action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase))
        {
            heading = "Rules (being deleted)";
            useBefore = true;
            return true;
        }

        if (string.Equals(action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase))
        {
            heading = "Rules (removed from state)";
            useBefore = true;
            return true;
        }

        heading = string.Empty;
        useBefore = false;
        return false;
    }

    /// <summary>
    /// Returns the change rows visible for the active action and <see cref="IRenderContext.ShowUnchangedValues"/> setting.
    /// </summary>
    /// <typeparam name="T">Rule change row type.</typeparam>
    /// <param name="change">The resource change.</param>
    /// <param name="rows">All rule change rows.</param>
    /// <param name="context">The render context.</param>
    /// <param name="icon">Accessor for the row's change symbol.</param>
    /// <returns>The rows that should render.</returns>
    internal static List<T> GetVisibleChanges<T>(
        ResourceChangeModel change,
        IReadOnlyList<T> rows,
        IRenderContext context,
        Func<T, string?> icon)
    {
        if (context.ShowUnchangedValues || change.Action is not (TerraformActions.Update or TerraformActions.Replace))
        {
            return rows is List<T> list ? list : [.. rows];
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
