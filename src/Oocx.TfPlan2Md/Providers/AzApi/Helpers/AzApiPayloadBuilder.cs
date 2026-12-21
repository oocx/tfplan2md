using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers.Models;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Arranges the attribute rows of an AzAPI payload for review (<see cref="AzApiPayload"/>).
/// </summary>
/// <remarks>
/// The paths lose their <c>body.</c> and <c>properties.</c> prefixes, lists of simple objects become tables, and three or
/// more rows that share a path form a group (<see cref="AzApiGrouping"/>, the rule of the markdown report).
/// Related features: docs/features/028-azapi-resource-template, 034-azapi-attribute-grouping,
/// docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the attribute rows, list tables and grouping (docs/features/171-html-output/).")]
internal static class AzApiPayloadBuilder
{
    /// <summary>The prefix that nearly every Azure resource property has.</summary>
    private const string PropertiesPrefix = "properties.";

    /// <summary>
    /// Builds a payload.
    /// </summary>
    /// <param name="change">The resource, with its JSON text payloads expanded (<see cref="AzApiJsonTextExpander"/>).</param>
    /// <param name="original">The resource as the report holds it, whose rows are claimed.</param>
    /// <param name="attribute">The payload attribute.</param>
    /// <param name="allowTables">Whether lists may become tables and list objects are named in paths; not for a payload whose
    /// values are always hidden: a table also shows unchanged values, and the name of an object is one of its values.</param>
    /// <param name="shownElsewhere">Paths below the payload that another section shows, or <c>null</c>.</param>
    /// <returns>The payload.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Combines the attribute rows, list tables and grouping (docs/features/171-html-output/).")]
    internal static AzApiPayload Build(ResourceChangeModel change, ResourceChangeModel original, string attribute, bool allowTables = true, IReadOnlySet<string>? shownElsewhere = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(original);
        var claimed = original.AttributeChanges.Where(row => AzApiAttributeOwnership.MatchesPathPrefix(row.Name, attribute)).ToList();
        var rows = change.AttributeChanges.Where(row => AzApiAttributeOwnership.MatchesPathPrefix(row.Name, attribute)
            && shownElsewhere?.Contains(Relative(row.Name, attribute)) != true).ToList();
        var tables = allowTables ? AzApiListTableBuilder.Build(change, attribute) : [];
        var inTables = tables.SelectMany(table => table.Table.Claimed).ToHashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);
        var rest = rows.Where(row => !inTables.Contains(row) && !(allowTables && IsNameShownInPath(change, row, rows))).ToList();
        var stripPrefix = CanStripPropertiesPrefix(rows.Select(row => Relative(PathOf(row), attribute)));

        return new AzApiPayload(
            change,
            attribute,
            Group(rest.ConvertAll(row => new AzApiPayloadRow(ShortPath(PathOf(row), attribute, stripPrefix), row))),
            tables.Select(table => table with { Path = ShortPath(table.Path, attribute, stripPrefix) }).ToList(),
            claimed,
            rows.Where(row => row.IsLarge).ToList(),
            State(change, attribute, rows.Count > 0));

