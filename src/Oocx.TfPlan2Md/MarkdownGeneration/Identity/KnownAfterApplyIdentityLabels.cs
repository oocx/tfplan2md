using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Names a known-after-apply value by the plan resource it references: a label
/// <c>(known after apply: msgraph_resource.named_location[0].id)</c> becomes
/// <c>`📍 Corporate egress` (known after apply: id of `msgraph_resource.named_location[0]`)</c>.
/// </summary>
/// <remarks>
/// The reference comes from the label the model producers already write, so the model stays unchanged. A reference is
/// module-relative and resolves within the module of the resource being rendered. Dynamic references
/// (<c>each.*</c>, <c>count.*</c>, <c>local.*</c>, <c>var.*</c>, <c>data.*</c>), masked labels (prefixed with 🔒), a
/// referenced resource without a display identity and disabled resolution keep the label unchanged. The value has no
/// ID yet, so it adds no legend row. The property (<c>id of</c>) comes from the configuration references of the same
/// attribute; it is left out when they name no property or more than one.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Known-after-apply values).
/// </remarks>
internal static class KnownAfterApplyIdentityLabels
{
    private const string Prefix = "(known after apply: ";

    /// <summary>Reference roots that do not name a managed resource.</summary>
    private static readonly string[] DynamicRoots = ["each.", "count.", "local.", "var.", "data.", "path.", "terraform.", "self."];

    /// <summary>
    /// Formats a known-after-apply label with the referenced resource's identity.
    /// </summary>
    /// <param name="value">The cell value.</param>
    /// <param name="attributePath">The path of the attribute the cell shows.</param>
    /// <param name="identity">The identity services.</param>
    /// <returns>The display value, or <c>null</c> to keep the label.</returns>
    internal static DisplayValue? TryFormat(string? value, string? attributePath, IdentityServices identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!identity.IsActive
            || value?.StartsWith(Prefix, StringComparison.Ordinal) != true
            || !value.EndsWith(')'))
        {
            return null;
        }

        var reference = value[Prefix.Length..^1].Trim();
        if (reference.Length == 0 || Array.Exists(DynamicRoots, root => reference.StartsWith(root, StringComparison.Ordinal)))
        {
            return null;
        }

        var segments = Split(MostSpecificReference(reference, identity.ConfigurationReferences(identity.CurrentResourceAddress, attributePath)));
        var modulePrefix = ModulePrefix(identity.CurrentResourceAddress);
        for (var count = segments.Count; count >= 2; count--)
        {
            var address = string.Join('.', segments.Take(count));
            var qualified = address.StartsWith("module.", StringComparison.Ordinal) ? address : modulePrefix + address;
            if (identity.Resolver.PlanIndex.TryGetDisplayIdentity(qualified, out var resolved))
            {
                var shown = modulePrefix.Length > 0 && qualified.StartsWith(modulePrefix, StringComparison.Ordinal) ? qualified[modulePrefix.Length..] : qualified;
                var property = count < segments.Count ? $"{string.Join('.', segments.Skip(count))} of " : string.Empty;
                return new DisplayValue([
                    DisplayPart.ForName(IdentityServices.Label(resolved.Icon, resolved.Name), null),
                    DisplayPart.Plain($" {Prefix}{property}"),
                    DisplayPart.Code(shown),
                    DisplayPart.Plain(")"),
                ]);
            }
        }

        return null;
    }

    /// <summary>
    /// Extends the resource reference of a label to the property the attribute's expression uses
    /// (<c>msgraph_resource.named_location[0]</c> to <c>msgraph_resource.named_location[0].id</c>).
    /// </summary>
    /// <param name="reference">The reference of the label.</param>
    /// <param name="candidates">The configuration references of the attribute. Terraform lists a reference together
    /// with each of its prefixes.</param>
    /// <returns>The longest candidate, or <paramref name="reference"/> when the expression uses no property or several
    /// different ones, because the configuration does not say which one the value comes from.</returns>
    private static string MostSpecificReference(string reference, IReadOnlyList<string> candidates)
    {
        var properties = candidates.Where(candidate => candidate.StartsWith(reference + ".", StringComparison.Ordinal)).ToList();
        var longest = properties.MaxBy(candidate => candidate.Length);
        return longest is not null && properties.TrueForAll(candidate => candidate == longest || IsProperty(longest, candidate))
            ? longest
            : reference;
    }

    /// <summary>
    /// Checks whether a reference names something below another one.
    /// </summary>
    /// <param name="candidate">The longer reference.</param>
    /// <param name="parent">The shorter reference.</param>
    /// <returns><c>true</c> when <paramref name="candidate"/> continues <paramref name="parent"/> at a segment boundary.</returns>
    private static bool IsProperty(string candidate, string parent)
        => candidate.Length > parent.Length
            && candidate.StartsWith(parent, StringComparison.Ordinal)
            && candidate[parent.Length] is '.' or '[';

    /// <summary>
    /// Returns the module part of a resource address (for example <c>module.ca.</c>), or an empty string.
    /// </summary>
    /// <param name="address">The full resource address.</param>
    /// <returns>The module prefix including its trailing dot.</returns>
    internal static string ModulePrefix(string? address)
    {
        if (string.IsNullOrEmpty(address))
        {
            return string.Empty;
        }

        var segments = Split(address);
        var length = 0;
        while (length + 1 < segments.Count && string.Equals(segments[length], "module", StringComparison.Ordinal))
        {
            length += 2;
        }

        return length == 0 ? string.Empty : string.Join('.', segments.Take(length)) + ".";
    }

    /// <summary>
    /// Splits an address or reference at dots outside brackets and quotes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The segments.</returns>
    private static List<string> Split(string text)
    {
        var segments = new List<string>();
        var depth = 0;
        var inQuotes = false;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '"':
                    inQuotes = !inQuotes;
                    break;
                case '[' when !inQuotes:
                    depth++;
                    break;
                case ']' when !inQuotes:
                    depth--;
                    break;
                case '.' when !inQuotes && depth == 0:
                    segments.Add(text[start..i]);
                    start = i + 1;
                    break;
            }
        }

        segments.Add(text[start..]);
        return segments;
    }
}
