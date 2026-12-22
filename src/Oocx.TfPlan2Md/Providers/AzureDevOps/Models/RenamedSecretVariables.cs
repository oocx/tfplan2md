using System;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Follows the value of a secret pipeline variable to the variable that has it after a rename.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class RenamedSecretVariables
{
    /// <summary>
    /// Hides the value of a variable that another variable had as a secret on the other side, because it was renamed or
    /// took over the value. Variables that keep their name and value are left to <see cref="VariableSensitivity.ShareMasks"/>.
    /// </summary>
    /// <typeparam name="T">The variable record type.</typeparam>
    /// <param name="variables">The variables of both sides.</param>
    /// <param name="read">Reads the parts of a variable that this rule needs.</param>
    /// <param name="withMasks">Returns a copy of a variable with other masked fields.</param>
    /// <returns>Both lists, with the value of renamed secret variables masked.</returns>
    internal static (IReadOnlyList<T> Before, IReadOnlyList<T> After) Share<T>(
        (IReadOnlyList<T> Before, IReadOnlyList<T> After) variables,
        Func<T, NamedValue> read,
        Func<T, IReadOnlySet<string>, T> withMasks)
    {
        var before = variables.Before.Select(read).ToList();
        var after = variables.After.Select(read).ToList();
        var stayed = before.Select(KeyOf).ToHashSet();
        stayed.IntersectWith(after.Select(KeyOf));
        var removed = before.Where(variable => !stayed.Contains(KeyOf(variable))).ToLookup(variable => variable.Value, StringComparer.Ordinal);
        var added = after.Where(variable => !stayed.Contains(KeyOf(variable))).ToLookup(variable => variable.Value, StringComparer.Ordinal);
        var hidden = removed
            .Where(same => !string.IsNullOrEmpty(same.Key) && added.Contains(same.Key) && same.Concat(added[same.Key]).Any(variable => variable.IsHidden))
            .Select(same => same.Key!)
            .Concat(SecretsThatBecameValues(removed, added))
            .Concat(SecretsThatBecameValues(added, removed))
            .ToHashSet(StringComparer.Ordinal);

        T Hide(T variable)
            => read(variable) is { Value: { } value } named && hidden.Contains(value) && !stayed.Contains(KeyOf(named))
                ? withMasks(variable, new HashSet<string>(named.Masks, StringComparer.Ordinal) { "value" })
                : variable;
        return hidden.Count == 0
            ? variables
            : (variables.Before.Select(Hide).ToList(), variables.After.Select(Hide).ToList());
    }

    /// <summary>
    /// Returns the name and value of a variable. A variable that has the same key on both sides did not change its value.
    /// </summary>
    private static (string Name, string? Value) KeyOf(NamedValue variable) => (variable.Name.ToUpperInvariant(), variable.Value);

    /// <summary>
    /// Returns the values that were in <c>secret_value</c> on one side and are the plain value of another variable on the
    /// other side.
    /// </summary>
    private static IEnumerable<string> SecretsThatBecameValues(ILookup<string?, NamedValue> from, ILookup<string?, NamedValue> to)
        => from.SelectMany(same => same)
            .Select(variable => variable.SecretValue)
            .OfType<string>()
            .Where(value => value.Length > 0 && to.Contains(value));

    /// <summary>
    /// The parts of a variable that decide whether its value is hidden.
    /// </summary>
    /// <param name="Name">The variable name.</param>
    /// <param name="Value">The raw value.</param>
    /// <param name="IsSecret">Whether the variable is a secret.</param>
    /// <param name="Masks">The fields that a mark hides.</param>
    /// <param name="SecretValue">The value of the separate <c>secret_value</c> attribute, which is always secret.</param>
    internal sealed record NamedValue(string Name, string? Value, bool IsSecret, IReadOnlySet<string> Masks, string? SecretValue = null)
    {
        /// <summary>Gets a value indicating whether the value is hidden.</summary>
        internal bool IsHidden => IsSecret || Masks.Contains("value");
    }
}