        string PathOf(AttributeChangeModel row) => allowTables ? row.Name : row.SourcePath;
    }

    /// <summary>
    /// Returns a path without the payload attribute and, where allowed, without <c>properties.</c>.
    /// </summary>
    /// <param name="name">The attribute path.</param>
    /// <param name="attribute">The payload attribute.</param>
    /// <param name="stripPrefix">Whether <c>properties.</c> is left out.</param>
    /// <returns>The path to show.</returns>
    private static string ShortPath(string name, string attribute, bool stripPrefix)
    {
        var relative = Relative(name, attribute);
        return stripPrefix ? AzApiGrouping.RemovePropertiesPrefix(relative) : relative;
    }

    /// <summary>
    /// Returns a path relative to the payload; the payload's own row keeps its name.
    /// </summary>
    /// <param name="name">The attribute path.</param>
    /// <param name="attribute">The payload attribute.</param>
    /// <returns>The relative path.</returns>
    private static string Relative(string name, string attribute)
        => name.Length > attribute.Length + 1 && name[attribute.Length] == '.' ? name[(attribute.Length + 1)..] : name;

    /// <summary>
    /// Returns whether <c>properties.</c> can be left out: no other path of the payload would then read the same
    /// (<c>sku.name</c> and <c>properties.sku.name</c>).
    /// </summary>
    /// <param name="paths">The relative paths.</param>
    /// <returns><c>true</c> when the short paths are unique.</returns>
    private static bool CanStripPropertiesPrefix(IEnumerable<string> paths)
    {
        var all = paths.ToHashSet(StringComparer.Ordinal);
        return !all.Any(path => path.StartsWith(PropertiesPrefix, StringComparison.Ordinal) && all.Contains(path[PropertiesPrefix.Length..]));
    }

    /// <summary>
    /// Returns whether a row only repeats the name that the paths of its list object's other rows hold
    /// (<c>metadata["STACK"].name</c>). A row with a finding or a replacement marker stays.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="row">The row.</param>
    /// <param name="rows">The payload's rows.</param>
    /// <returns><c>true</c> to leave the row out.</returns>
    private static bool IsNameShownInPath(ResourceChangeModel change, AttributeChangeModel row, List<AttributeChangeModel> rows)
        => row.ElementPath is not null
            && string.Equals(row.RelativeName, ElementTableBuilder.NameAttribute, StringComparison.Ordinal)
            && change.ReplacePaths is not { Count: > 0 }
            && !change.CodeAnalysisFindings.Any(finding => string.Equals(finding.AttributePath, row.SourcePath, StringComparison.Ordinal))
            && rows.Exists(other => !ReferenceEquals(other, row) && other.Name.StartsWith(row.ElementPath + ".", StringComparison.Ordinal));

    /// <summary>
    /// Groups rows by the object of a list they belong to, then by shared path. Fewer than three rows with the same path
    /// stay with the other rows, which keep their whole path.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The groups, the rows without a shared path first.</returns>
    private static List<AzApiPayloadGroup> Group(List<AzApiPayloadRow> rows)
    {
        var groups = new List<(int First, string Path, List<AzApiPayloadRow> Rows)>();
        var items = rows.Select((row, index) => (Row: row, Index: index, Item: ListItemPath(row.Path)))
            .Where(item => item.Item is not null)
            .GroupBy(item => item.Item!, StringComparer.Ordinal)
            .Where(group => group.Count() >= AzApiListTableBuilder.GroupThreshold)
            .ToList();
        var grouped = items.SelectMany(group => group.Select(item => item.Index)).ToHashSet();
        groups.AddRange(items.Select(group => (group.First().Index, group.Key, group.Select(item => item.Row).ToList())));

        var others = rows.Select((row, index) => (Row: row, Index: index)).Where(item => !grouped.Contains(item.Index)).ToList();
        foreach (var group in AzApiGrouping.IdentifyGroups(others.ConvertAll(item => new AzApiBodyProperty(WithoutKeys(item.Row.Path), null, IsLarge: false))))
        {
            // A property name with a dot makes the prefix differ from the paths; its rows keep their whole path.
            var members = group.MemberIndexes.Select(index => others[index]).Where(item => BelowStart(item.Row.Path, group.Prefix) > 0).ToList();
            if (members.Count >= AzApiListTableBuilder.GroupThreshold)
            {
                groups.Add((members[0].Index, group.Prefix, members.ConvertAll(item => item.Row)));
                grouped.UnionWith(members.Select(item => item.Index));
            }
        }

        var result = new List<AzApiPayloadGroup>();
        var ungrouped = rows.Where((_, index) => !grouped.Contains(index)).ToList();
        if (ungrouped.Count > 0)
        {
            result.Add(new AzApiPayloadGroup(null, ungrouped));
        }

        result.AddRange(groups.OrderBy(group => group.First).Select(group => new AzApiPayloadGroup(
            group.Path,
            group.Rows.ConvertAll(row => row with { Path = Below(row.Path, group.Path) }))));
        return result;
    }

    /// <summary>
    /// Returns a path below a group's path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="group">The group's path.</param>
    /// <returns>The rest of the path.</returns>
    private static string Below(string path, string group)
    {
        var start = BelowStart(path, group);
        return start < 0 ? path : path[start..].TrimStart('.');
    }

    /// <summary>
    /// Returns where the rest of a path begins below a group's path. The prefix <c>properties.</c> may still be on the path
    /// but not on the group's.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="group">The group's path.</param>
    /// <returns>The position of the separator after the group's path, or -1 when the path is not below it.</returns>
    private static int BelowStart(string path, string group)
    {
        foreach (var prefix in new[] { group, PropertiesPrefix + group })
        {
            if (path.Length > prefix.Length + 1 && path.StartsWith(prefix, StringComparison.Ordinal) && path[prefix.Length] is '.' or '[')
            {
                return prefix.Length;
            }
        }

        return -1;
    }

    /// <summary>
    /// Returns the path of the outermost list object that a path goes through.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The path up to and including the first index or key, or <c>null</c>.</returns>
    private static string? ListItemPath(string path)
    {
        var open = path.IndexOf('[', StringComparison.Ordinal);
        var close = open < 0 ? -1 : End(path, open);
        return close < 0 || close >= path.Length ? null : path[..close];
    }

    /// <summary>
    /// Returns a path with every key replaced by a position, so a dot in a key does not split the path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The path for grouping.</returns>
    private static string WithoutKeys(string path)
    {
        var text = new System.Text.StringBuilder();
        var index = 0;
        while (index < path.Length)
        {
            if (path[index] == '[' && End(path, index) is var end and > 0)
            {
                text.Append("[0]");
                index = end;
                continue;
            }

            text.Append(path[index++]);
        }

        return text.ToString();
    }

    /// <summary>
    /// Returns the end of an index or a quoted key.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="open">The position of the opening bracket.</param>
    /// <returns>The position after the closing bracket, or -1.</returns>
    internal static int End(string path, int open)
    {
        if (open + 1 >= path.Length || path[open + 1] != '"')
        {
            var length = path.AsSpan(open).IndexOf(']');
            return length < 0 ? -1 : open + length + 1;
        }

        for (var index = open + 2; index < path.Length; index++)
        {
            if (path[index] == '\\')
            {
                index++;
            }
            else if (path[index] == '"' && index + 1 < path.Length && path[index + 1] == ']')
            {
                return index + 2;
            }
        }

        return -1;
    }

    /// <summary>
    /// Returns what the payload has to show.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attribute">The payload attribute.</param>
    /// <param name="hasRows">Whether the payload has rows.</param>
    /// <returns>The state.</returns>
    private static AzApiPayloadState State(ResourceChangeModel change, string attribute, bool hasRows)
    {
        if (hasRows)
        {
            return AzApiPayloadState.Shown;
        }

        var before = IsPresent(change.BeforeJson, attribute);
        var after = IsPresent(change.AfterJson, attribute);
        if (!before && !after)
        {
            return AzApiPayloadState.Absent;
        }

        return before && after ? AzApiPayloadState.Unchanged : AzApiPayloadState.Empty;
    }

    /// <summary>
    /// Returns whether a state has a value for an attribute.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns><c>true</c> when the attribute is present and not null.</returns>
    private static bool IsPresent(object? state, string attribute)
        => ElementTableBuilder.Navigate(state, attribute) is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) };
}
