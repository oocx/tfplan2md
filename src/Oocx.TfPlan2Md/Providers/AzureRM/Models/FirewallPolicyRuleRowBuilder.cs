using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Builds the formatted cells of one firewall policy rule (F6–F10): merged columns, <c>-</c>/<c>+</c> item diffs in
/// changed cells, masking per side, known-after-apply labels, and changed attributes without a column.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11, cells).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Combines the named element tree, raw plan JSON, sensitivity, after_unknown and shared formatting for one rule row (feature 158).")]
internal sealed class FirewallPolicyRuleRowBuilder
{
    /// <summary>The placeholder of a masked value.</summary>
    internal const string SensitivePlaceholder = "(sensitive)";

    /// <summary>The attribute shown in the Rule column.</summary>
    internal const string NameAttribute = "name";

    /// <summary>The resource change model containing raw states, unknown flags, and configuration references.</summary>
    private readonly ResourceChangeModel _change;

    /// <summary>Render options governing sensitivity visibility and diff format.</summary>
    private readonly FirewallPolicyRenderOptions _options;

    /// <summary>Flattened before-side sensitivity map.</summary>
    private readonly Dictionary<string, string?> _beforeSensitive;

    /// <summary>Flattened after-side sensitivity map.</summary>
    private readonly Dictionary<string, string?> _afterSensitive;

    /// <summary>Shared empty sensitivity dictionary used when querying one side at a time.</summary>
    private readonly Dictionary<string, string?> _noSensitivity = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="FirewallPolicyRuleRowBuilder"/> class.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="options">The render options.</param>
    /// <param name="beforeSensitive">Flattened before-side sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-side sensitivity map.</param>
    internal FirewallPolicyRuleRowBuilder(
        ResourceChangeModel change,
        FirewallPolicyRenderOptions options,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive)
    {
        _change = change;
        _options = options;
        _beforeSensitive = beforeSensitive;
        _afterSensitive = afterSensitive;
    }

    /// <summary>
    /// Builds the cells of one rule row.
    /// </summary>
    /// <param name="rule">The rule node.</param>
    /// <param name="type">The rule type.</param>
    /// <param name="before">The raw before rule, or <c>null</c>.</param>
    /// <param name="after">The raw after rule, or <c>null</c>.</param>
    /// <param name="twoSided">Whether the table has a Change column.</param>
    /// <returns>The formatted cells.</returns>
    internal IReadOnlyList<string> BuildRow(NamedElementNode rule, FirewallPolicyRuleType type, JsonElement? before, JsonElement? after, bool twoSided)
    {
        var cells = new List<string>();
        if (twoSided)
        {
            cells.Add(rule.Marker);
        }

        cells.Add(MarkdownHelpers.FormatAttributeValueTable(NameAttribute, rule.Element.Name, _change.ProviderName));
        var columns = FirewallPolicyRuleColumns.Columns(type);
        cells.AddRange(columns.Select(column =>
        {
            var cell = BuildCell(rule, type, column.Attributes, before, after);
            return column.Attributes.Contains(FirewallPolicyRuleCells.DescriptionAttribute)
                ? FirewallPolicyOtherAttributeChanges.Append(cell, rule, columns, before, after, _beforeSensitive, _afterSensitive, _options)
                : cell;
        }));

        return cells;
    }

    /// <summary>
    /// Formats one merged column cell for <paramref name="rule"/>, emitting a diff list only when the column's attributes changed.
    /// </summary>
    /// <param name="rule">The rule node.</param>
    /// <param name="type">The rule type.</param>
    /// <param name="attributes">The rule attributes merged into this column.</param>
    /// <param name="before">The raw before rule JSON, or <c>null</c>.</param>
    /// <param name="after">The raw after rule JSON, or <c>null</c>.</param>
    /// <returns>The formatted cell content.</returns>
    private string BuildCell(NamedElementNode rule, FirewallPolicyRuleType type, IReadOnlyList<string> attributes, JsonElement? before, JsonElement? after)
    {
        var status = rule.Status;
        if (status == NamedElementStatus.Removed)
        {
            return Single(Items(rule, type, attributes, before, afterSide: false));
        }

        var afterItems = Items(rule, type, attributes, after, afterSide: true);
        var changed = status == NamedElementStatus.Changed
            && rule.Rows.Exists(row => !row.IsUnchanged && attributes.Any(attribute => Belongs(row.RelativeName, attribute)));
        if (!changed)
        {
            return Single(afterItems);
        }

        return MarkdownHelpers.FormatItemListDiff(Items(rule, type, attributes, before, afterSide: false), afterItems, _options.Format);
    }

    /// <summary>
    /// Formats an unchanged, added, or removed cell from a single list of item texts.
    /// </summary>
    /// <param name="items">The formatted item texts.</param>
    /// <returns>The formatted cell content.</returns>
    private static string Single(IReadOnlyList<string> items) => FirewallPolicyRuleCells.FormatItems(items);

