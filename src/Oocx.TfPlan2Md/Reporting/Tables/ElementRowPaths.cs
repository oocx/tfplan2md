using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// Decides which attribute rows belong to a named element and to an attribute of it.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.4 completeness).
/// </remarks>
internal static class ElementRowPaths
{
    /// <summary>
    /// Returns whether a row path relative to the element belongs to an attribute: the attribute itself or a path
    /// below it, such as <c>protocols[0].port</c> for <c>protocols</c>.
    /// </summary>
    /// <param name="relativeName">The row path relative to the element.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns><c>true</c> when the row belongs to the attribute.</returns>
    internal static bool BelongsTo(string relativeName, string attribute)
        => string.Equals(relativeName, attribute, StringComparison.Ordinal)
        || (relativeName.Length > attribute.Length
            && relativeName.StartsWith(attribute, StringComparison.Ordinal)
            && relativeName[attribute.Length] is '[' or '.');

    /// <summary>
    /// Returns a row's path relative to an element: by the row's element, or by the element's name-keyed path.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="element">The element.</param>
    /// <returns>The relative path, or <c>null</c> when the row is not the element's.</returns>
    internal static string? RelativeTo(AttributeChangeModel row, NamedElementModel element)
    {
        if (string.Equals(row.ElementPath, element.Path, StringComparison.Ordinal))
        {
            return row.RelativeName;
        }

        // A row of a block nested in the element (an application rule's http_headers["X-Env"]) belongs to the
        // attribute of that block, so its cell shows it.
        if (row.ElementPath is { } path && IsInside(path, element.Path))
        {
            return path[(element.Path.Length + 1)..] + "." + row.RelativeName;
        }

        return row.ElementPath is null && IsInside(row.Name, element.Path)
            ? row.Name[(element.Path.Length + 1)..]
            : null;
    }

    /// <summary>
    /// Returns whether a path lies inside an element: it starts with the element's path and a dot.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="elementPath">The element's keyed path.</param>
    /// <returns><c>true</c> when the path is inside the element.</returns>
    internal static bool IsInside(string path, string elementPath)
        => path.Length > elementPath.Length + 1 && path.StartsWith(elementPath, StringComparison.Ordinal) && path[elementPath.Length] == '.';

    /// <summary>
    /// Returns whether a row of the element or of an element inside it changed.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="element">The element.</param>
    /// <returns><c>true</c> when such a row changed.</returns>
    internal static bool HasChangedRow(ResourceChangeModel change, NamedElementModel element)
        => change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Any(row => !row.IsUnchanged
            && ((row.ElementPath ?? row.Name) is { } path)
            && (string.Equals(path, element.Path, StringComparison.Ordinal) || path.StartsWith(element.Path, StringComparison.Ordinal)));
}
