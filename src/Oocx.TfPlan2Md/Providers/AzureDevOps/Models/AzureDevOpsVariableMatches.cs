using System;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Pairs the variables of both states by name, for the variables table and the summary line. A name can occur more than
/// once, also with a different case, so each variable is paired at most once.
/// Related issue: docs/issues/174-json-text-leak-and-duplicate-variables/analysis.md.
/// </summary>
/// <typeparam name="T">The variable type.</typeparam>
/// <param name="Added">The variables that exist only after the change, in list order.</param>
/// <param name="Removed">The variables that exist only before the change, in list order.</param>
/// <param name="Changed">The pairs that differ, in the order of the list after the change.</param>
/// <param name="Unchanged">The pairs that are equal, in the order of the list after the change.</param>
internal sealed record AzureDevOpsVariableMatches<T>(
    IReadOnlyList<T> Added,
    IReadOnlyList<T> Removed,
    IReadOnlyList<(T Before, T After)> Changed,
    IReadOnlyList<(T Before, T After)> Unchanged)
    where T : class
{
    /// <summary>
    /// Pairs the variables. Within one name, equal variables are paired first, so that an unchanged variable is not
    /// shown as changed, then those with exactly the same name, then those whose names differ only in case.
    /// </summary>
    /// <param name="before">The variables before the change.</param>
    /// <param name="after">The variables after the change.</param>
    /// <param name="nameOf">Returns the name of a variable.</param>
    /// <param name="equal">Returns whether two variables with the same name are unchanged.</param>
    /// <returns>The pairs and the variables without a partner.</returns>
    internal static AzureDevOpsVariableMatches<T> Create(
        IReadOnlyList<T> before,
        IReadOnlyList<T> after,
        Func<T, string> nameOf,
        Func<T, T, bool> equal)
    {
        var beforeByName = before
            .Select((variable, index) => (variable, index))
            .ToLookup(entry => nameOf(entry.variable), entry => entry.index, StringComparer.OrdinalIgnoreCase);
        var isTaken = new bool[before.Count];
        var partners = new int?[after.Count];

        void Pair(Func<T, T, bool> matches)
        {
            for (var index = 0; index < after.Count; index++)
            {
                if (partners[index] is not null)
                {
                    continue;
                }

                foreach (var candidate in beforeByName[nameOf(after[index])])
                {
                    if (!isTaken[candidate] && matches(before[candidate], after[index]))
                    {
                        isTaken[candidate] = true;
                        partners[index] = candidate;
                        break;
                    }
                }
            }
        }

        bool SameName(T old, T current) => string.Equals(nameOf(old), nameOf(current), StringComparison.Ordinal);

        Pair((old, current) => SameName(old, current) && equal(old, current));
        Pair(equal);
        Pair(SameName);
        Pair((_, _) => true);

        var pairs = after
            .Select((variable, index) => (Partner: partners[index], After: variable))
            .Where(pair => pair.Partner is not null)
            .Select(pair => (Before: before[pair.Partner!.Value], pair.After))
            .ToList();
        return new AzureDevOpsVariableMatches<T>(
            after.Where((_, index) => partners[index] is null).ToList(),
            before.Where((_, index) => !isTaken[index]).ToList(),
            pairs.Where(pair => !equal(pair.Before, pair.After)).ToList(),
            pairs.Where(pair => equal(pair.Before, pair.After)).ToList());
    }
}
