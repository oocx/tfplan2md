using System.Globalization;
using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the notes of a resource above its attribute table: import and forget notes, replacement reasons and the
/// upstream attributes a replaced or destroyed resource depends on.
/// </summary>
/// <remarks>
/// Related feature: docs/features/011 (replacement reasons), 057 (import and moved blocks), 660/138 (inline relevant
/// attributes), 102/106 (known after apply), docs/features/122-terraform-1-15-support (forget, actions).
/// </remarks>
internal static class ResourceNotes
{
    /// <summary>
    /// Writes the notes.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    internal static void Write(HtmlWriter html, ResourceChangeModel change)
    {
        WriteImport(html, change);
        if (change.Action == TerraformActions.Forget)
        {
            Note(html, $"{ActionIcons.Forget}\u00A0This resource will no longer be managed by Terraform, but will not be destroyed.");
        }

        if (change.HasWholeResourceUnknownAfterApply)
        {
            Note(html, "⏳\u00A0All values of this resource are known after apply.");
        }

        WriteReplacementReasons(html, change);
        WriteAnnotations(html, change);
    }

    /// <summary>
    /// Writes a note about lifecycle actions attached to the resource. Their details come with a later pre-release.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    internal static void WriteActions(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.Actions.Count > 0)
        {
            html.Start("section", "resource-actions");
            html.Element("p", $"🎬\u00A0Actions ({change.Actions.Count.ToString(CultureInfo.InvariantCulture)})");
            ActionInvocationView.WriteAll(html, change.Actions);
            html.End();
        }
    }

    /// <summary>
    /// Formats a Terraform replace path such as <c>["network_rule", 0, "name"]</c> as <c>network_rule[0].name</c>.
    /// </summary>
    /// <param name="path">The path segments.</param>
    /// <returns>The attribute path.</returns>
    internal static string FormatPath(IReadOnlyList<object> path)
    {
        var text = new StringBuilder();
        foreach (var segment in path)
        {
            var value = segment is JsonElement element ? element : default;
            if (segment is int or long || value.ValueKind == JsonValueKind.Number)
            {
                text.Append('[').Append(segment is JsonElement number ? number.GetRawText() : Convert.ToString(segment, CultureInfo.InvariantCulture)).Append(']');
                continue;
            }

            var name = value.ValueKind == JsonValueKind.String ? value.GetString() : Convert.ToString(segment, CultureInfo.InvariantCulture);
            text.Append(text.Length == 0 ? string.Empty : ".").Append(name);
        }

        return text.ToString();
    }

    /// <summary>
    /// Writes the import notes: the import ID or identity, an unknown target, and an empty prior state.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    private static void WriteImport(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.ImportId is not null)
        {
            html.Start("p", "note").Attribute("role", "note").Text("📥\u00A0Imported with ID ").Code(change.ImportId).End();
        }

        if (!string.IsNullOrEmpty(change.ImportIdentityDetails))
        {
            html.Start("p", "note").Attribute("role", "note").Text("📥\u00A0Imported by identity ").Code(change.ImportIdentityDetails.Replace("`", string.Empty, StringComparison.Ordinal)).End();
        }

        if (change.IsImportUnknown)
        {
            Note(html, "📥\u00A0The import target is unknown until apply.");
        }

        if (change.IsImportedWithEmptyPriorState)
        {
            Note(html, "📥\u00A0Prior state from import is empty; the values below show the full desired state.");
        }
    }

    /// <summary>
    /// Writes the attributes that force the replacement of the resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    private static void WriteReplacementReasons(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.ReplacePaths is not { Count: > 0 } paths)
        {
            return;
        }

        html.Start("p", "note").Attribute("role", "note").Text("♻️\u00A0Replacement forced by ");
        for (var index = 0; index < paths.Count; index++)
        {
            html.Text(index == 0 ? string.Empty : ", ").Code(FormatPath(paths[index]));
        }

        html.End();
    }

    /// <summary>
    /// Writes the upstream attributes that a replaced or destroyed resource reads.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    private static void WriteAnnotations(HtmlWriter html, ResourceChangeModel change)
    {
        foreach (var annotation in change.ForcedReplacementAnnotations)
        {
            html.Start("p", "note").Attribute("role", "note").Text("⚠️\u00A0Forced replacement — ").Code(annotation.LocalAttribute).Text(" reads ")
                .Code(annotation.UpstreamResource + "." + annotation.UpstreamAttributePath)
                .Text(annotation.IsChangingInThisPlan ? ", which is changing in this plan." : ".").End();
        }

        if (change.DependsOnAnnotations.Count == 0)
        {
            return;
        }

        html.Start("p", "note").Attribute("role", "note").Text(change.ForcedReplacementAnnotations.Count > 0 ? "🔗\u00A0Also depends on: " : "🔗\u00A0Depends on: ");
        for (var index = 0; index < change.DependsOnAnnotations.Count; index++)
        {
            var annotation = change.DependsOnAnnotations[index];
            html.Text(index == 0 ? string.Empty : ", ").Code(annotation.UpstreamResource + "." + annotation.UpstreamAttributePath);
            if (annotation.IsChangingInThisPlan)
            {
                html.Text(" (changing in this plan)");
            }
        }

        html.End();
    }

    /// <summary>
    /// Writes a note paragraph.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The note text.</param>
    private static void Note(HtmlWriter html, string text) => html.Start("p", "note").Attribute("role", "note").Text(text).End();
}
