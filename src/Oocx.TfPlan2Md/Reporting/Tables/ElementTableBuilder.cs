using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// Builds an <see cref="ElementTable"/> from the named elements of a resource.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the named elements, the attribute rows and the masked state into one table (docs/features/171-html-output/architecture.md §3.4).")]
internal static class ElementTableBuilder
{
    /// <summary>The attribute that names an element, shown as the row header.</summary>
    internal const string NameAttribute = "name";

    /// <summary>The prefix of the text of a value known only after apply.</summary>
    private const string KnownAfterApplyPrefix = "(known after apply";

    /// <summary>
    /// Builds the table of the named elements of one list.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="listName">The list name relative to the parent element, for example <c>rule</c>.</param>
    /// <param name="parentPath">The keyed path of the enclosing element, or <c>null</c> for a list at the root.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="read">Reads the values of an attribute from an element object; <c>null</c> for <see cref="ElementState.ReadValues"/>.</param>
    /// <param name="otherHeader">The header of a last column with the element's other scalar attributes, or <c>null</c> for none.</param>
    /// <returns>The table, or <c>null</c> when the list has no named element.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the named elements, the attribute rows and the masked state into one table.")]
    internal static ElementTable? Build(
        ResourceChangeModel change,
        string listName,
        string? parentPath,
        IReadOnlyList<ElementColumn> columns,
        Func<JsonElement?, string, IReadOnlyList<string>>? read = null,
        string? otherHeader = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(columns);
        read ??= ElementState.ReadValues;
        var elements = change.NamedElements
            .Where(element => string.Equals(element.ListName, listName, StringComparison.Ordinal)
                && string.Equals(element.ParentPath, parentPath, StringComparison.Ordinal))
            .ToList();
        if (elements.Count == 0)
        {
            return null;
        }

        return Build(change, elements, columns, read, otherHeader);
    }

    /// <summary>
    /// Builds the table of the given elements.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="elements">The elements.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="read">Reads the values of an attribute from an element object.</param>
    /// <param name="otherHeader">The header of the column of other attributes, or <c>null</c> for none.</param>
    /// <param name="claimLarge">Whether the table claims large rows too: their cells link to the value (<see cref="ElementCellPart.Large"/>),
    /// and the view writes it below the table.</param>
    /// <returns>The table.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the named elements, the attribute rows and the masked state into one table.")]
    internal static ElementTable Build(
        ResourceChangeModel change,
        IReadOnlyList<NamedElementModel> elements,
        IReadOnlyList<ElementColumn> columns,
        Func<JsonElement?, string, IReadOnlyList<string>> read,
        string? otherHeader,
        bool claimLarge = false)
    {
        if (otherHeader is not null && OtherAttributes(change, elements, columns) is { Count: > 0 } other)
        {
            columns = [.. columns, new ElementColumn(otherHeader, other, Labelled: true)];
        }

        var claimed = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);
        var rows = new List<ElementRow>(elements.Count);
        foreach (var element in elements)
        {
            var elementRows = change.AttributeChanges.Concat(change.MergedInlineAttributeChanges)
                .Select(row => (Row: row, Relative: ElementRowPaths.RelativeTo(row, element)))
                .Where(item => item.Relative is not null && (claimLarge || !item.Row.IsLarge))
                .ToList();

            // The name is the row header.
            var nameRows = elementRows.Where(item => string.Equals(item.Relative, NameAttribute, StringComparison.Ordinal)).Select(item => item.Row).ToList();
            claimed.UnionWith(nameRows);
            var before = element.ExistsBefore ? ElementState.Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null;
            var after = element.ExistsAfter ? ElementState.Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null;
            var cells = new List<ElementCell>(columns.Count);
            foreach (var column in columns)
            {
                var parts = new List<ElementCellPart>(column.Attributes.Count);
                foreach (var attribute in column.Attributes)
                {
                    var owned = elementRows.Where(item => ElementRowPaths.BelongsTo(item.Relative!, attribute)).Select(item => item.Row).ToList();
                    claimed.UnionWith(owned);
                    var sensitive = !change.ShowSensitive
                        && ((element.ExistsBefore && ElementState.IsSensitiveAt(change.BeforeSensitive, element.BeforeSourcePath + "." + attribute))
                            || (element.ExistsAfter && ElementState.IsSensitiveAt(change.AfterSensitive, element.AfterSourcePath + "." + attribute)));
                    parts.Add(Part(attribute, read(before, attribute), read(after, attribute), owned, sensitive));
                }

                cells.Add(new ElementCell(column, parts));
            }

            var status = element switch
            {
                { ExistsBefore: false } => ElementRowChange.Added,
                { ExistsAfter: false } => ElementRowChange.Removed,
                _ when cells.Exists(cell => cell.IsChanged) || ElementRowPaths.HasChangedRow(change, element) => ElementRowChange.Changed,
                _ => ElementRowChange.Unchanged,
            };
            rows.Add(new ElementRow(element, status, cells, nameRows));
        }

