using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Attribute table rendering helpers shared by default and provider-extended resource renderers.
/// </summary>
internal sealed partial class DefaultResourceRenderer
{
    /// <summary>
    /// Renders attribute changes table according to action semantics.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="smallAttributes">Non-large attribute changes.</param>
    /// <param name="useKnownAfterApplyFormatting">Whether known-after-apply formatting is enabled.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for attribute value enrichment.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry for resource-type-aware icon resolution.</param>
    /// <param name="useResourceTypeForAttributeIcons">When <c>true</c>, passes the resource type for icon lookup.</param>
    /// <param name="showUnchangedValues">Whether unchanged named elements are shown (feature 158).</param>
    /// <param name="excludePath">Optional predicate for rows and elements shown elsewhere.</param>
    private static void RenderAttributeTable(
        MarkdownWriter writer,
        ResourceChangeModel change,
        AttributeChangeModel[] smallAttributes,
        bool useKnownAfterApplyFormatting,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool useResourceTypeForAttributeIcons = false,
        bool showUnchangedValues = false,
        Func<string, bool>? excludePath = null)
    {
        // Resources with name-matched lists render element groups (docs/features/158-name-matched-object-lists/design.md,
        // section 6); all other resources keep the flat table unchanged.
        var tree = BuildTableTree(change, showUnchangedValues, excludePath);
        if (tree is null ? smallAttributes.Length == 0 : !HasNamedTableContent(tree.Items, smallAttributes))
        {
            return;
        }

        if (change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget)
        {
            RenderSingleValueTable(writer, change, smallAttributes, useKnownAfterApplyFormatting, valueFormatterRegistry, iconProviderRegistry, useResourceTypeForAttributeIcons, tree: tree);
        }
        else
        {
            RenderBeforeAfterTable(writer, change, smallAttributes, useKnownAfterApplyFormatting, valueFormatterRegistry, iconProviderRegistry, useResourceTypeForAttributeIcons, tree);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders an optional collapsed single-value section using the default renderer's value and large-attribute formatting.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="title">Accessible summary text for the collapsed section.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="attributes">Display-ready secondary attributes.</param>
    /// <param name="context">Global render context.</param>
    internal static void RenderAdditionalAttributeSection(
        MarkdownWriter writer,
        string title,
        ResourceChangeModel change,
        IReadOnlyList<AttributeChangeModel> attributes,
        IRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(context);

        if (attributes.Count == 0)
        {
            return;
        }

        writer.DetailsOpen(MarkdownHelpers.EscapeMarkdown(title));
        writer.BlankLine();

        var smallAttributes = attributes.Where(IsTableAttribute).ToArray();
        var largeAttributes = attributes.Where(attribute => attribute.IsLarge).ToArray();
        if (smallAttributes.Length > 0)
        {
            RenderSingleValueTable(
                writer,
                change,
                smallAttributes,
                useKnownAfterApplyFormatting: false,
                context.ValueFormatterRegistry,
                context.IconProviderRegistry,
                firstColumnHeader: "Setting",
                preferAfterValue: true);
            writer.BlankLine();
        }

        RenderLargeAttributes(writer, change, largeAttributes, smallAttributes.Length > 0, IsTwoSided(change), context);
        writer.DetailsClose();
        writer.BlankLine();
    }

    /// <summary>
    /// Renders a two-column attribute table for create/delete/forget actions.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="smallAttributes">Non-large attribute changes.</param>
    /// <param name="useKnownAfterApplyFormatting">Whether known-after-apply formatting is enabled.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for attribute value enrichment.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry for resource-type-aware icon resolution.</param>
    /// <param name="useResourceTypeForAttributeIcons">When <c>true</c>, passes the resource type for icon lookup.</param>
    /// <param name="firstColumnHeader">Label for the attribute-name column.</param>
    /// <param name="preferAfterValue">When <c>true</c>, displays the desired value regardless of the resource action.</param>
    /// <param name="tree">The named element tree when rows are grouped by named element; otherwise <c>null</c>.</param>
    private static void RenderSingleValueTable(
        MarkdownWriter writer,
        ResourceChangeModel change,
        AttributeChangeModel[] smallAttributes,
        bool useKnownAfterApplyFormatting,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool useResourceTypeForAttributeIcons = false,
        string firstColumnHeader = "Attribute",
        bool preferAfterValue = false,
        NamedElementTree? tree = null)
    {
        // Use fixed-width separators to preserve baseline output for all cases.
        _ = useKnownAfterApplyFormatting;
        writer.Raw($"| {firstColumnHeader} | Value |\n");
        writer.Raw("| ----------- | ------- |\n");

        var useAfter = preferAfterValue || change.Action == "create";
        var resourceType = useResourceTypeForAttributeIcons ? change.Type : null;
        string[] Cells(AttributeChangeModel attribute, string nameCell)
            => FormatSingleValueRow(change, attribute, nameCell, useAfter, valueFormatterRegistry, iconProviderRegistry, resourceType);

        if (tree is not null)
        {
            WriteNamedRows(writer, change, tree.Items, smallAttributes, 0, withMarkers: false, Cells);
            return;
        }

        foreach (var attribute in smallAttributes)
        {
            if (ShouldSkipTagAttribute(change, attribute.Name))
            {
                continue;
            }

            writer.TableRow(Cells(attribute, MarkdownHelpers.EscapeAttributePath(attribute.Name)));
        }
    }

    /// <summary>
    /// Appends two-column single-value attribute rows to an already open markdown attribute table.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="attributes">Attributes to emit.</param>
    /// <param name="context">Global render context.</param>
    internal static void AppendSingleValueRows(
        MarkdownWriter writer,
        ResourceChangeModel change,
        IReadOnlyList<AttributeChangeModel> attributes,
        IRenderContext context)
    {
        var useAfter = change.Action == "create";
        foreach (var attribute in attributes)
        {
            writer.TableRow(FormatSingleValueRow(
                change,
                attribute,
                MarkdownHelpers.EscapeAttributePath(attribute.Name),
                useAfter,
                context.ValueFormatterRegistry,
                context.IconProviderRegistry));
        }
    }

    /// <summary>
    /// Formats a two-column single-value attribute row using the standard table value formatter and finding indicator.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="attribute">Attribute change model.</param>
    /// <param name="nameCell">Escaped attribute name cell.</param>
    /// <param name="useAfter">True to render the after value; false for the before value.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="resourceType">Optional resource type for resource-scoped icon lookup.</param>
    /// <returns>Two-element table row containing attribute name (with finding badge) and formatted value.</returns>
    internal static string[] FormatSingleValueRow(
        ResourceChangeModel change,
        AttributeChangeModel attribute,
        string nameCell,
        bool useAfter,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        string? resourceType = null)
    {
        var raw = useAfter ? attribute.After : attribute.Before;
        var value = attribute.Collection is not null
            ? FormatCollectionCell(attribute, !useAfter, false, change, resourceType, valueFormatterRegistry, iconProviderRegistry)
            : FormatTableValue(attribute, raw, change.ProviderName, resourceType, valueFormatterRegistry, iconProviderRegistry);
        var indicator = GetAttributeFindingIndicator(attribute.SourcePath, change.CodeAnalysisFindings);
        return [nameCell + indicator, value];
    }

    /// <summary>
    /// Renders a three-column before/after attribute table for update-like actions.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="smallAttributes">Non-large attribute changes.</param>
    /// <param name="useKnownAfterApplyFormatting">Whether known-after-apply formatting is enabled.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for attribute value enrichment.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry for resource-type-aware icon resolution.</param>
    /// <param name="useResourceTypeForAttributeIcons">When <c>true</c>, passes the resource type for icon lookup.</param>
    /// <param name="tree">The named element tree when rows are grouped by named element; otherwise <c>null</c>.</param>
    private static void RenderBeforeAfterTable(MarkdownWriter writer, ResourceChangeModel change, AttributeChangeModel[] smallAttributes, bool useKnownAfterApplyFormatting, ValueFormatterRegistry? valueFormatterRegistry, IconProviderRegistry? iconProviderRegistry, bool useResourceTypeForAttributeIcons = false, NamedElementTree? tree = null)
    {
        // Use fixed-width separators to preserve baseline output for all cases.
        _ = useKnownAfterApplyFormatting;
        writer.Raw("| Attribute | Before | After |\n");
        writer.Raw("| ----------- | -------- | ------- |\n");

        var resourceType = useResourceTypeForAttributeIcons ? change.Type : null;
        string[] Cells(AttributeChangeModel attribute, string nameCell)
        {
            var beforeValue = attribute.Collection is not null
                ? FormatCollectionCell(attribute, true, true, change, resourceType, valueFormatterRegistry, iconProviderRegistry)
                : FormatTableValue(attribute, attribute.Before, change.ProviderName, resourceType, valueFormatterRegistry, iconProviderRegistry);
            var afterValue = attribute.Collection is not null
                ? FormatCollectionCell(attribute, false, true, change, resourceType, valueFormatterRegistry, iconProviderRegistry)
                : FormatTableValue(attribute, attribute.After, change.ProviderName, resourceType, valueFormatterRegistry, iconProviderRegistry);
            var indicator = GetAttributeFindingIndicator(attribute.SourcePath, change.CodeAnalysisFindings);

            return [
                nameCell + indicator,
                string.IsNullOrEmpty(beforeValue) ? "-" : beforeValue,
                string.IsNullOrEmpty(afterValue) ? "-" : afterValue
            ];
        }

        if (tree is not null)
        {
            WriteNamedRows(writer, change, tree.Items, smallAttributes, 0, withMarkers: true, Cells);
            return;
        }

        foreach (var attribute in smallAttributes)
        {
            writer.TableRow(Cells(attribute, MarkdownHelpers.EscapeAttributePath(attribute.Name)));
        }
    }

    /// <summary>
    /// Builds the named element tree of the attribute table, or <c>null</c> when no shown element remains.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="showUnchangedValues">Whether unchanged values and elements are included.</param>
    /// <param name="excludePath">Optional predicate excluding rows and elements handled by an additional section.</param>
    /// <returns>The constructed element tree, or <c>null</c> when no named elements remain.</returns>
    private static NamedElementTree? BuildTableTree(ResourceChangeModel change, bool showUnchangedValues, Func<string, bool>? excludePath)
    {
        if (change.NamedElements.Count == 0)
        {
            return null;
        }

        if (excludePath is null)
        {
            return NamedElementTree.Build(change, showUnchangedValues);
        }

        var elements = change.NamedElements.Where(element => !excludePath(element.Path)).ToList();
        return elements.Count == 0
            ? null
            : NamedElementTree.Build(change.AttributeChanges.Where(row => !excludePath(row.Name)), elements, showUnchangedValues);
    }

    /// <summary>
    /// Determines whether an attribute has a row in the attribute table: every non-large attribute, and every large
    /// attribute with a compact display (see <see cref="AttributeChangeModel.HasCompactDisplay"/>).
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="attribute">The attribute change.</param>
    /// <returns><c>true</c> when the attribute has a table row; otherwise <c>false</c>.</returns>
    internal static bool IsTableAttribute(AttributeChangeModel attribute)
        => !attribute.IsLarge || attribute.HasCompactDisplay;

    /// <summary>
    /// Formats one scalar value for an attribute table cell, using the compact display for rows that also render in
    /// <c>Large values</c>.
    /// </summary>
    private static string FormatTableValue(
        AttributeChangeModel attribute,
        string? raw,
        string? providerName,
        string? resourceType,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
        => attribute.HasCompactDisplay
            ? MarkdownHelpers.FormatCompactTableValue(attribute.SourcePath, raw, providerName, resourceType, valueFormatterRegistry, iconProviderRegistry)
            : MarkdownHelpers.FormatAttributeValueTableWithRegistryResource(
                attribute.SourcePath, raw, providerName, resourceType, valueFormatterRegistry, iconProviderRegistry);
}
