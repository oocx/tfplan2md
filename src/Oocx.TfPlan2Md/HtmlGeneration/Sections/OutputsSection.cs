using System.Text.Json;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes an outputs table: change, name, description, whether it is sensitive, and the value.
/// </summary>
/// <remarks>
/// A masked output always shows <c>(sensitive value)</c>, also when it is large; the masked check comes first so a
/// secret can never reach the large-value view (docs/issues/fix-sensitive-large-value-rendering) or a formatter.
/// Values are formatted by the attribute they refer to; the full ID behind a readable resource ID is in a popover.
/// Related feature: docs/features/097-terraform-outputs, docs/features/100 (outputs).
/// </remarks>
internal static class OutputsSection
{
    /// <summary>
    /// Writes the outputs, or nothing when there are none.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="outputs">The outputs.</param>
    /// <param name="headingLevel">The heading level.</param>
    internal static void Write(HtmlReportContext context, IReadOnlyList<OutputChangeModel> outputs, int headingLevel)
    {
        if (outputs.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        var headingId = context.Ids.Create("outputs", outputs[0].ModuleAddress.Length == 0 ? "root" : outputs[0].ModuleAddress);

        var module = outputs[0].ModuleAddress;

        // Module output sections sit under their module heading; their names say which module, so landmarks stay unique.
        html.Start("section", "outputs").Attribute("aria-label", module.Length == 0 ? "Outputs" : "Outputs of " + module);
        html.Heading(headingLevel, headingId, "📤\u00A0Outputs");
        html.Start("table", "stacked").Start("thead").Start("tr");
        foreach (var header in new[] { "Change", "Name", "Description", "Sensitive", "Value" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
        html.Start("tbody");
        context.Popovers.Begin(headingId);
        foreach (var output in outputs)
        {
            html.Start("tr").Attribute("data-action", output.Action);
            html.Element("td", ActionLabels.Label(output.Action));
            html.Start("th").Attribute("scope", "row").Code(output.Name).End();
            html.Element("td", output.Description ?? string.Empty);
            html.Element("td", output.IsSensitive ? "🔒\u00A0Yes" : "No");
            html.Start("td");
            WriteValue(context, output);
            html.End();
            html.End();
        }

        html.End().End();
        context.Popovers.End(html);
        html.End();
    }

    /// <summary>
    /// Writes the value cell of an output.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="output">The output.</param>
    private static void WriteValue(HtmlReportContext context, OutputChangeModel output)
    {
        var html = context.Writer;
        if (output.IsMasked)
        {
            html.Start("code").Attribute("data-kind", "sensitive").Text("(sensitive value)").End();
            return;
        }

        if (output.IsComputed)
        {
            ValueView.WriteUnknown(html, "(known after apply)", popovers: null);
            return;
        }

        var text = ValueText(output.Value);
        if (output.IsLargeOutputValue || text.Contains('\n', StringComparison.Ordinal))
        {
            html.Start("details", "large-value").Start("summary").Text("Value").End();
            html.Start("pre").Code(text).End();
            html.End();
            return;
        }

        ValueView.WriteValue(html, context.Values.FormatOutput(output, text), text, isSensitive: false, popovers: context.Popovers);
    }

    /// <summary>
    /// Returns the text of an output value: indented JSON for objects, arrays and JSON strings, the text otherwise.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    private static string ValueText(object? value)
    {
        if (value is JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.Object or JsonValueKind.Array => JsonText.Normalize(element.GetRawText()),
                JsonValueKind.String => JsonText.Normalize(element.GetString() ?? string.Empty),
                JsonValueKind.Null => "null",
                _ => element.GetRawText(),
            };
        }

        return JsonText.Normalize(value?.ToString() ?? string.Empty);
    }
}
