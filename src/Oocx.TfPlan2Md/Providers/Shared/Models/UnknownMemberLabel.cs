using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.Shared.Models;

/// <summary>
/// The label of a member of a membership resource that Terraform only knows after apply and that has no attribute row.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3).
/// </summary>
internal static class UnknownMemberLabel
{
    /// <summary>
    /// Returns the label, with the reference of the configuration when there is one.
    /// </summary>
    /// <param name="child">The membership resource.</param>
    /// <param name="attribute">The member attribute.</param>
    /// <returns>The label, or <c>null</c> when the member is not unknown.</returns>
    internal static string? For(ResourceChangeModel child, string attribute)
    {
        if (child.ResourceChange?.Change.AfterUnknown is not JsonElement { ValueKind: JsonValueKind.Object } unknown
            || !unknown.TryGetProperty(attribute, out var member)
            || !IsUnknown(member))
        {
            return null;
        }

        var reference = child.ConfigurationReferences.TryGetValue(attribute, out var references)
            ? ReferenceSelector.SelectBestReference(references)
            : null;
        return string.IsNullOrWhiteSpace(reference) ? "(known after apply)" : $"(known after apply: {reference})";
    }

    /// <summary>
    /// Returns whether an <c>after_unknown</c> mark covers the value or any element of it.
    /// </summary>
    /// <param name="mark">The mark.</param>
    /// <returns><c>true</c> when something is unknown.</returns>
    internal static bool IsUnknown(JsonElement mark)
        => mark.ValueKind == JsonValueKind.True
           || (mark.ValueKind == JsonValueKind.Array && mark.EnumerateArray().Any(IsUnknown));
}
