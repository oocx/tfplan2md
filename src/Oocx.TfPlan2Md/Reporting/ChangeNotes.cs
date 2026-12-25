using System.Globalization;
using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// A note about a resource change, without markup.
/// </summary>
/// <param name="Icon">The icon.</param>
/// <param name="Parts">The text, with values as code parts.</param>
/// <param name="IsWarning">Whether the reader must not miss the note.</param>
internal sealed record ChangeNote(string Icon, IReadOnlyList<DisplayPart> Parts, bool IsWarning = false);

/// <summary>
/// Explains what a change leaves behind and why Terraform replaces or destroys a resource. Both formats show these notes.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Parts 1 and 3) and
/// docs/features/011-replacement-reasons-and-summaries/specification.md.
/// </remarks>
internal static class ChangeNotes
{
    /// <summary>
    /// Returns the notes of a resource: what happens to the old object first, then the reasons.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The notes; empty for most changes.</returns>
    internal static IReadOnlyList<ChangeNote> For(ResourceChangeModel change)
    {
        var notes = new List<ChangeNote>();
        if (change.Action == TerraformActions.Forget)
        {
            notes.Add(Note(ActionIcons.Forget, "This resource will no longer be managed by Terraform, but will not be destroyed."));
        }
        else if (change.Action == TerraformActions.ReplaceKeep)
        {
            notes.Add(new ChangeNote(
                ActionIcons.Forget,
                [
                    DisplayPart.Plain("Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform ("),
                    DisplayPart.Code("destroy = false"),
                    DisplayPart.Plain(")."),
                ],
                IsWarning: true));
        }

        if (Reason(change) is { } reason)
        {
            notes.Add(reason);
        }

        var paths = (change.ReplacePaths ?? []).Select(FormatPath).Where(path => path.Length > 0).ToList();
        if (paths.Count > 0)
        {
            var parts = paths.SelectMany((path, index) => new[] { DisplayPart.Plain(index == 0 ? "Replacement forced by " : ", "), DisplayPart.Code(path) });
            notes.Add(new ChangeNote(ActionIcons.Replace, [.. parts]));
        }

        return notes;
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
    /// Explains Terraform's <c>action_reason</c>. The attributes that force a replacement are listed separately, because
    /// Terraform also names them for other reasons.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The reason, or <c>null</c> when there is none, or when it is not known: Terraform may add values.</returns>
    private static ChangeNote? Reason(ResourceChangeModel change) => change.Action switch
    {
        TerraformActions.Replace or TerraformActions.ReplaceKeep => change.ResourceChange?.ActionReason switch
        {
            "replace_because_tainted" => Note(ActionIcons.Replace, "Replaced because the resource is tainted"),
            "replace_by_request" => Note(ActionIcons.Replace, "Replaced on request (", "-replace", ")"),
            "replace_by_triggers" => Note(ActionIcons.Replace, "Replaced because of ", "replace_triggered_by"),
            _ => null,
        },
        TerraformActions.Delete => RemovalReason(change, ActionIcons.Delete, "Destroyed because "),

        // An object with destroy = false that leaves the configuration has the same reasons, but it is not destroyed.
        TerraformActions.Forget => RemovalReason(change, ActionIcons.Forget, "No longer managed because "),
        _ => null,
    };

    /// <summary>
    /// Explains why a resource leaves the state without a replacement.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="icon">The icon of the action.</param>
    /// <param name="start">The start of the sentence.</param>
    /// <returns>The reason, or <c>null</c>.</returns>
    private static ChangeNote? RemovalReason(ResourceChangeModel change, string icon, string start)
    {
        if (change.Deposed is not null)
        {
            return Note(icon, start + "it is left over from a replacement that failed partway");
        }

        var key = InstanceKey(change.ResourceChange?.Index);
        return change.ResourceChange?.ActionReason switch
        {
            "delete_because_no_resource_config" => Note(icon, start + "the resource is no longer in the configuration"),
            "delete_because_no_module" when string.IsNullOrEmpty(change.ModuleAddress) => Note(icon, start + "its module is no longer in the configuration"),
            "delete_because_no_module" => Note(icon, start, change.ModuleAddress, " is no longer in the configuration"),
            "delete_because_wrong_repetition" => Note(icon, start + "the resource now uses, or no longer uses, ", "count", " or ", "for_each"),
            "delete_because_count_index" when key is null => Note(icon, start + "its index is outside the range of ", "count"),
            "delete_because_count_index" => Note(icon, start + "index ", key, " is outside the range of ", "count"),
            "delete_because_each_key" when key is null => Note(icon, start + "its key is not in ", "for_each"),
            "delete_because_each_key" => Note(icon, start + "key ", key, " is not in ", "for_each"),
            "delete_because_no_move_target" => Note(icon, start + "it was moved to an address that is not in the configuration"),
            _ => null,
        };
    }

    /// <summary>
    /// Formats an instance key as in an address: <c>[2]</c> or <c>["blue"]</c>.
    /// </summary>
    /// <param name="index">The <c>index</c> of the plan.</param>
    /// <returns>The key, or <c>null</c> when the resource has none.</returns>
    private static string? InstanceKey(JsonElement? index) => index switch
    {
        { ValueKind: JsonValueKind.Number } number => $"[{number.GetRawText()}]",
        { ValueKind: JsonValueKind.String } text => $"[\"{text.GetString()!.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"]",
        _ => null,
    };

    /// <summary>
    /// Creates a note from texts and values that alternate, starting with a text.
    /// </summary>
    /// <param name="icon">The icon.</param>
    /// <param name="parts">The texts and values.</param>
    /// <returns>The note.</returns>
    private static ChangeNote Note(string icon, params string[] parts)
        => new(icon, [.. parts.Select((part, index) => index % 2 == 0 ? DisplayPart.Plain(part) : DisplayPart.Code(part))]);
}
