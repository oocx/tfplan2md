using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Generic renderer for a single Terraform 1.14+ action invocation. Stays
/// provider-agnostic by deferring all action-specific knowledge to the JSON
/// payload (see AC-3 and the architecture rule in
/// <c>Architecture_NoProviderSpecificActionRenderer_Exists</c>).
/// Renders: bold address paragraph + horizontal rule, optional deferred
/// callout, properties table, config values block (sensitivity-aware), and an
/// optional status/diagnostics JSON block.
/// Related feature: docs/features/122-terraform-1-15-support/adr-003-inline-action-rendering.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Renderer composes multiple model/helper abstractions by design.")]
internal static class ActionInvocationSectionRenderer
{
    /// <summary>
    /// Renders one action invocation to markdown.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="model">Action invocation model.</param>
    /// <param name="context">Render context (for sensitivity policy).</param>
    public static void Render(MarkdownWriter writer, ActionInvocationModel model, IRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(context);

        var inv = model.Invocation;
        var prefix = model.IsDeferred ? "⏳\u00A0" : string.Empty;
        writer.Paragraph(
            $"**{prefix}{MarkdownHelpers.EscapeMarkdown(inv.Address)}** — {MarkdownHelpers.EscapeMarkdown(inv.Type)} ({MarkdownHelpers.EscapeMarkdown(inv.ProviderName)})");
        writer.BlankLine();

        if (model.IsDeferred)
        {
            writer.Paragraph("> ⏳\u00A0**Deferred** — will run on a subsequent apply.");
            writer.BlankLine();
        }

        var details = model.Details ?? ActionInvocationDetailsFactory.Build(inv, model.IsDeferred, context.ShowSensitive);
        RenderPropertiesTable(writer, details);
        RenderConfigValues(writer, details);
        RenderStatusAndDiagnostics(writer, details);

        writer.Paragraph("---");
        writer.BlankLine();
    }

    /// <summary>
    /// Renders the trigger and deferral properties.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="details">The invocation details.</param>
    private static void RenderPropertiesTable(MarkdownWriter writer, ActionInvocationDetails details)
    {
        writer.Raw("| Property | Value |\n");
        writer.Raw("| -------- | ----- |\n");
        foreach (var row in details.Properties)
        {
            var value = MarkdownHelpers.EscapeMarkdownTableCell(row.Value);
            writer.TableRow([row.Name, row.IsCode ? MarkdownWriter.InlineCode(value) : value]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders the config values; masked and unknown values show their placeholders.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="details">The invocation details.</param>
    private static void RenderConfigValues(MarkdownWriter writer, ActionInvocationDetails details)
    {
        if (details.Config.Count == 0)
        {
            return;
        }

        writer.Paragraph("**Config**");
        writer.BlankLine();
        writer.Raw("| Key | Value |\n");
        writer.Raw("| --- | ----- |\n");
        foreach (var row in details.Config)
        {
            var display = row.Kind == ActionConfigValueKind.Value ? MarkdownHelpers.EscapeMarkdownTableCell(row.Value) : row.Value;
            writer.TableRow([MarkdownWriter.InlineCode(MarkdownHelpers.EscapeMarkdownTableCell(row.Key)), display]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders the status and diagnostics JSON.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="details">The invocation details.</param>
    private static void RenderStatusAndDiagnostics(MarkdownWriter writer, ActionInvocationDetails details)
    {
        if (details.StatusJson is null)
        {
            return;
        }

        writer.Paragraph("**Status**");
        writer.BlankLine();
        writer.Code(details.StatusJson, "json");
        writer.BlankLine();
    }
}
