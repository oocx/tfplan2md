using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Masks the attribute rows that hold the value of a secret pipeline variable. The variables tables hide such a value
/// because of <c>is_secret</c> or <c>secret_variable</c>, without a sensitivity mark, so every other section that shows
/// attribute rows (large values, resource drift, unresolved identifiers) needs the same rule.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class AzureDevOpsSecretRows
{
    /// <summary>
    /// Hides the values of secret variables in the attribute rows, on the side on which they are secret.
    /// </summary>
    /// <param name="context">The view model context.</param>
    /// <param name="secretsBefore">The names of the variables with a hidden value before the change.</param>
    /// <param name="secretsAfter">The names of the variables with a hidden value after the change.</param>
    internal static void Mask(ApplyViewModelContext context, IEnumerable<string> secretsBefore, IEnumerable<string> secretsAfter)
    {
        if (context.ShowSensitive || context.AttributeChanges is not List<AttributeChangeModel> rows)
        {
            return;
        }

        var before = secretsBefore.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var after = secretsAfter.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var hidesAfter = IsSecretValue(context.Model.AfterJson, row.Name, after);
            var hidesBefore = IsSecretValue(context.Model.BeforeJson, row.Name, before)
                || (hidesAfter && string.Equals(row.Before, row.After, StringComparison.Ordinal));
            if (hidesBefore || hidesAfter)
            {
                rows[index] = ToMasked(row, hidesBefore, hidesAfter);
            }
        }
    }

    /// <summary>
    /// Returns whether a path names the value of a variable that is secret in a state.
    /// </summary>
    private static bool IsSecretValue(object? state, string path, IReadOnlySet<string> secretNames)
        => path.EndsWith(".secret_value", StringComparison.Ordinal)
            || (path.EndsWith(".value", StringComparison.Ordinal)
                && (AzureDevOpsCompositionSupport.MatchesBlockPath(path, "secret_variable")
                    || AzureDevOpsCompositionSupport.IsSecretVariableAttribute(path, secretNames, state)));

    /// <summary>
    /// Copies a row without its values. A missing value stays missing, so an added or removed value stays visible as such.
    /// </summary>
    private static AttributeChangeModel ToMasked(AttributeChangeModel row, bool hidesBefore, bool hidesAfter)
        => new()
        {
            Name = row.Name,
            Before = hidesBefore ? Mask(row.Before) : row.Before,
            After = hidesAfter ? Mask(row.After) : row.After,
            IsSensitive = true,
            SourcePath = row.SourcePath,
            ElementPath = row.ElementPath,
            RelativeName = row.RelativeName,
            IsUnchanged = row.IsUnchanged,
            IsNullToValue = row.IsNullToValue
        };

    /// <summary>
    /// Returns the placeholder for a value, or the empty value itself.
    /// </summary>
    private static string? Mask(string? value) => string.IsNullOrEmpty(value) ? value : VariableSensitivity.MaskedText;
}
