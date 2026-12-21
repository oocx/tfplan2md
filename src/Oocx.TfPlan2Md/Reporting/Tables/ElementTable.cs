using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// A column of an element table: a header and the element attributes whose values it shows, in order.
/// </summary>
/// <param name="Header">The column header.</param>
/// <param name="Attributes">The attributes of the element shown in the column.</param>
/// <param name="FormatAs">The attribute name whose formatting the values take, as in the markdown rule tables, or
/// <c>null</c> to format each value by its own attribute.</param>
/// <param name="Labelled">Whether each value is written with its attribute name, as in a column of other attributes.</param>
internal sealed record ElementColumn(string Header, IReadOnlyList<string> Attributes, string? FormatAs = null, bool Labelled = false);

/// <summary>
/// The change of one element (a rule) between the two states.
/// </summary>
internal enum ElementRowChange
{
    /// <summary>The element exists only after the change.</summary>
    Added,

    /// <summary>The element exists on both sides and differs.</summary>
    Changed,

    /// <summary>The element exists only before the change.</summary>
    Removed,

    /// <summary>The element exists on both sides and does not differ.</summary>
    Unchanged,
}

/// <summary>
/// The values of one attribute in a cell, read from the masked state.
/// </summary>
/// <param name="Attribute">The attribute, relative to the element.</param>
/// <param name="Before">The values before the change; empty when there are none.</param>
/// <param name="After">The values after the change; empty when there are none.</param>
/// <param name="Unknown">The model's texts of the values known only after apply, each with its reference.</param>
/// <param name="Rows">The attribute rows the part claims, whose annotations (findings, replacement) the view writes.</param>
internal sealed record ElementCellPart(string Attribute, IReadOnlyList<string> Before, IReadOnlyList<string> After, IReadOnlyList<string> Unknown, IReadOnlyList<AttributeChangeModel> Rows)
{
    /// <summary>Gets the claimed large row of the part, whose value the cell links to instead of showing it; or <c>null</c>.</summary>
    internal AttributeChangeModel? Large { get; init; }

    /// <summary>Gets a value indicating whether the two sides differ.</summary>
    internal bool IsChanged => Unknown.Count > 0 || !Before.SequenceEqual(After, StringComparer.Ordinal);

    /// <summary>
    /// Returns the part with each side that has values replaced by the sensitive placeholder; a masked value is never large.
    /// </summary>
    /// <returns>The masked part.</returns>
    internal ElementCellPart Masked() => this with { Before = Mask(Before), After = Mask(After), Large = null };

    /// <summary>
    /// Masks the values of one side.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>One placeholder, or no value.</returns>
    private static IReadOnlyList<string> Mask(IReadOnlyList<string> values) => values.Count > 0 ? [SensitiveValueTokens.Placeholder] : [];
}

/// <summary>
/// One cell of an element table.
/// </summary>
/// <param name="Column">The column.</param>
/// <param name="Parts">The values of each attribute of the column, in column order.</param>
internal sealed record ElementCell(ElementColumn Column, IReadOnlyList<ElementCellPart> Parts)
{
    /// <summary>Gets a value indicating whether any attribute of the cell changed.</summary>
    internal bool IsChanged => Parts.Any(part => part.IsChanged);
}

/// <summary>
/// One row of an element table: a named element of a list with its cells.
/// </summary>
/// <param name="Element">The named element.</param>
/// <param name="Change">The change of the element.</param>
/// <param name="Cells">The cells, in column order.</param>
/// <param name="NameRows">The name rows the row header claims.</param>
internal sealed record ElementRow(NamedElementModel Element, ElementRowChange Change, IReadOnlyList<ElementCell> Cells, IReadOnlyList<AttributeChangeModel> NameRows);

