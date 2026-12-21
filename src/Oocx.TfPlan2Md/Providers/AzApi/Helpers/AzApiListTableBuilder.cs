using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Finds the lists of simple objects in a payload (<c>siteConfig.appSettings</c>, <c>securityRules</c>) that read best as
/// a table: one row per object, one column per property.
/// </summary>
/// <remarks>
/// A list becomes a table only when the table shows every attribute row of its objects (ADR-013) and fits the default
/// preview width. Any other list stays in the rows of the payload. Objects are matched by <c>name</c> where the report
/// matches them so (feature 158), otherwise by position, as the markdown array tables match them.
/// Related features: docs/features/034-azapi-attribute-grouping (array grouping), docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the masked state, the named elements and the element table (docs/features/171-html-output/).")]
internal static class AzApiListTableBuilder
{
    /// <summary>The fewest values a list needs for its own table, the threshold of the markdown grouping (feature 034).</summary>
    internal const int GroupThreshold = 3;

    /// <summary>The most property columns of a table.</summary>
    private const int MaxColumns = 7;

    /// <summary>The most characters a table row may need side by side: what the default preview (about 1000 px) shows.</summary>
    private const int MaxRowCharacters = 95;

    /// <summary>The deepest object nesting inside a list object that is flattened into columns.</summary>
    private const int MaxDepth = 4;

    /// <summary>The longest unchanged value that a table repeats in full as context.</summary>
    private const int ContextLength = 60;

    /// <summary>
    /// Builds the tables of a payload.
    /// </summary>
    /// <param name="change">The resource, with an object payload.</param>
    /// <param name="payload">The payload attribute.</param>
    /// <returns>The tables, in document order.</returns>
    internal static IReadOnlyList<AzApiPayloadTable> Build(ResourceChangeModel change, string payload)
    {
        ArgumentNullException.ThrowIfNull(change);
        var named = change.NamedElements
            .Where(element => element.ParentPath is null && AzApiAttributeOwnership.MatchesPathPrefix(element.ListPath, payload))
            .GroupBy(element => element.ListPath, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var paths = new List<string>();
        CollectLists(ElementTableBuilder.Navigate(change.MaskedAfterJson, payload), payload, paths);
        CollectLists(ElementTableBuilder.Navigate(change.MaskedBeforeJson, payload), payload, paths);

        var tables = new List<AzApiPayloadTable>();
        foreach (var path in paths.Distinct(StringComparer.Ordinal))
        {
            var byName = named.TryGetValue(path, out var elements);
            elements ??= ByPosition(change, path);
            if (elements.Count > 0 && Table(change, elements, byName) is { } table)
            {
                tables.Add(new AzApiPayloadTable(path, table, byName));
            }
        }

        return tables;
    }

    /// <summary>
    /// Collects the paths of the outermost lists of objects. A property name with a path character has no unambiguous
    /// path, so nothing below it becomes a table.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="path">Its path.</param>
    /// <param name="paths">The list paths found so far.</param>
    private static void CollectLists(JsonElement? node, string path, List<string> paths)
    {
        switch (node)
        {
            case { ValueKind: JsonValueKind.Object } obj:
                foreach (var property in obj.EnumerateObject().Where(property => IsPlainName(property.Name)))
                {
                    CollectLists(property.Value, path + "." + property.Name, paths);
                }

                break;
            case { ValueKind: JsonValueKind.Array } array when array.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object):
                paths.Add(path);
                break;
        }
    }

    /// <summary>
    /// Returns the objects of a list by position.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="path">The list path.</param>
    /// <returns>The objects; none when a side holds something other than a list.</returns>
    private static List<NamedElementModel> ByPosition(ResourceChangeModel change, string path)
    {
        var before = Count(ElementTableBuilder.Navigate(change.MaskedBeforeJson, path));
        var after = Count(ElementTableBuilder.Navigate(change.MaskedAfterJson, path));
        if (before < 0 || after < 0)
        {
            return [];
        }

        return Enumerable.Range(0, Math.Max(before, after)).Select(index =>
        {
            var position = "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
            return new NamedElementModel(path + position, path, path, position, null, index < before, index < after, index < before ? path + position : null, index < after ? path + position : null);
        }).ToList();

        static int Count(JsonElement? list) => list switch
        {
            null or { ValueKind: JsonValueKind.Null } => 0,
            { ValueKind: JsonValueKind.Array } array => array.GetArrayLength(),
            _ => -1,
        };
    }

