using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// The variables of an <c>azuredevops_variable_group</c> or <c>azuredevops_build_definition</c> as one neutral table,
/// matched by name, with the attribute rows the table shows in full.
/// </summary>
/// <remarks>
/// The values, the secret rules and the name pairing are those of the markdown view
/// (<see cref="AzureDevOpsVariablePairs"/>, <see cref="VariableExtrasMasking"/>): the value of a secret variable, a
/// value with a sensitivity mark of its own and every <c>secret_value</c> stay hidden on their side of the change, and a whole-list mark is ignored. The table
/// therefore carries its own masked values; its cell parts hold no attribute rows, so no row mark can widen or narrow
/// that rule. Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="Table">The table.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the Azure DevOps variable rules, the attribute rows and the neutral element table (docs/features/171-html-output/).")]
internal sealed record AzureDevOpsVariableTable(ElementTable Table)
{
    /// <summary>The variable list of both resource types.</summary>
    private const string VariableList = "variable";

    /// <summary>The write-only list of a variable group.</summary>
    private const string SecretList = "secret_variable";

    /// <summary>
    /// Builds the table of a variable group.
    /// </summary>
    /// <param name="change">The variable group.</param>
    /// <returns>The table, or <c>null</c> to leave the rows to the generic view.</returns>
    internal static AzureDevOpsVariableTable? ForVariableGroup(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is not { Change: { } raw } || !AzureDevOpsVariableRows.IsReadable(change, [VariableList, SecretList]))
        {
            return null;
        }

        var (before, after) = AzureDevOpsVariablePairs.VariableGroup(raw, change.ShowSensitive);
        return Create(
            change,
            [VariableList, SecretList],
            [new("Value", ["value"]), new("Enabled", ["enabled"]), new("Content type", ["content_type"]), new("Expires", ["expires"])],
            [.. before.Select(Entry)],
            [.. after.Select(Entry)]);

