using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Builds the changed-attributes summary of an Azure DevOps resource whose variables are matched by name.
/// </summary>
/// <remarks>
/// Terraform marks a whole <c>variable</c> set sensitive when one element has a sensitive attribute, which
/// turns off generic name matching, so the generic summary lists index-shifted <c>variable[n]</c> paths.
/// The variables table already matches by name; this summary uses the same matching so both agree.
/// Related issue: https://github.com/oocx/tfplan2md/issues/716.
/// </remarks>
internal static class AzureDevOpsVariableSummary
{
    /// <summary>
    /// Builds the summary: changed non-variable attributes by path, and one entry per added, changed or removed
    /// variable, in the variables table's order, placed where the first variable attribute change would be.
    /// </summary>
    /// <typeparam name="TVariable">The provider's extracted variable type.</typeparam>
    /// <param name="context">The view model context with the action and the attribute changes.</param>
    /// <param name="listNames">The attribute names that hold variables (for example <c>variable</c>).</param>
    /// <param name="before">The variables before the change.</param>
    /// <param name="after">The variables after the change.</param>
    /// <param name="nameOf">Returns a variable's name.</param>
    /// <param name="listNameOf">Returns the attribute name of the list that holds a variable, shown in its entry.</param>
    /// <param name="equal">Returns whether two variables with the same name are unchanged.</param>
    /// <returns>
    /// The summary, or empty so the generic summary applies: when the resource is not updated, when no variable
    /// changed, or when generic name matching already worked (no list-level sensitivity).
    /// </returns>
    internal static string Build<TVariable>(
        ApplyViewModelContext context,
        IReadOnlyList<string> listNames,
        IReadOnlyList<TVariable> before,
        IReadOnlyList<TVariable> after,
        Func<TVariable, string> nameOf,
        Func<TVariable, string> listNameOf,
        Func<TVariable, TVariable, bool> equal)
    {
        if (!string.Equals(context.Action, "update", StringComparison.OrdinalIgnoreCase) || context.Model.NamedElements.Count > 0)
        {
            return string.Empty;
        }

        var variableEntries = VariableEntries(before, after, nameOf, listNameOf, equal);
        if (variableEntries.Count == 0)
        {
            return string.Empty;
        }

        var names = new List<string>();
        var variablesPlaced = false;
        foreach (var path in context.AttributeChanges.Select(attribute => attribute.Name))
        {
            if (!IsVariableAttribute(path, listNames))
            {
                names.Add(path);
            }
            else if (!variablesPlaced)
            {
                names.AddRange(variableEntries);
                variablesPlaced = true;
            }
        }

        if (!variablesPlaced)
        {
            names.AddRange(variableEntries);
        }

        return NamedElementSummaryNames.FormatSummary(names);
    }

    /// <summary>
    /// Returns the summary entries of the changed variables in the variables table's order: added, changed, removed.
    /// </summary>
    private static List<string> VariableEntries<TVariable>(
        IReadOnlyList<TVariable> before,
        IReadOnlyList<TVariable> after,
        Func<TVariable, string> nameOf,
        Func<TVariable, string> listNameOf,
        Func<TVariable, TVariable, bool> equal)
    {
        var beforeByName = before.ToDictionary(nameOf, StringComparer.OrdinalIgnoreCase);
        var afterNames = new HashSet<string>(after.Select(nameOf), StringComparer.OrdinalIgnoreCase);

        var added = after.Where(v => !beforeByName.ContainsKey(nameOf(v)));
        var changed = after.Where(v => beforeByName.TryGetValue(nameOf(v), out var old) && !equal(old, v));
        var removed = before.Where(v => !afterNames.Contains(nameOf(v)));

        return
        [
            .. Entries(ActionIcons.Add, added, nameOf, listNameOf),
            .. Entries(ActionIcons.Update, changed, nameOf, listNameOf),
            .. Entries(ActionIcons.Delete, removed, nameOf, listNameOf),
        ];
    }

    /// <summary>
    /// Formats entries in the named-element summary format (<c>❌ variable &lt;code&gt;foo&lt;/code&gt;</c>), sorted like the table rows.
    /// </summary>
    private static IEnumerable<string> Entries<TVariable>(
        string marker,
        IEnumerable<TVariable> variables,
        Func<TVariable, string> nameOf,
        Func<TVariable, string> listNameOf)
        => variables
            .OrderBy(nameOf, StringComparer.Ordinal)
            .Select(v => $"{marker}{MarkdownHelpers.NonBreakingSpace}{listNameOf(v)} {MarkdownHelpers.FormatCodeSummary(nameOf(v))}");

    /// <summary>
    /// Returns whether an attribute change path belongs to one of the variable lists.
    /// </summary>
    private static bool IsVariableAttribute(string path, IReadOnlyList<string> listNames)
        => listNames.Any(list =>
            string.Equals(path, list, StringComparison.Ordinal)
            || path.StartsWith(list + "[", StringComparison.Ordinal)
            || path.StartsWith(list + ".", StringComparison.Ordinal));
}
