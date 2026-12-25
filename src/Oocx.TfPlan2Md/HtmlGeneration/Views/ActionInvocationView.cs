using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes a Terraform 1.15 action invocation: its address, type and provider, trigger properties, config values and
/// status, as the markdown report shows them.
/// </summary>
/// <remarks>Related feature: docs/features/130-terraform-1-15-support and docs/features/171-html-output/specification.md (§2.4).</remarks>
internal static class ActionInvocationView
{
    /// <summary>
    /// Writes the invocations as a list.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="actions">The invocations.</param>
    internal static void WriteAll(HtmlReportContext context, IReadOnlyList<ActionInvocationModel> actions)
    {
        var html = context.Writer;
        html.Start("ul", "actions");
        foreach (var action in actions)
        {
            html.Start("li").Attribute("data-deferred", action.IsDeferred ? "true" : "false");
            Write(context, action);
            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes one invocation.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="action">The invocation.</param>
    private static void Write(HtmlReportContext context, ActionInvocationModel action)
    {
        var html = context.Writer;
        var details = action.Details;
        if (details is null)
        {
            // The model builder sets the details for every invocation; a model built elsewhere may not have them.
            html.Element("p", "Action invocation without details.");
            return;
        }

        html.Start("p").Start("strong").Text(action.IsDeferred ? "⏳\u00A0" : string.Empty).Code(details.Address).End()
            .Text(" — " + details.Type + " (" + details.ProviderName + ")").End();
        if (action.IsDeferred)
        {
            html.Start("p", "note").Attribute("role", "note").Attribute("data-tone", "notice")
                .Text("⏳\u00A0Deferred — will run on a subsequent apply.").End();
        }

        WriteTable(html, "Property", details.Properties, row => html.Text(row.Name), row => WriteProperty(context, row));
        if (details.Config.Count > 0)
        {
            html.Element("p", "Config");
            WriteTable(html, "Key", details.Config, row => html.Code(row.Key), row => WriteConfigValue(html, row));
        }

        if (details.StatusJson is not null)
        {
            html.Element("p", "Status");
            html.Start("pre").Start("code").Text(details.StatusJson).End().End();
        }
    }

    /// <summary>
    /// Writes a two-column table.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="html">The writer.</param>
    /// <param name="firstHeader">The header of the first column.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="writeName">Writes the first cell.</param>
    /// <param name="writeValue">Writes the value cell.</param>
    private static void WriteTable<T>(HtmlWriter html, string firstHeader, IReadOnlyList<T> rows, Action<T> writeName, Action<T> writeValue)
    {
        if (rows.Count == 0)
        {
            return;
        }

        html.Start("table");
        html.Start("thead").Start("tr");
        html.Start("th").Attribute("scope", "col").Text(firstHeader).End();
        html.Start("th").Attribute("scope", "col").Text("Value").End();
        html.End().End();
        html.Start("tbody");
        foreach (var row in rows)
        {
            html.Start("tr");
            html.Start("th").Attribute("scope", "row");
            writeName(row);
            html.End();
            html.Start("td");
            writeValue(row);
            html.End();
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes a property value.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="row">The property.</param>
    private static void WriteProperty(HtmlReportContext context, ActionPropertyRow row)
    {
        var html = context.Writer;
        if (row.IsResource)
        {
            context.WriteResourceAddress(row.Value);
        }
        else if (row.IsCode)
        {
            html.Code(row.Value);
        }
        else
        {
            html.Text(row.Value);
        }
    }

    /// <summary>
    /// Writes a config value; a masked or unknown value shows its placeholder.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="row">The config value.</param>
    private static void WriteConfigValue(HtmlWriter html, ActionConfigRow row)
    {
        if (row.Kind == ActionConfigValueKind.Unknown)
        {
            ValueView.WriteUnknown(html, row.Value, popovers: null);
            return;
        }

        html.StartCode(row.Value);
        if (row.Kind != ActionConfigValueKind.Value)
        {
            html.Attribute("data-kind", row.Kind == ActionConfigValueKind.Sensitive ? "sensitive" : "unknown");
        }

        html.Text(row.Value).End();
    }
}
