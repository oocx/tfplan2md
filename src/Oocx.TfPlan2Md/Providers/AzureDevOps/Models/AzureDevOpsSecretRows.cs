using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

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
    /// Replaces the values of secret variables in the resource's attribute rows, unless sensitive values are shown.
    /// </summary>
    /// <param name="context">The view model context of a variable group or build definition.</param>
    /// <param name="secretNames">Reads the names of the variables that are secret before or after the change.</param>
    internal static void Mask(ApplyViewModelContext context, Func<object?, object?, IReadOnlySet<string>> secretNames)
    {
        if (context.ShowSensitive || context.AttributeChanges is not List<AttributeChangeModel> rows)
        {
            return;
        }

        var change = context.ResourceChange.Change;
        var names = secretNames(change.Before, change.After);
        for (var index = 0; index < rows.Count; index++)
        {
            if (!rows[index].IsSensitive && IsSecretValue(context.Model, rows[index].Name, names))
            {
                rows[index] = ToMasked(rows[index]);
            }
        }
    }

    /// <summary>
    /// Returns whether a path names the value of a secret variable.
    /// </summary>
    private static bool IsSecretValue(ResourceChangeModel change, string path, IReadOnlySet<string> secretNames)
        => path.EndsWith(".secret_value", StringComparison.Ordinal)
            || (path.EndsWith(".value", StringComparison.Ordinal)
                && (AzureDevOpsCompositionSupport.MatchesBlockPath(path, "secret_variable")
                    || AzureDevOpsCompositionSupport.IsSecretVariableAttribute(change, path, secretNames)));

    /// <summary>
    /// Copies a row without its values. A missing value stays missing, so an added or removed value stays visible as such.
    /// </summary>
    private static AttributeChangeModel ToMasked(AttributeChangeModel row)
        => new()
        {
            Name = row.Name,
            Before = Mask(row.Before),
            After = Mask(row.After),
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
