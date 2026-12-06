using System;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders the "🌀 Drift Detected" H2 section.
/// Related features: docs/features/145-drift-rendering/specification.md and
/// docs/features/166-drift-noise-reduction/design.md (section 7).
/// </summary>
internal static class DriftSectionRenderer
{
    /// <summary>
    /// Renders the drift section as collapsed, grouped attribute transitions. The section is omitted when drift is empty.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="model">Report model.</param>
    internal static void Render(MarkdownWriter writer, ReportModel model)
    {
        if (model.Drift.Count == 0 && model.CollectionDrift.Count == 0)
        {
            return;
        }

        writer.Heading("🌀 Drift Detected", 2);
        writer.BlankLine();

        // Ordered by resource type; within a type scalar groups come first, then collection entries by address.
        var resourceTypes = model.Drift.Select(group => group.ResourceType)
            .Concat(model.CollectionDrift.Select(entry => entry.ResourceType))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        foreach (var resourceType in resourceTypes)
        {
            foreach (var group in model.Drift.Where(candidate => string.Equals(candidate.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                RenderScalarDriftGroup(writer, group);
            }

            foreach (var entry in model.CollectionDrift.Where(candidate => string.Equals(candidate.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                CollectionDriftRenderer.Render(writer, entry);
            }
        }
    }

    /// <summary>
    /// HTML-encodes drift text and keeps it on one line so it cannot split details markup.
    /// </summary>
    /// <param name="value">The raw text.</param>
    /// <returns>Encoded single-line text.</returns>
    internal static string EncodeDriftText(string value) => MarkdownHelpers.HtmlEncode(value)
        .Replace("\r\n", "<br/>", StringComparison.Ordinal)
        .Replace("\n", "<br/>", StringComparison.Ordinal)
        .Replace("\r", "<br/>", StringComparison.Ordinal);

    /// <summary>
    /// Formats drift text as inline code without allowing a Terraform value to split details markup across lines.
    /// </summary>
    /// <param name="value">The raw text.</param>
    /// <returns>Inline code markup on one line.</returns>
    internal static string FormatDriftCode(string? value) => MarkdownHelpers.FormatCodeSummary(value)
        .Replace("\r\n", "<br/>", StringComparison.Ordinal)
        .Replace("\n", "<br/>", StringComparison.Ordinal)
        .Replace("\r", "<br/>", StringComparison.Ordinal);

    /// <summary>
    /// Renders one scalar drift group shared by one or more resources.
    /// </summary>
    private static void RenderScalarDriftGroup(MarkdownWriter writer, DriftGroupModel group)
    {
        var safeResourceType = EncodeDriftText(group.ResourceType);
        var summary = $"🌀 {group.Addresses.Count} {safeResourceType} resources — " +
            $"{FormatDriftCode(group.AttributePath)}: " +
            $"{FormatDriftCode(group.Before)} → {FormatDriftCode(group.After)}";
        writer.DetailsOpen(summary);
        writer.BlankLine();
        foreach (var address in group.Addresses)
        {
            writer.Paragraph($"- {FormatDriftCode(address)}");
        }

        writer.BlankLine();
        writer.DetailsClose();
    }
}