        static Variable Entry(VariableValues variable) => new(
            variable.Name,
            variable.IsNameMasked,
            variable.IsSecret,
            variable.MaskedFields,
            Lookup(("value", variable.Value), ("enabled", Text(variable.Enabled)), ("content_type", variable.ContentType), ("expires", variable.Expires)),
            variable.SecretValue,
            variable.ExtraAttributes,
            variable.UnknownFields);
    }

    /// <summary>
    /// Builds the table of a build definition.
    /// </summary>
    /// <param name="change">The build definition.</param>
    /// <returns>The table, or <c>null</c> to leave the rows to the generic view.</returns>
    internal static AzureDevOpsVariableTable? ForBuildDefinition(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.MaskedResourceChange(VariableList) is not { Change: { } raw } || !AzureDevOpsVariableRows.IsReadable(change, [VariableList]))
        {
            return null;
        }

        var (before, after) = AzureDevOpsVariablePairs.BuildDefinition(raw, change.ShowSensitive);
        return Create(
            change,
            [VariableList],
            [new("Value", ["value"]), new("Secret", ["is_secret"]), new("Allow override", ["allow_override"])],
            [.. before.Select(Entry)],
            [.. after.Select(Entry)]);

        static Variable Entry(BuildDefinitionVariableValues variable) => new(
            variable.Name,
            variable.IsNameMasked,
            variable.IsSecret,
            variable.MaskedFields,
            Lookup(("value", variable.Value), ("is_secret", Text(variable.IsSecret)), ("allow_override", Text(variable.AllowOverride))),
            variable.SecretValue,
            variable.ExtraAttributes,
            variable.UnknownFields);
    }

    /// <summary>
    /// Pairs the variables by name and builds the rows, in the order of the markdown table: added, changed, removed,
    /// unchanged.
    /// </summary>
    private static AzureDevOpsVariableTable? Create(
        ResourceChangeModel change,
        IReadOnlyList<string> lists,
        IReadOnlyList<ElementColumn> columns,
        IReadOnlyList<Variable> before,
        IReadOnlyList<Variable> after)
    {
        if (before.Count == 0 && after.Count == 0)
        {
            return null;
        }

        var oneSidedBefore = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var twoSided = !oneSidedBefore && change.Action is not TerraformActions.Create;
        var rowsOfName = AzureDevOpsVariableRows.Map(change, lists);
        var repeated = Repeated(before).Concat(Repeated(after)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extraKeys = before.Concat(after)
            .SelectMany(variable => (variable.Extras?.Keys ?? []).Concat(twoSided && repeated.Contains(variable.Name) ? variable.Unknown.Where(IsExtra) : []))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        if (extraKeys.Count > 0)
        {
            columns = [.. columns, new ElementColumn("Other attributes", extraKeys, Labelled: true)];
        }

        var rows = new List<ElementRow>();
        var claimed = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);
        foreach (var (was, now) in Pairs(before, after, [.. columns.SelectMany(column => column.Attributes)]))
        {
            var name = (now ?? was)!.Name;
            var mapped = rowsOfName.GetValueOrDefault(name) ?? [];
            // A large row the cell links to stays with the generic table, which shows the full value below. The cells of a
            // repeated name link to no row, they show the full value.
            var isRepeated = repeated.Contains(name);
            claimed.UnionWith(mapped.Where(item => isRepeated || !IsLinked(item.Row)).Select(item => item.Row));
            var cells = columns.Select(column => new ElementCell(column, [.. column.Attributes.Select(attribute => Part(attribute, was, now, isRepeated ? null : mapped, twoSided))])).ToList();
            var element = Element(was, now);
            var status = Status(was, now, cells);
            rows.Add(new ElementRow(element, status, cells, [.. mapped.Select(item => item.Row)]));
        }

        return new AzureDevOpsVariableTable(new ElementTable(columns, [.. rows.OrderBy(row => row.Change)], claimed));

        bool IsExtra(string field) => field is not ("name" or "is_secret" or "secret_value") && !columns.Any(column => column.Attributes.Contains(field));

        static IEnumerable<string> Repeated(IReadOnlyList<Variable> variables)
            => variables.GroupBy(variable => variable.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key);
    }

    /// <summary>
    /// Pairs the variables of both states like the markdown table, in name order. A name can occur more than once.
    /// </summary>
    private static IEnumerable<(Variable? Was, Variable? Now)> Pairs(IReadOnlyList<Variable> before, IReadOnlyList<Variable> after, IReadOnlyList<string> attributes)
    {
        var matches = AzureDevOpsVariableMatches<Variable>.Create(before, after, variable => variable.Name, IsSame);
        return matches.Changed.Concat(matches.Unchanged).Select(pair => (Was: (Variable?)pair.Before, Now: (Variable?)pair.After))
            .Concat(matches.Added.Select(now => (Was: (Variable?)null, Now: (Variable?)now)))
            .Concat(matches.Removed.Select(was => (Was: (Variable?)was, Now: (Variable?)null)))
            .OrderBy(pair => (pair.Now ?? pair.Was)!.Name, StringComparer.Ordinal);

        bool IsSame(Variable was, Variable now)
            => was.Secret == now.Secret
                && string.Equals(was.SecretValue, now.SecretValue, StringComparison.Ordinal)
                && !attributes.Any(now.Unknown.Contains)
                && attributes.All(attribute => string.Equals(was.Value(attribute), now.Value(attribute), StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds the row header of a variable: its name, or the placeholder when the side it is taken from marks the name sensitive.
    /// </summary>
    private static NamedElementModel Element(Variable? was, Variable? now)
    {
        var shown = now ?? was!;
        var name = shown.NameMasked ? SensitiveValueTokens.Placeholder : shown.Name;
        return new NamedElementModel(shown.Name, VariableList, VariableList, name, null, was is not null, now is not null, null, null);
    }

    /// <summary>
    /// Returns how a variable changes, like the markdown table: a change of a hidden value counts too.
    /// </summary>
    private static ElementRowChange Status(Variable? was, Variable? now, List<ElementCell> cells)
    {
        if (was is null)
        {
            return ElementRowChange.Added;
        }

        if (now is null)
        {
            return ElementRowChange.Removed;
        }

        return cells.Exists(cell => cell.IsChanged) || was.Secret != now.Secret || !string.Equals(was.SecretValue, now.SecretValue, StringComparison.Ordinal)
            ? ElementRowChange.Changed
            : ElementRowChange.Unchanged;
    }

    /// <summary>
    /// Builds one cell value of a variable: a hidden side as a placeholder, two hidden sides as two different tokens when a hidden value
    /// changes, so the change stays visible as it does in the generic table. The rows of a repeated name
    /// (<paramref name="mapped"/> is <c>null</c>) belong to several variables, so the marks of the plan tell what is unknown.
    /// </summary>
    private static ElementCellPart Part(string attribute, Variable? was, Variable? now, IReadOnlyList<(AttributeChangeModel Row, string Field)>? mapped, bool twoSided)
    {
        var hides = (Before: Hides(was, attribute), After: Hides(now, attribute));
        var (maskedBefore, maskedAfter) = Masked(attribute, was, now, twoSided);
        var beforeValue = hides.Before ? maskedBefore : was?.Value(attribute);
        var afterValue = hides.After ? maskedAfter : now?.Value(attribute);

        var isUnknown = twoSided && !hides.After && now?.Unknown.Contains(attribute) == true;
        var unknown = mapped is null ? RepeatedNameLabels(isUnknown) : RowLabels(mapped, attribute);
        var large = hides.Before || hides.After
            ? null
            : mapped?.Where(item => IsLinked(item.Row) && string.Equals(item.Field, attribute, StringComparison.Ordinal))
                .Select(item => item.Row)
                .FirstOrDefault();
        return new ElementCellPart(attribute, List(beforeValue), List(afterValue), unknown, []) { Large = large };

        static IReadOnlyList<string> List(string? value) => string.IsNullOrEmpty(value) ? [] : [value];
    }

    /// <summary>Returns the label of a value that the marks of the plan call unknown.</summary>
    private static List<string> RepeatedNameLabels(bool isUnknown) => isUnknown ? ["(known after apply)"] : [];

    /// <summary>Returns the labels of the attribute rows whose new value is unknown.</summary>
    private static List<string> RowLabels(IReadOnlyList<(AttributeChangeModel Row, string Field)> mapped, string attribute)
        => [.. mapped
            .Where(item => string.Equals(item.Field, attribute, StringComparison.Ordinal))
            .Select(item => SensitiveValueTokens.KnownAfterApplyLabel(item.Row.After))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// Returns whether a cell links to a row's full value below the table. The generic rows also honour a mark on the
    /// whole list, which this table ignores; the cell of a row that hides a side therefore shows its own values.
    /// </summary>
    private static bool IsLinked(AttributeChangeModel row) => row is { IsLarge: true, IsSensitive: false };

    /// <summary>
    /// Returns whether one side hides a field: a sensitivity mark covers it, or it is the value of a secret variable.
    /// </summary>
    private static bool Hides(Variable? variable, string attribute)
        => variable is not null && (variable.Marks.Contains(attribute) || (variable.Secret && attribute == "value"));

    /// <summary>
    /// Returns the placeholders of a hidden field. A secret value shows its placeholder even without a value in the
    /// state, and a change shows two different tokens.
    /// </summary>
    private static (string? Before, string? After) Masked(string attribute, Variable? was, Variable? now, bool twoSided)
    {
        var changed = twoSided && was is not null && now is not null
            && (!string.Equals(was.Value(attribute), now.Value(attribute), StringComparison.Ordinal)
                || (attribute == "value" && !string.Equals(was.SecretValue, now.SecretValue, StringComparison.Ordinal)));
        return (Placeholder(was), Placeholder(now));

        string? Placeholder(Variable? variable)
        {
            if (variable is null || (!changed && variable.Value(attribute) is null && !(variable.Secret && attribute == "value")))
            {
                return null;
            }

            return changed ? SensitiveValueTokens.Create() : SensitiveValueTokens.Placeholder;
        }
    }

    /// <summary>Turns a nullable flag into the text of the state.</summary>
    private static string? Text(bool? value) => value switch
    {
        true => "true",
        false => "false",
        null => null,
    };

    /// <summary>Builds the field lookup of a variable.</summary>
    private static Dictionary<string, string?> Lookup(params (string Name, string? Value)[] fields)
        => fields.ToDictionary(field => field.Name, field => field.Value, StringComparer.Ordinal);

    /// <summary>One side of a variable, whichever resource type it belongs to.</summary>
    private sealed record Variable(
        string Name,
        bool NameMasked,
        bool Secret,
        IReadOnlySet<string> Marks,
        IReadOnlyDictionary<string, string?> Columns,
        string? SecretValue,
        IReadOnlyDictionary<string, string>? Extras,
        IReadOnlySet<string> Unknown)
    {
        /// <summary>Gets a field's raw value, from the columns or the extra attributes.</summary>
        internal string? Value(string attribute)
            => Columns.TryGetValue(attribute, out var value) ? value : Extras?.GetValueOrDefault(attribute);
    }
}