    /// <summary>
    /// Builds the table of a list when its objects are simple, it has enough values, something in it changed, it shows
    /// every row of its objects and it fits.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="elements">The objects.</param>
    /// <param name="byName">Whether the objects are identified by their <c>name</c>, which is then the row header.</param>
    /// <returns>The table, or <c>null</c> to leave the list in the rows.</returns>
    private static ElementTable? Table(ResourceChangeModel change, List<NamedElementModel> elements, bool byName)
    {
        var rows = change.AttributeChanges.Where(row => elements.Exists(element => IsInside(row, element))).ToList();
        if (rows.Count == 0 || Attributes(change, elements) is not { } attributes)
        {
            return null;
        }

        // A value known only after apply is on neither side, only in its row.
        attributes.AddRange(rows.Select(row => RelativePath(row, elements)).Where(path => !attributes.Exists(attribute => ElementTableBuilder.BelongsTo(path, attribute))).Distinct(StringComparer.Ordinal));
        if (byName)
        {
            attributes.Remove(ElementTableBuilder.NameAttribute);
        }

        if (attributes.Count is 0 or > MaxColumns || !attributes.TrueForAll(IsColumn)
            || attributes.Exists(attribute => attributes.Exists(other => other.Length > attribute.Length && ElementTableBuilder.BelongsTo(other, attribute))))
        {
            return null;
        }

        var table = ElementTableBuilder.Build(change, elements, Columns(attributes), ReadValues, otherHeader: null, claimLarge: true);
        table = new ElementTable(table.Columns, table.Rows.Select(ShortenContext).ToList(), table.Claimed);

        // A cell links to one large value; a list with a large item beside others would lose the others.
        var hidesValues = table.Rows.SelectMany(row => row.Cells).SelectMany(cell => cell.Parts).Any(part => part.Large is not null && part.Rows.Count > 1);
        return !hidesValues && rows.TrueForAll(table.Claimed.Contains) && RowCharacters(table) <= MaxRowCharacters ? table : null;
    }

    /// <summary>
    /// Collects the property paths of the objects of a list from both sides of the masked state.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="elements">The objects.</param>
    /// <returns>The paths, or <c>null</c> when an object is not simple or the list has too few values for a table.</returns>
    private static List<string>? Attributes(ResourceChangeModel change, List<NamedElementModel> elements)
    {
        var attributes = new List<string>();
        var values = 0;
        foreach (var element in elements)
        {
            var after = element.ExistsAfter ? ElementTableBuilder.Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null;
            var before = element.ExistsBefore ? ElementTableBuilder.Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null;
            var found = new List<string>();
            if ((after is not null && !TryCollectAttributes(after.Value, string.Empty, found, depth: 0))
                || (before is not null && !TryCollectAttributes(before.Value, string.Empty, found, depth: 0)))
            {
                return null;
            }

            values += found.Distinct(StringComparer.Ordinal).Count();
            attributes.AddRange(found.Where(attribute => !attributes.Contains(attribute, StringComparer.Ordinal)));
        }

        return values < GroupThreshold ? null : attributes;
    }

