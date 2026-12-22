using Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps;

/// <summary>
/// Hides the Azure DevOps variable values that the markdown provider views mask even without a Terraform sensitivity
/// mark: every <c>secret_variable</c> value, the value of a <c>variable</c> marked <c>is_secret</c> on either side of
/// the change, and every <c>secret_value</c>.
/// </summary>
/// <remarks>
/// Used by the HTML report wherever it writes a row of these resources: the provider views build their variable tables
/// from the markdown view models, which mask the same values, and leave every other row to the generic table.
/// Related feature: docs/features/171-html-output/specification.md (R7); docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </remarks>
internal sealed class AzureDevOpsSecretPolicy : IAttributeSecretPolicy
{
    /// <inheritdoc/>
    public bool IsSecret(ResourceChangeModel change, AttributeChangeModel attribute)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(attribute);

        var isVariableGroup = string.Equals(change.Type, "azuredevops_variable_group", StringComparison.Ordinal);
        if (!isVariableGroup && !string.Equals(change.Type, "azuredevops_build_definition", StringComparison.Ordinal))
        {
            return false;
        }

        return IsSecretPath(change, attribute.SourcePath, isVariableGroup) || IsSecretPath(change, attribute.Name, isVariableGroup);
    }

    /// <summary>
    /// Returns whether one form of an attribute path, indexed or name-keyed, names a secret value.
    /// </summary>
    private static bool IsSecretPath(ResourceChangeModel change, string path, bool isVariableGroup)
    {
        if (string.Equals(path, "secret_value", StringComparison.Ordinal) || path.EndsWith(".secret_value", StringComparison.Ordinal))
        {
            return true;
        }

        if (!path.EndsWith(".value", StringComparison.Ordinal))
        {
            return false;
        }

        if (AzureDevOpsCompositionSupport.MatchesBlockPath(path, "secret_variable"))
        {
            return true;
        }

        if (!AzureDevOpsCompositionSupport.MatchesBlockPath(path, "variable"))
        {
            return false;
        }

        var before = change.ResourceChange?.Change.Before ?? change.BeforeJson;
        var after = change.ResourceChange?.Change.After ?? change.AfterJson;
        var secretNames = isVariableGroup
            ? VariableGroupExclusionFilter.CollectSecretVariableNames(before, after)
            : BuildDefinitionRenderer.CollectSecretVariableNames(before, after);
        return AzureDevOpsCompositionSupport.IsSecretVariableAttribute(change, path, secretNames);
    }
}