    /// <summary>
    /// Returns the item texts of the given attributes on one side, with masking and known-after-apply labels.
    /// </summary>
    /// <param name="rule">The rule node.</param>
    /// <param name="type">The rule type.</param>
    /// <param name="attributes">The rule attributes to collect.</param>
    /// <param name="raw">The raw rule JSON on this side, or <c>null</c>.</param>
    /// <param name="afterSide"><c>true</c> when reading the after side; <c>false</c> for the before side.</param>
    /// <returns>The formatted plain item texts.</returns>
    private List<string> Items(NamedElementNode rule, FirewallPolicyRuleType type, IReadOnlyList<string> attributes, JsonElement? raw, bool afterSide)
    {
        var sourcePath = afterSide ? rule.Element.AfterSourcePath : rule.Element.BeforeSourcePath;
        var items = new List<string>();
        if (sourcePath is null)
        {
            return items;
        }

        var sensitivity = afterSide ? _afterSensitive : _beforeSensitive;
        foreach (var attribute in attributes)
        {
            AddAttributeItems(rule, type, attribute, sourcePath, raw, afterSide, sensitivity, items);
        }

        return items;
    }

    /// <summary>
    /// Appends the formatted item texts for a single <paramref name="attribute"/> on one side of <paramref name="rule"/>,
    /// masking whole attributes, scalar descendants, and individual sensitive array elements.
    /// </summary>
    /// <param name="rule">The rule node.</param>
    /// <param name="type">The rule type.</param>
    /// <param name="attribute">The rule attribute name.</param>
    /// <param name="sourcePath">The indexed path of <paramref name="rule"/> on this side.</param>
    /// <param name="raw">The raw rule JSON on this side, or <c>null</c>.</param>
    /// <param name="afterSide"><c>true</c> when reading the after side.</param>
    /// <param name="sensitivity">Flattened sensitivity dictionary for this side.</param>
    /// <param name="items">Destination list of formatted item texts.</param>
    private void AddAttributeItems(
        NamedElementNode rule,
        FirewallPolicyRuleType type,
        string attribute,
        string sourcePath,
        JsonElement? raw,
        bool afterSide,
        Dictionary<string, string?> sensitivity,
        List<string> items)
    {
        var attributePath = $"{sourcePath}.{attribute}";
        var isArray = IsArrayAttribute(raw, attribute, afterSide, attributePath);
        if (IsWholeOrScalarAttributeMasked(attributePath, isArray, sensitivity))
        {
            items.Add(SensitivePlaceholder);
            return;
        }

        var values = FirewallPolicyRuleCells.ReadValues(raw, attribute, type);
        if (afterSide)
        {
            _change.NestedConfigurationReferences.TryGetValue($"{rule.Element.Path}.{attribute}", out var references);
            values = FirewallPolicyKnownAfterApplyLabels.ApplyUnknown(_change.AfterUnknown, attributePath, references, values);
        }

        for (var index = 0; index < values.Count; index++)
        {
            if (isArray && !_options.ShowSensitive && SensitivityHelper.HasPathOrDescendantSensitivity($"{attributePath}[{index.ToString(CultureInfo.InvariantCulture)}]", sensitivity))
            {
                items.Add(SensitivePlaceholder);
                continue;
            }

            if (values[index] is { Length: > 0 } value)
            {
                items.Add(FirewallPolicyRuleCells.ItemText(attribute, value, type, _change.ProviderName));
            }
        }
    }

    /// <summary>
    /// Determines whether an entire attribute should be replaced by <see cref="SensitivePlaceholder"/>.
    /// </summary>
    /// <param name="attributePath">The indexed path of the attribute.</param>
    /// <param name="isArray"><c>true</c> when element-level masking applies instead of collapsing the whole list.</param>
    /// <param name="sensitivity">Flattened sensitivity dictionary for this side.</param>
    /// <returns><c>true</c> when the attribute must be masked as a single placeholder.</returns>
    private bool IsWholeOrScalarAttributeMasked(string attributePath, bool isArray, Dictionary<string, string?> sensitivity)
        => !_options.ShowSensitive
            && (SensitivityHelper.IsSensitiveAttribute(attributePath, sensitivity, _noSensitivity)
                || (!isArray && SensitivityHelper.HasPathOrDescendantSensitivity(attributePath, sensitivity)));

    /// <summary>
    /// Determines whether <paramref name="attribute"/> is represented as an indexed array on this side (in raw JSON
    /// or in <c>after_unknown</c>), so per-element sensitivity marks map directly to item positions.
    /// </summary>
    /// <param name="raw">The raw rule JSON on this side, or <c>null</c>.</param>
    /// <param name="attribute">The rule attribute name.</param>
    /// <param name="afterSide"><c>true</c> for the after side.</param>
    /// <param name="attributePath">The indexed path of <paramref name="attribute"/> on this side.</param>
    /// <returns><c>true</c> when elements have positional indices.</returns>
    private bool IsArrayAttribute(JsonElement? raw, string attribute, bool afterSide, string attributePath)
        => (raw is { ValueKind: JsonValueKind.Object } obj
                && obj.TryGetProperty(attribute, out var value)
                && value.ValueKind == JsonValueKind.Array)
            || (afterSide && AfterUnknownHelper.TryGetNode(_change.AfterUnknown, attributePath) is { ValueKind: JsonValueKind.Array });

    /// <summary>
    /// Determines whether a relative row name belongs to an attribute.
    /// </summary>
    /// <param name="relativeName">The row name relative to the rule.</param>
    /// <param name="attribute">The rule attribute.</param>
    /// <returns><c>true</c> when the row is the attribute or lies under it.</returns>
    internal static bool Belongs(string relativeName, string attribute)
        => relativeName == attribute
            || relativeName.StartsWith(attribute + "[", System.StringComparison.Ordinal)
            || relativeName.StartsWith(attribute + ".", System.StringComparison.Ordinal);
}
