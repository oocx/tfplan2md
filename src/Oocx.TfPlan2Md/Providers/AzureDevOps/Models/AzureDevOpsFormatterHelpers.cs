using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Shared constants and helper methods used by both <c>VariableGroupFormatters</c>
/// and <c>BuildDefinitionFormatters</c>.
/// </summary>
internal static class AzureDevOpsFormatterHelpers
{
    /// <summary>Shared empty dictionary reused when a block has no uncolumned attributes.</summary>
    internal static readonly IReadOnlyDictionary<string, string> EmptyExtras = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Change label used for added items.</summary>
    internal const string AddedChange = "add";

    /// <summary>Change label used for removed items.</summary>
    internal const string RemovedChange = "remove";

    /// <summary>Change label used for unchanged items.</summary>
    internal const string UnchangedChange = "unchanged";

    /// <summary>Change label used for modified items.</summary>
    internal const string ModifiedChange = "update";

    /// <summary>
    /// Converts a nullable boolean to its string representation for display.
    /// Returns <c>"true"</c>, <c>"false"</c>, or <c>"-"</c> for <c>null</c>.
    /// </summary>
    /// <param name="value">Boolean value to convert.</param>
    /// <returns>"true", "false", or "-" for null.</returns>
    internal static string ConvertBoolToString(bool? value)
    {
        if (value == null)
        {
            return "-";
        }

        return value.Value ? "true" : "false";
    }

    /// <summary>
    /// Formats an optional string value, returning a dash when the value is null or empty.
    /// Uses <see cref="EscapeMarkdown"/> from <c>MarkdownHelpers</c> for the inline code span.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>Inline code span, or "-" when the value is absent.</returns>
    internal static string FormatOptionalString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }

        return $"`{EscapeMarkdown(value)}`";
    }

    /// <summary>
    /// Appends uncolumned attributes onto a single-state formatted table cell when present.
    /// </summary>
    /// <param name="baseCell">Existing cell display value.</param>
    /// <param name="extras">Optional uncolumned attributes dictionary.</param>
    /// <returns>Formatted cell value including any extra attributes.</returns>
    internal static string AppendExtrasSingle(string baseCell, IReadOnlyDictionary<string, string>? extras)
        => UncolumnedAttributeHelper.AppendSingle(baseCell, extras ?? EmptyExtras, wrapPlainBaseWithBackticks: false);

    /// <summary>
    /// Appends uncolumned attribute diffs onto an update table diff cell when present.
    /// </summary>
    /// <param name="baseDiffCell">Existing diff cell value.</param>
    /// <param name="beforeExtras">Before-state extra attributes.</param>
    /// <param name="afterExtras">After-state extra attributes.</param>
    /// <param name="format">Diff format for item list diffs.</param>
    /// <returns>Formatted diff cell including extra attribute diffs.</returns>
    internal static string AppendExtrasDiff(
        string baseDiffCell,
        IReadOnlyDictionary<string, string>? beforeExtras,
        IReadOnlyDictionary<string, string>? afterExtras,
        LargeValueFormat format)
        => UncolumnedAttributeHelper.AppendDiff(
            baseDiffCell,
            beforeExtras ?? EmptyExtras,
            afterExtras ?? EmptyExtras,
            format);

    /// <summary>
    /// Appends the uncolumned attribute diffs of a modified variable onto its diff cell, masking marked attributes so a
    /// change of a masked attribute still shows as a masked before line and a masked after line.
    /// </summary>
    /// <param name="baseDiffCell">Existing diff cell value.</param>
    /// <param name="beforeExtras">Raw before-state extra attributes.</param>
    /// <param name="afterExtras">Raw after-state extra attributes.</param>
    /// <param name="beforeMasked">The before variable's masked fields.</param>
    /// <param name="afterMasked">The after variable's masked fields.</param>
    /// <param name="format">Diff format for item list diffs.</param>
    /// <returns>Formatted diff cell including extra attribute diffs.</returns>
    internal static string AppendMaskedExtrasDiff(
        string baseDiffCell,
        IReadOnlyDictionary<string, string>? beforeExtras,
        IReadOnlyDictionary<string, string>? afterExtras,
        IReadOnlySet<string> beforeMasked,
        IReadOnlySet<string> afterMasked,
        LargeValueFormat format)
    {
        var (before, after) = VariableExtrasMasking.MaskExtrasDiff(beforeExtras, afterExtras, beforeMasked, afterMasked);
        return AppendExtrasDiff(baseDiffCell, before, after, format);
    }

    /// <summary>
    /// Compares two optional extra-attribute dictionaries for exact ordinal equality.
    /// </summary>
    /// <param name="before">Before extra attributes.</param>
    /// <param name="after">After extra attributes.</param>
    /// <returns><c>true</c> if equal; otherwise <c>false</c>.</returns>
    internal static bool ExtrasEqual(
        IReadOnlyDictionary<string, string>? before,
        IReadOnlyDictionary<string, string>? after)
        => UncolumnedAttributeHelper.DictionariesEqual(before ?? EmptyExtras, after ?? EmptyExtras);
}