        // Large rows of a claimed attribute stay generic; the cell still shows the value, so nothing is lost.
        var ordered = rows.OrderBy(row => row.Change).ToList();
        return new ElementTable(columns, ordered, claimed);
    }

    /// <summary>
    /// Builds the table of a list whose elements the model does not hold as named elements, such as the inline
    /// security rules of an NSG, which parent-child grouping takes: the elements are matched by their <c>name</c> in the
    /// masked state, as the markdown view matches them, and rows belong to an element by their name-keyed path
    /// (<c>security_rule["allow-https"].access</c>).
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="listName">The list at the root of the resource.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="otherHeader">The header of a last column with the element's other scalar attributes, or <c>null</c> for none.</param>
    /// <returns>The table, or <c>null</c> when the list is empty or two elements share a name.</returns>
    internal static ElementTable? BuildByName(ResourceChangeModel change, string listName, IReadOnlyList<ElementColumn> columns, string? otherHeader = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        var before = Names(ElementState.Navigate(change.MaskedBeforeJson, listName));
        var after = Names(ElementState.Navigate(change.MaskedAfterJson, listName));
        if ((before.Count == 0 && after.Count == 0) || before.ContainsValue(-1) || after.ContainsValue(-1))
        {
            return null;
        }

        var elements = after.Keys.Concat(before.Keys.Where(name => !after.ContainsKey(name)))
            .Select(name => new NamedElementModel(
                $"{listName}[\"{name}\"]",
                listName,
                listName,
                name,
                null,
                before.ContainsKey(name),
                after.ContainsKey(name),
                before.TryGetValue(name, out var b) ? $"{listName}[{b.ToString(System.Globalization.CultureInfo.InvariantCulture)}]" : null,
                after.TryGetValue(name, out var a) ? $"{listName}[{a.ToString(System.Globalization.CultureInfo.InvariantCulture)}]" : null))
            .ToList();
        return Build(change, elements, columns, ElementState.ReadValues, otherHeader);
    }

    /// <summary>
    /// Returns the part of one attribute. The known values come from the masked state; each value known only after apply
    /// keeps its own label from the model. A sensitive row masks both sides, as the generic row does, so a value that
    /// moved between positions cannot show from the side whose position is not marked.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="before">The values before the change.</param>
    /// <param name="after">The known values after the change.</param>
    /// <param name="owned">The claimed rows of the attribute.</param>
    /// <param name="sensitive">Whether Terraform marks the attribute sensitive at the element's position on either side.</param>
    /// <returns>The part.</returns>
    private static ElementCellPart Part(string attribute, IReadOnlyList<string> before, IReadOnlyList<string> after, List<AttributeChangeModel> owned, bool sensitive)
    {
        var unknown = owned.Select(row => row.After).OfType<string>()
            .Where(text => text.StartsWith(KnownAfterApplyPrefix, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var part = new ElementCellPart(attribute, before, after, unknown, owned) { Large = owned.Find(row => row.IsLarge) };
        return sensitive || owned.Exists(row => row.IsSensitive) ? part.Masked() : part;
    }

    /// <summary>
    /// Returns the attributes of the elements that no column shows, in name order: scalars, lists and nested blocks
    /// (an application rule's <c>http_headers</c>), each value in its short form (<see cref="ElementState.ObjectText"/>). The markdown
    /// views append them to the description cell.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="elements">The elements.</param>
    /// <param name="columns">The columns.</param>
    /// <returns>The attributes.</returns>
    private static List<string> OtherAttributes(ResourceChangeModel change, IReadOnlyList<NamedElementModel> elements, IReadOnlyList<ElementColumn> columns)
    {
        var shown = new HashSet<string>(columns.SelectMany(column => column.Attributes), StringComparer.Ordinal) { NameAttribute };
        var other = new HashSet<string>(StringComparer.Ordinal);
        var objects = elements.SelectMany(element => new[]
        {
            element.ExistsBefore ? ElementState.Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null,
            element.ExistsAfter ? ElementState.Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null,
        });
        foreach (var obj in objects.OfType<JsonElement>().Where(obj => obj.ValueKind == JsonValueKind.Object))
        {
            // An attribute that is null or empty on every element (an unset http_headers) adds no column.
            other.UnionWith(obj.EnumerateObject().Select(property => property.Name).Where(name => !shown.Contains(name) && ElementState.ReadValues(obj, name).Count > 0));
        }

        return other.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Returns the index of each element of a list by its <c>name</c>; a name used twice maps to <c>-1</c>.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <returns>The indexes by name.</returns>
    private static Dictionary<string, int> Names(JsonElement? list)
    {
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        if (list is not { ValueKind: JsonValueKind.Array } array)
        {
            return names;
        }

        var index = 0;
        foreach (var element in array.EnumerateArray())
        {
            if (ElementState.ReadValues(element, NameAttribute) is [var name])
            {
                names[name] = names.ContainsKey(name) ? -1 : index;
            }

            index++;
        }

        return names;
    }
}
