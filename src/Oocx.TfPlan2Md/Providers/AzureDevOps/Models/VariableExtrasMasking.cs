using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Masks the uncolumned attributes of a modified Azure DevOps variable for its diff cell.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
internal static class VariableExtrasMasking
{
    /// <summary>
    /// Replaces the values of masked extra attributes of a modified variable for display, keeping a change of a masked
    /// extra visible: equal raw values show <c>(sensitive)</c>, and different raw values get two different
    /// <see cref="SensitiveValueTokens"/>, so the diff shows a masked before line and a masked after line instead of one
    /// unchanged line (docs/issues/167-rendering-fixes/analysis.md, scope D, round 6).
    /// </summary>
    /// <param name="before">The raw uncolumned attributes of the before variable.</param>
    /// <param name="after">The raw uncolumned attributes of the after variable.</param>
    /// <param name="beforeMasked">The before variable's masked fields.</param>
    /// <param name="afterMasked">The after variable's masked fields.</param>
    /// <returns>The extras to display on each side.</returns>
    internal static (IReadOnlyDictionary<string, string>? Before, IReadOnlyDictionary<string, string>? After) MaskExtrasDiff(
        IReadOnlyDictionary<string, string>? before,
        IReadOnlyDictionary<string, string>? after,
        IReadOnlySet<string> beforeMasked,
        IReadOnlySet<string> afterMasked)
    {
        if (beforeMasked.Count == 0 && afterMasked.Count == 0)
        {
            return (before, after);
        }

        var displayBefore = before?.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        var displayAfter = after?.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        foreach (var key in beforeMasked.Union(afterMasked))
        {
            string? beforeValue = null;
            string? afterValue = null;
            var changed = displayBefore?.TryGetValue(key, out beforeValue) == true
                && displayAfter?.TryGetValue(key, out afterValue) == true
                && !string.Equals(beforeValue, afterValue, StringComparison.Ordinal);
            Hide(displayBefore, beforeMasked, key, changed);
            Hide(displayAfter, afterMasked, key, changed);
        }

        return (displayBefore, displayAfter);
    }

    /// <summary>
    /// Hides one attribute when its side marks it. Two hidden values that differ get different tokens, so that the change
    /// still shows.
    /// </summary>
    private static void Hide(Dictionary<string, string>? extras, IReadOnlySet<string> masked, string key, bool changed)
    {
        if (extras?.ContainsKey(key) == true && masked.Contains(key))
        {
            extras[key] = changed ? SensitiveValueTokens.Create() : VariableSensitivity.MaskedText;
        }
    }
}
