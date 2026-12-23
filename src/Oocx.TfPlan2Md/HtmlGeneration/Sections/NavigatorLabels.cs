using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Splits a resource address into the two texts of its navigator entry: the name, which leads, and the type.
/// </summary>
/// <remarks>
/// Most resources of a plan come from one provider, so its prefix (such as <c>azurerm_</c>) carries no information in a
/// list: the navigator leaves it out. Every other prefix stays, so two types never get the same label unless they are
/// equal. The full address is the entry's tooltip.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </remarks>
internal sealed class NavigatorLabels
{
    /// <summary>The type prefix that most resources of the report have, with its underscore; empty for none.</summary>
    private readonly string _commonPrefix;

    /// <summary>
    /// Initializes a new instance of the <see cref="NavigatorLabels"/> class.
    /// </summary>
    /// <param name="changes">All resources of the report, merged children included.</param>
    internal NavigatorLabels(IEnumerable<ResourceChangeModel> changes)
        => _commonPrefix = changes
            .Select(change => PrefixOf(change.Type))
            .Where(prefix => prefix.Length > 0)
            .GroupBy(prefix => prefix, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.Key)
            .FirstOrDefault() ?? string.Empty;

    /// <summary>
    /// Returns the name of a resource with its instance key and deposed mark, and its type with a mode such as
    /// <c>data.</c>, without the report's most common provider prefix.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The name, and the type; the type is empty when the address does not contain it.</returns>
    internal (string Name, string Type) Of(ResourceChangeModel change)
    {
        var address = change.ModuleRelativeHeadingScope;
        var marker = change.Type + ".";
        var start = address.IndexOf(marker, StringComparison.Ordinal);
        if (change.Type.Length == 0 || start < 0 || (start > 0 && address[start - 1] != '.'))
        {
            return (address, string.Empty);
        }

        var type = _commonPrefix.Length > 0 && change.Type.StartsWith(_commonPrefix, StringComparison.Ordinal)
            ? change.Type[_commonPrefix.Length..]
            : change.Type;
        return (address[(start + marker.Length)..], address[..start] + type);
    }

    /// <summary>
    /// Returns the part of a type up to its first underscore, which names the provider.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <returns>The prefix with its underscore, or an empty text when nothing would be left without it.</returns>
    private static string PrefixOf(string type)
    {
        var underscore = type.IndexOf('_', StringComparison.Ordinal);
        return underscore > 0 && underscore < type.Length - 1 ? type[..(underscore + 1)] : string.Empty;
    }
}