/// <summary>
/// A format-neutral table of the named elements of one list, such as the rules of a firewall rule collection: one row
/// per element, one column per attribute group, with the values of both sides read from the masked state.
/// </summary>
/// <remarks>
/// Completeness by construction (ADR-013): <see cref="Claimed"/> holds exactly the attribute rows whose values the
/// table shows in full. Large rows and rows of attributes that no column names are never claimed and stay in the
/// generic attribute table. Unchanged attributes of a changed element have no model row (unless
/// <c>--show-unchanged-values</c>), so their values come from the masked state, as in the markdown views.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.4 completeness).
/// </remarks>
internal sealed class ElementTable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ElementTable"/> class.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows: added, changed, removed, then unchanged elements.</param>
    /// <param name="claimed">The attribute rows the table shows in full.</param>
    internal ElementTable(IReadOnlyList<ElementColumn> columns, IReadOnlyList<ElementRow> rows, IReadOnlySet<AttributeChangeModel> claimed)
    {
        Columns = columns;
        Rows = rows;
        Claimed = claimed;
    }

    /// <summary>Gets the columns.</summary>
    internal IReadOnlyList<ElementColumn> Columns { get; }

    /// <summary>Gets every row, unchanged elements included.</summary>
    internal IReadOnlyList<ElementRow> Rows { get; }

    /// <summary>Gets the attribute rows the table shows in full.</summary>
    internal IReadOnlySet<AttributeChangeModel> Claimed { get; }

    /// <summary>
    /// Returns the rows to show: every row on create and destroy, the changed ones otherwise unless unchanged values
    /// are shown.
    /// </summary>
    /// <param name="includeUnchanged">Whether unchanged elements are shown.</param>
    /// <returns>The rows to show.</returns>
    internal IReadOnlyList<ElementRow> Visible(bool includeUnchanged)
        => includeUnchanged ? Rows : Rows.Where(row => row.Change != ElementRowChange.Unchanged).ToList();
}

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
    /// <param name="read">Reads the values of an attribute from an element object; <c>null</c> for <see cref="ReadValues"/>.</param>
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
        read ??= ReadValues;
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
                .Select(row => (Row: row, Relative: RelativeTo(row, element)))
                .Where(item => item.Relative is not null && (claimLarge || !item.Row.IsLarge))
                .ToList();

            // The name is the row header.
            var nameRows = elementRows.Where(item => string.Equals(item.Relative, NameAttribute, StringComparison.Ordinal)).Select(item => item.Row).ToList();
            claimed.UnionWith(nameRows);
            var before = element.ExistsBefore ? Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null;
            var after = element.ExistsAfter ? Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null;
            var cells = new List<ElementCell>(columns.Count);
            foreach (var column in columns)
            {
                var parts = new List<ElementCellPart>(column.Attributes.Count);
                foreach (var attribute in column.Attributes)
                {
                    var owned = elementRows.Where(item => BelongsTo(item.Relative!, attribute)).Select(item => item.Row).ToList();
                    claimed.UnionWith(owned);
                    var sensitive = !change.ShowSensitive
                        && ((element.ExistsBefore && IsSensitiveAt(change.BeforeSensitive, element.BeforeSourcePath + "." + attribute))
                            || (element.ExistsAfter && IsSensitiveAt(change.AfterSensitive, element.AfterSourcePath + "." + attribute)));
                    parts.Add(Part(attribute, read(before, attribute), read(after, attribute), owned, sensitive));
                }

                cells.Add(new ElementCell(column, parts));
            }

            var status = element switch
            {
                { ExistsBefore: false } => ElementRowChange.Added,
                { ExistsAfter: false } => ElementRowChange.Removed,
                _ when cells.Exists(cell => cell.IsChanged) || HasChangedRow(change, element) => ElementRowChange.Changed,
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
        var before = Names(Navigate(change.MaskedBeforeJson, listName));
        var after = Names(Navigate(change.MaskedAfterJson, listName));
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
        return Build(change, elements, columns, ReadValues, otherHeader);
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
    /// Reads the values of an attribute: each element of an array, or a scalar as one value. Objects and arrays inside
    /// an array are written as JSON. Empty strings are left out: providers write them for unset attributes, such as the
    /// singular prefix of an NSG rule that uses the plural list.
    /// </summary>
    /// <param name="element">The element object, or <c>null</c>.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The values; empty when the attribute is absent or null.</returns>
    internal static IReadOnlyList<string> ReadValues(JsonElement? element, string attribute)
    {
        if (element is not { ValueKind: JsonValueKind.Object } obj || !obj.TryGetProperty(attribute, out var value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray().Select(ItemText).Where(text => !string.IsNullOrEmpty(text)).OfType<string>().ToList();
        }

        return ItemText(value) is { Length: > 0 } scalar ? [scalar] : [];
    }

    /// <summary>
    /// Returns the text of one value of an attribute: a scalar as it is, a nested block in a short readable form.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or <c>null</c> for <c>null</c> and undefined values.</returns>
    private static string? ItemText(JsonElement value)
        => value.ValueKind == JsonValueKind.Object ? ObjectText(value) : Scalar(value);

    /// <summary>
    /// Returns a nested block in a short readable form: <c>X-Env = prod</c> for a block of only a name and a value
    /// (HTTP headers, settings), otherwise <c>{ key = value, … }</c> with its non-null attributes in plan order.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The text.</returns>
    internal static string ObjectText(JsonElement block)
    {
        var properties = block.EnumerateObject().Where(property => property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)).ToList();
        if (properties.Count == 2
            && properties.Find(property => property.Name == NameAttribute) is { Value.ValueKind: JsonValueKind.String } name
            && properties.Find(property => property.Name == "value") is { Name: "value" } pairValue
            && pairValue.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
        {
            return $"{name.Value.GetString()} = {Scalar(pairValue.Value)}";
        }

        return "{ " + string.Join(", ", properties.Select(property => $"{property.Name} = {Scalar(property.Value)}")) + " }";
    }

    /// <summary>
    /// Returns the text of a scalar JSON value, or the JSON text of an object or array.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or <c>null</c> for <c>null</c> and undefined values.</returns>
    internal static string? Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
        _ => null,
    };

    /// <summary>
    /// Returns whether a value read from the masked state is masked.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for a sensitive-value token or placeholder.</returns>
    internal static bool IsMasked(string value)
        => SensitiveValueTokens.IsToken(value) || string.Equals(value, SensitiveValueTokens.Placeholder, StringComparison.Ordinal);

    /// <summary>
    /// Returns whether a sensitivity tree marks a value sensitive: the value itself, any part of it, or a block that
    /// holds it.
    /// </summary>
    /// <param name="tree">The <c>before_sensitive</c> or <c>after_sensitive</c> tree.</param>
    /// <param name="path">The indexed path of the value, such as <c>network_rule_collection[0].rule[1].description</c>.</param>
    /// <returns><c>true</c> when the value is sensitive.</returns>
    internal static bool IsSensitiveAt(object? tree, string path)
    {
        if (tree is not JsonElement current)
        {
            return false;
        }

        foreach (var step in path.Split(['.', '[', ']'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            var next = current.ValueKind switch
            {
                JsonValueKind.Object when current.TryGetProperty(step, out var property) => property,
                JsonValueKind.Array when int.TryParse(step, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                    && index < current.GetArrayLength() => current[index],
                _ => (JsonElement?)null,
            };
            if (next is not { } found)
            {
                return false;
            }

            current = found;
        }

        return ContainsTrue(current);
    }

    /// <summary>
    /// Returns whether a sensitivity subtree marks anything sensitive.
    /// </summary>
    /// <param name="node">The subtree.</param>
    /// <returns><c>true</c> when the subtree holds <c>true</c>.</returns>
    private static bool ContainsTrue(JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Array => node.EnumerateArray().Any(ContainsTrue),
        JsonValueKind.Object => node.EnumerateObject().Any(property => ContainsTrue(property.Value)),
        _ => false,
    };

    /// <summary>
    /// Returns the JSON value at an indexed path such as <c>network_rule_collection[0].rule[1]</c>.
    /// </summary>
    /// <param name="root">The state object.</param>
    /// <param name="path">The path, or <c>null</c>.</param>
    /// <returns>The value, or <c>null</c> when the path does not resolve.</returns>
    internal static JsonElement? Navigate(object? root, string? path)
    {
        if (root is not JsonElement current || string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (var segment in path.Split('.'))
        {
            var bracket = segment.IndexOf('[', StringComparison.Ordinal);
            var name = bracket < 0 ? segment : segment[..bracket];
            if (name.Length > 0 && (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current)))
            {
                return null;
            }

            if (bracket >= 0 && !TryIndex(segment[bracket..], ref current))
            {
                return null;
            }
        }

        return current;
    }

    /// <summary>
    /// Applies the indexes of a path segment such as <c>[0][1]</c>.
    /// </summary>
    /// <param name="indexes">The indexes.</param>
    /// <param name="current">The value, replaced by the indexed element.</param>
    /// <returns><c>false</c> when an index is not valid.</returns>
    private static bool TryIndex(string indexes, ref JsonElement current)
    {
        foreach (var text in indexes.Split(['[', ']'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind != JsonValueKind.Array
                || !int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                || index >= current.GetArrayLength())
            {
                return false;
            }

            current = current[index];
        }

        return true;
    }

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
    /// Returns the attributes of the elements that no column shows, in name order: scalars, lists and nested blocks
    /// (an application rule's <c>http_headers</c>), each value in its short form (<see cref="ObjectText"/>). The markdown
    /// views append them to the description cell.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="elements">The elements.</param>
    /// <param name="columns">The columns.</param>
    /// <returns>The attributes.</returns>
    private static List<string> OtherAttributes(ResourceChangeModel change, IReadOnlyList<NamedElementModel> elements, IReadOnlyList<ElementColumn> columns)
    {
        var shown = new HashSet<string>(columns.SelectMany(column => column.Attributes), StringComparer.Ordinal) { NameAttribute };
        var other = new SortedSet<string>(StringComparer.Ordinal);
        var objects = elements.SelectMany(element => new[]
        {
            element.ExistsBefore ? Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null,
            element.ExistsAfter ? Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null,
        });
        foreach (var obj in objects.OfType<JsonElement>().Where(obj => obj.ValueKind == JsonValueKind.Object))
        {
            // An attribute that is null or empty on every element (an unset http_headers) adds no column.
            other.UnionWith(obj.EnumerateObject().Select(property => property.Name).Where(name => !shown.Contains(name) && ReadValues(obj, name).Count > 0));
        }

        return [.. other];
    }

    /// <summary>
    /// Returns a row's path relative to an element: by the row's element, or by the element's name-keyed path.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="element">The element.</param>
    /// <returns>The relative path, or <c>null</c> when the row is not the element's.</returns>
    private static string? RelativeTo(AttributeChangeModel row, NamedElementModel element)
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
    private static bool IsInside(string path, string elementPath)
        => path.Length > elementPath.Length + 1 && path.StartsWith(elementPath, StringComparison.Ordinal) && path[elementPath.Length] == '.';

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
            if (ReadValues(element, NameAttribute) is [var name])
            {
                names[name] = names.ContainsKey(name) ? -1 : index;
            }

            index++;
        }

        return names;
    }

    /// <summary>
    /// Returns whether a row of the element or of an element inside it changed.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="element">The element.</param>
    /// <returns><c>true</c> when such a row changed.</returns>
    private static bool HasChangedRow(ResourceChangeModel change, NamedElementModel element)
        => change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Any(row => !row.IsUnchanged
            && ((row.ElementPath ?? row.Name) is { } path)
            && (string.Equals(path, element.Path, StringComparison.Ordinal) || path.StartsWith(element.Path, StringComparison.Ordinal)));
}
