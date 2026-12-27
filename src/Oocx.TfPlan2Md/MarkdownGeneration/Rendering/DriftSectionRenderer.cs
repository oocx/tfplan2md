using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders the "🌀 Drift Detected" H2 section.
/// Related features: docs/features/145-drift-rendering/specification.md and
/// docs/features/166-drift-noise-reduction/design.md (section 7).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "The section renderer composes every drift entry kind in the order the specification defines.")]
internal static class DriftSectionRenderer
{
    /// <summary>
    /// Renders the drift section as collapsed, grouped attribute transitions. The section is omitted when drift is empty.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="model">Report model.</param>
    /// <param name="identity">The identity services, or <c>null</c> for legacy drift text (feature 147).</param>
    internal static void Render(MarkdownWriter writer, ReportModel model, Identity.IdentityServices? identity = null)
    {
        var ids = identity is null ? DriftIdentityFormatter.None : new DriftIdentityFormatter(identity);
        if (!model.HasDrift)
        {
            return;
        }

        writer.Heading("🌀\u00A0Drift Detected", 2);
        writer.BlankLine();

        // Section order (docs/features/166-drift-noise-reduction/specification.md, In Scope §4): 🚩 attention entries,
        // today's entries, 🔁 matched groups, 📖 read-back groups, then the 🔕 note.
        foreach (var entry in model.AttentionDrift)
        {
            ClassifiedDriftRenderer.RenderAttention(writer, entry, ids);
        }

        // Ordered by resource type; within a type scalar groups come first, then collection entries by address.
        var resourceTypes = model.Drift.Select(group => group.ResourceType)
            .Concat(model.CollectionDrift.Select(entry => entry.ResourceType))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        foreach (var resourceType in resourceTypes)
        {
            foreach (var group in model.Drift.Where(candidate => string.Equals(candidate.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                RenderScalarDriftGroup(writer, group, ids);
            }

            foreach (var entry in model.CollectionDrift.Where(candidate => string.Equals(candidate.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                CollectionDriftRenderer.Render(writer, entry, ids);
            }
        }

        foreach (var group in model.MatchedDrift)
        {
            ClassifiedDriftRenderer.RenderMatched(writer, group, ids);
        }

        foreach (var group in model.ReadBackDrift)
        {
            RenderReadBackGroup(writer, group, ids);
        }

        if (model.IgnoredDrift is not null)
        {
            RenderIgnoredNote(writer, model.IgnoredDrift);
        }
    }

    /// <summary>
    /// Returns the noun in singular or plural form.
    /// </summary>
    /// <param name="count">The count the noun describes.</param>
    /// <param name="singular">The singular form.</param>
    /// <param name="plural">The plural form.</param>
    /// <returns>The form that fits <paramref name="count"/>.</returns>
    internal static string Plural(int count, string singular, string plural) => count == 1 ? singular : plural;

    /// <summary>
    /// Formats several values as comma-separated inline code.
    /// </summary>
    /// <param name="values">The raw values.</param>
    /// <returns>The joined inline code markup.</returns>
    internal static string FormatDriftCodeList(IEnumerable<string> values) => string.Join(", ", values.Select(FormatDriftCode));

    /// <summary>
    /// Renders one likely provider read-back group: every address with the value its attribute gained.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §2).
    /// </summary>
    private static void RenderReadBackGroup(MarkdownWriter writer, ReadBackDriftGroupModel group, DriftIdentityFormatter ids)
    {
        using var scope = writer.BeginIdentityScope();
        var count = group.Entries.Count;
        writer.DetailsOpen($"📖\u00A0{count} {EncodeDriftText(group.ResourceType)} {Plural(count, "resource", "resources")} — " +
            $"{FormatDriftCode(group.AttributePath)}: no value → set, likely provider read-back");
        writer.BlankLine();
        foreach (var entry in group.Entries)
        {
            writer.Paragraph($"- {FormatDriftCode(entry.Address)}: {ids.Value(entry.After, group.AttributePath, group.ResourceType)}".TrimEnd());
        }

        CloseEntry(writer);
    }

    /// <summary>
    /// Renders the collapsed note that keeps drift removed by ignore rules visible: one line per matching rule with
    /// its resource count and addresses. Rule sources and reasons are never shown.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Transparency note).
    /// </summary>
    private static void RenderIgnoredNote(MarkdownWriter writer, IgnoredDriftModel ignored)
    {
        writer.DetailsOpen($"🔕\u00A0{ignored.ResourceCount} {Plural(ignored.ResourceCount, "resource", "resources")} with ignored drift");
        writer.BlankLine();
        foreach (var rule in ignored.Rules)
        {
            var count = rule.Addresses.Count;
            writer.Paragraph($"- {FormatDriftCode(rule.Rule)} — {count} {Plural(count, "resource", "resources")}: {FormatDriftCodeList(rule.Addresses)}");
        }

        writer.BlankLine();
        writer.DetailsClose();
    }

    /// <summary>
    /// HTML-encodes drift text and keeps it on one line so it cannot split details markup.
    /// </summary>
    /// <param name="value">The raw text.</param>
    /// <returns>Encoded single-line text.</returns>
    internal static string EncodeDriftText(string value) => KeepOnOneLine(MarkdownHelpers.HtmlEncode(value));

    /// <summary>
    /// Formats drift text as inline code without allowing a Terraform value to split details markup across lines.
    /// </summary>
    /// <param name="value">The raw text.</param>
    /// <returns>Inline code markup on one line.</returns>
    internal static string FormatDriftCode(string? value) => KeepOnOneLine(MarkdownHelpers.FormatCodeSummary(value));

    /// <summary>
    /// Replaces line breaks so text cannot split details markup across lines.
    /// </summary>
    /// <param name="html">The encoded text.</param>
    /// <returns>The text on one line.</returns>
    internal static string KeepOnOneLine(string html) => html
        .Replace("\r\n", "<br/>", StringComparison.Ordinal)
        .Replace("\n", "<br/>", StringComparison.Ordinal)
        .Replace("\r", "<br/>", StringComparison.Ordinal);

    /// <summary>
    /// Renders one scalar drift group shared by one or more resources.
    /// </summary>
    private static void RenderScalarDriftGroup(MarkdownWriter writer, DriftGroupModel group, DriftIdentityFormatter ids)
    {
        using var scope = writer.BeginIdentityScope();
        var safeResourceType = EncodeDriftText(group.ResourceType);
        var summary = $"🌀\u00A0{group.Addresses.Count} {safeResourceType} resources — " +
            $"{FormatDriftCode(group.AttributePath)}: " +
            $"{ids.Value(group.Before, group.AttributePath, group.ResourceType)} → {ids.Value(group.After, group.AttributePath, group.ResourceType)}";
        writer.DetailsOpen(summary);
        writer.BlankLine();
        foreach (var address in group.Addresses)
        {
            writer.Paragraph($"- {FormatDriftCode(address)}");
        }

        CloseEntry(writer);
    }

    /// <summary>
    /// Ends a drift entry: a blank line, the identity legend anchor (feature 147) and the closing details tag, so the
    /// entry's legend sits inside the expanded entry.
    /// </summary>
    /// <param name="writer">The writer.</param>
    internal static void CloseEntry(MarkdownWriter writer)
    {
        writer.BlankLine();
        writer.IdentityLegendAnchor();
        writer.DetailsClose();
    }
}
