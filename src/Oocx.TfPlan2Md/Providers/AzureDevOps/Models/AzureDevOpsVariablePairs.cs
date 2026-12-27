using System.Collections.Generic;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts the variables of both sides of a variable group or build definition change and applies the either-side
/// rule to their sensitivity marks, so the view model and the summary factories see the same masked fields.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, code review round 3).
/// </summary>
internal static class AzureDevOpsVariablePairs
{
    /// <summary>
    /// Extracts the variable group variables of both sides.
    /// </summary>
    /// <param name="change">The Terraform change with before and after state and sensitivity.</param>
    /// <param name="showSensitive">Whether sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>The before and after variables.</returns>
    internal static (IReadOnlyList<VariableValues> Before, IReadOnlyList<VariableValues> After) VariableGroup(Change change, bool showSensitive)
    {
        var before = VariableGroupExtractors.ExtractVariables(change.Before, showSensitive ? null : change.BeforeSensitive);
        var after = VariableGroupExtractors.ExtractVariables(change.After, showSensitive ? null : change.AfterSensitive, change.AfterUnknown);
        return showSensitive
            ? (before, after)
            : (SecretVariableValues.HideIn(
                before,
                after,
                variable => variable.Value,
                variable => variable.SecretValue,
                variable => variable.IsSecret || variable.IsValueMasked,
                variable => variable with { MaskedFields = new HashSet<string>(variable.MaskedFields) { "value" } }), after);
    }

    /// <summary>
    /// Extracts the build definition variables of both sides.
    /// </summary>
    /// <param name="change">The Terraform change with before and after state and sensitivity.</param>
    /// <param name="showSensitive">Whether sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>The before and after variables.</returns>
    internal static (IReadOnlyList<BuildDefinitionVariableValues> Before, IReadOnlyList<BuildDefinitionVariableValues> After) BuildDefinition(Change change, bool showSensitive)
    {
        var before = BuildDefinitionExtractors.ExtractVariables(change.Before, showSensitive ? null : change.BeforeSensitive);
        var after = BuildDefinitionExtractors.ExtractVariables(change.After, showSensitive ? null : change.AfterSensitive, change.AfterUnknown);
        return showSensitive
            ? (before, after)
            : (SecretVariableValues.HideIn(
                before,
                after,
                variable => variable.Value,
                variable => variable.SecretValue,
                variable => variable.IsSecret || variable.IsValueMasked,
                variable => variable with { MaskedFields = new HashSet<string>(variable.MaskedFields) { "value" } }), after);
    }
}
