using System;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Hides an old public variable value that is the value of a secret variable after the change. Values that are no longer
/// secret stay visible, see <see cref="MarkdownGeneration.Helpers.SensitiveSameValue"/> for the general rule.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SecretVariableValues
{
    /// <summary>
    /// Returns the variables before the change, with the values hidden that are secret after it.
    /// </summary>
    /// <typeparam name="T">The variable type.</typeparam>
    /// <param name="before">The variables before the change.</param>
    /// <param name="after">The variables after the change.</param>
    /// <param name="valueOf">Reads the value.</param>
    /// <param name="secretOf">Reads the value of the separate secret attribute.</param>
    /// <param name="isHidden">Returns whether the value of a variable is hidden.</param>
    /// <param name="hide">Returns a copy of a variable without its value.</param>
    /// <returns>The earlier variables, with fewer visible values where needed.</returns>
    internal static IReadOnlyList<T> HideIn<T>(
        IReadOnlyList<T> before,
        IReadOnlyList<T> after,
        Func<T, string?> valueOf,
        Func<T, string?> secretOf,
        Func<T, bool> isHidden,
        Func<T, T> hide)
    {
        var secrets = after.Where(isHidden).Select(valueOf).Concat(after.Select(secretOf)).OfType<string>().Where(value => value.Length > 0).ToHashSet(StringComparer.Ordinal);
        secrets.ExceptWith(after.Where(variable => !isHidden(variable)).Select(valueOf).OfType<string>());
        return secrets.Count == 0
            ? before
            : before.Select(variable => !isHidden(variable) && valueOf(variable) is { } value && secrets.Contains(value) ? hide(variable) : variable).ToList();
    }
}