    /// <summary>
    /// Collects the property paths of a list object: scalars and lists of scalars, those of nested objects by their dotted
    /// path. A nested <c>properties</c> object is common in Azure (<c>subnets[0].properties.addressPrefix</c>).
    /// </summary>
    /// <param name="node">The object.</param>
    /// <param name="prefix">Its path with a trailing dot, or empty.</param>
    /// <param name="attributes">The paths found so far.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <returns><c>false</c> when the object is not simple: it holds a list of objects, or a name with a path character.</returns>
    private static bool TryCollectAttributes(JsonElement node, string prefix, List<string> attributes, int depth)
    {
        if (node.ValueKind != JsonValueKind.Object || depth > MaxDepth)
        {
            return false;
        }

        foreach (var property in node.EnumerateObject())
        {
            var path = prefix + property.Name;
            if (!IsPlainName(property.Name)
                || (property.Value.ValueKind == JsonValueKind.Array && property.Value.EnumerateArray().Any(item => item.ValueKind is JsonValueKind.Object or JsonValueKind.Array)))
            {
                return false;
            }

            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                attributes.Add(path);
            }
            else if (!TryCollectAttributes(property.Value, path + ".", attributes, depth + 1))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the columns, named without the <c>properties.</c> prefix unless that makes two of them equal.
    /// </summary>
    /// <param name="attributes">The property paths.</param>
    /// <returns>The columns.</returns>
    private static List<ElementColumn> Columns(List<string> attributes)
    {
        var shortNames = attributes.ConvertAll(AzApiGrouping.RemovePropertiesPrefix);
        var ambiguous = shortNames.Distinct(StringComparer.Ordinal).Count() < shortNames.Count;
        return attributes.Select((attribute, index) => new ElementColumn(ambiguous ? attribute : shortNames[index], [attribute])).ToList();
    }

    /// <summary>
    /// Reads the values of a dotted property path from a list object of the masked state.
    /// </summary>
    /// <param name="element">The object, or <c>null</c>.</param>
    /// <param name="attribute">The property path.</param>
    /// <returns>The values.</returns>
    private static IReadOnlyList<string> ReadValues(JsonElement? element, string attribute)
    {
        var lastDot = attribute.AsSpan().LastIndexOf('.');
        return lastDot < 0
            ? ElementTableBuilder.ReadValues(element, attribute)
            : ElementTableBuilder.ReadValues(ElementTableBuilder.Navigate(element, attribute[..lastDot]), attribute[(lastDot + 1)..]);
    }

    /// <summary>
    /// Shortens the long unchanged values of a row: they are only context for the change beside them.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The row with shortened context.</returns>
    private static ElementRow ShortenContext(ElementRow row)
        => row with
        {
            Cells = row.Cells.Select(cell => cell with
            {
                Parts = cell.Parts.Select(part => part.Rows.Count > 0 || part.IsChanged ? part : part with { Before = Shorten(part.Before), After = Shorten(part.After) }).ToList(),
            }).ToList(),
        };

    /// <summary>
    /// Shortens values that would be large on their own.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>The values, each large one cut and ended with <c>…</c>.</returns>
    private static List<string> Shorten(IReadOnlyList<string> values)
        => values.Select(value =>
        {
            if (!AzApiJsonTextExpander.IsLarge(value))
            {
                return value;
            }

            var line = value.ReplaceLineEndings(" ");
            var info = new StringInfo(line);
            return info.LengthInTextElements <= ContextLength ? line : info.SubstringByTextElements(0, ContextLength) + "…";
        }).ToList();

    /// <summary>
    /// Estimates how many characters a row needs side by side: the widest word of each column. A resource ID counts as
    /// its name, which is what a table cell shows.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The number of characters.</returns>
    private static int RowCharacters(ElementTable table)
        => table.Rows.Max(row => row.Element.Name.Length)
            + table.Columns.Select((column, index) => Math.Max(
                column.Header.Length,
                table.Rows.SelectMany(row => row.Cells[index].Parts)
                    .SelectMany(part => part.Large is null ? part.Before.Concat(part.After) : ["large value,"])
                    .Select(Width)
                    .DefaultIfEmpty(0)
                    .Max()) + 2).Sum();

    /// <summary>
    /// Returns the characters of a value that stay on one line.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The length of its longest word; a word that may break counts with a readable width.</returns>
    private static int Width(string value)
    {
        const int breakable = 24;
        const int longWord = 48;
        const int iconWidth = 3;
        if (ElementTableBuilder.IsMasked(value))
        {
            return "(sensitive)".Length;
        }

        if (AzureScopeParser.IsAzureResourceId(value))
        {
            return value.Length - value.AsSpan().LastIndexOf('/') - 1 + iconWidth;
        }

        var longest = value.Length <= breakable ? value.Length : value.Split(' ').Max(word => word.Length);
        return longest > longWord ? breakable : longest;
    }

    /// <summary>
    /// Returns whether a property name can be part of a path as it is.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><c>true</c> when the name has no path character.</returns>
    private static bool IsPlainName(string name) => name.Length > 0 && !name.AsSpan().ContainsAny('.', '[', ']');

    /// <summary>
    /// Returns whether a property path can be a column: it names no element of a nested list or map.
    /// </summary>
    /// <param name="attribute">The property path.</param>
    /// <returns><c>true</c> for a column.</returns>
    private static bool IsColumn(string attribute) => attribute.Length > 0 && !attribute.Contains('[', StringComparison.Ordinal);

    /// <summary>
    /// Returns whether a row belongs to a list object.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="element">The object.</param>
    /// <returns><c>true</c> when the row is the object or lies in it.</returns>
    private static bool IsInside(AttributeChangeModel row, NamedElementModel element) => AzApiAttributeOwnership.MatchesPathPrefix(row.Name, element.Path);

    /// <summary>
    /// Returns the path of a row relative to its list object.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="elements">The objects.</param>
    /// <returns>The relative path; empty for the row of a whole object.</returns>
    private static string RelativePath(AttributeChangeModel row, List<NamedElementModel> elements)
        => row.Name[elements.Find(element => IsInside(row, element))!.Path.Length..].TrimStart('.');
}
