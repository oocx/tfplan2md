using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the one-line summary of a resource: action, type, name, display name, resource group, location, refactoring
/// flags and the number of changed attributes.
/// </summary>
/// <remarks>
/// The details after the name are the provider's summary line, as the markdown report writes it, without the changed
/// attribute names (R7); without one, the facts come from the masked attribute rows, so a sensitive value is never
/// shown here.
/// Related feature: docs/features/011 and 024 (resource summaries), 038/057 (import, move, deposed).
/// </remarks>
internal static class ResourceSummaryLine
{
    /// <summary>The attributes that name a resource, in order of preference, like the markdown summary builder.</summary>
    private static readonly string[] NameAttributes = ["name", "display_name", "principal_name", "url"];

    /// <summary>
    /// Writes the summary line as a heading inside the <c>&lt;summary&gt;</c> element.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="headingLevel">The heading level.</param>
    /// <param name="details">
    /// The details the markdown summary line shows after the name, such as a role assignment's principal, role and scope;
    /// <c>null</c> to show the name, resource group and location of the attribute rows.
    /// </param>
    internal static void Write(HtmlWriter html, ResourceChangeModel change, int headingLevel, DisplayValue? details = null)
    {
        html.Start(HtmlWriterExtensions.HeadingName(headingLevel));
        html.Element("strong", ActionLabels.Label(change.Action)).Text(" ");
        html.Element("span", change.Type).Text(" ");
        html.Code(change.NameWithInstanceSuffix);
        if (!string.IsNullOrWhiteSpace(change.Deposed))
        {
            html.Text(" (deposed ").Code(change.Deposed).Text(")");
        }

        html.End();
        WriteDetails(html, change, details);
        WriteFlags(html, change);
        WriteChangedCount(html, change);

        if (change.CodeAnalysisFindings.Count > 0)
        {
            var worst = change.CodeAnalysisFindings.MaxBy(finding => finding.SeverityRank)!;
            var count = change.CodeAnalysisFindings.Count;
            var noun = count == 1 ? "finding" : "findings";
            html.Text(" ").Element("small", $"{worst.SeverityIcon}\u00A0{count.ToString(System.Globalization.CultureInfo.InvariantCulture)} {noun}");
        }
    }

    /// <summary>
    /// Writes what the summary line says after the resource's name.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="details">The provider's details, or <c>null</c> for the facts of the attribute rows.</param>
    /// <param name="separator">The text before the details.</param>
    /// <param name="element">The element around the details; it is not written without any.</param>
    internal static void WriteDetails(HtmlWriter html, ResourceChangeModel change, DisplayValue? details, string separator = " — ", string element = "span")
    {
        if (details is not null)
        {
            html.Start(element).Text(separator);
            ValueView.WriteParts(html, AddressNameView.InLine(details));
            html.End();
        }
        else
        {
            WriteFacts(html, change, separator, element);
        }
    }

    /// <summary>
    /// Writes the display name, resource group and location when the rows have them.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="separator">The text before the facts.</param>
    /// <param name="element">The element around the facts.</param>
    private static void WriteFacts(HtmlWriter html, ResourceChangeModel change, string separator, string element)
    {
        var displayName = change.SummaryDisplayIdentity ?? NameAttributes.Select(name => Value(change, name)).FirstOrDefault(value => value is not null);
        var resourceGroup = Value(change, "resource_group_name");
        var location = Value(change, "location");
        if (displayName is null && resourceGroup is null && location is null)
        {
            return;
        }

        html.Start(element).Text(separator);
        if (displayName is not null)
        {
            html.Code(displayName);
        }

        if (resourceGroup is not null)
        {
            html.Text(displayName is null ? string.Empty : " in ").Code(resourceGroup);
        }

        if (location is not null)
        {
            html.Text(" ").Code(location);
        }

        html.End();
    }

    /// <summary>
    /// Writes the import, move and forget flags.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    private static void WriteFlags(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.HasImport)
        {
            html.Text(" ").Element("small", change.IsImportAlreadyApplied ? "📥\u00A0Imported (already applied)" : "📥\u00A0Imported");
        }

        if (change.MovedFromAddress is not null)
        {
            html.Text(" ").Start("small").Text(change.IsMoveAlreadyApplied ? "🔀\u00A0Moved (already applied) from " : "🔀\u00A0Moved from ")
                .Code(change.MovedFromAddress).End();
        }
    }

    /// <summary>
    /// Writes the number of changed attributes of an update or replace.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    private static void WriteChangedCount(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.Action is not (TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep))
        {
            return;
        }

        var changed = change.AttributeChanges.Count(row => !row.IsUnchanged) + change.MergedInlineAttributeChanges.Count(row => !row.IsUnchanged);
        if (changed > 0)
        {
            html.Text(" ").Element("small", $"{changed.ToString(System.Globalization.CultureInfo.InvariantCulture)}\u00A0🔧 changed");
        }
    }

    /// <summary>
    /// Returns the shown value of a non-sensitive top-level attribute row.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="name">The attribute name.</param>
    /// <returns>The value, or <c>null</c> when the row is missing, sensitive, unknown or empty.</returns>
    private static string? Value(ResourceChangeModel change, string name)
    {
        var row = change.AttributeChanges.FirstOrDefault(row => string.Equals(row.Name, name, StringComparison.Ordinal));
        if (row is not { IsLarge: false })
        {
            return null;
        }

        var beforeSide = change.Action is TerraformActions.Delete or TerraformActions.Forget || row.After is null;
        var value = beforeSide ? row.Before : row.After;
        return string.IsNullOrWhiteSpace(value) || row.IsHidden(beforeSide) || value.StartsWith("(known after apply", StringComparison.Ordinal) ? null : value;
    }
}
