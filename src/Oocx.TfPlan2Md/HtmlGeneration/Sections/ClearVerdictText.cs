using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Words the verdict of a plan with nothing that needs attention, naming what does change.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.4, verdict).
/// </remarks>
internal static class ClearVerdictText
{
    /// <summary>
    /// Returns the verdict line for a plan with nothing that needs attention.
    /// </summary>
    /// <param name="model">The report model.</param>
    /// <returns>The verdict line.</returns>
    internal static string For(ReportModel model)
    {
        if (model.Summary.Total > 0 || model.HasDrift)
        {
            return "✅\u00A0No plan errors, destroys, replacements or critical and high findings.";
        }

        var outputsChange = model.GlobalOutputs.Concat(model.ModuleChanges.SelectMany(module => module.Outputs))
            .Any(output => !string.Equals(output.Action, TerraformActions.NoOp, StringComparison.Ordinal));
        var actionsRun = (model.OtherActions is { } other && (other.InvokeActions.Count > 0 || other.LifecycleOrphanActions.Count > 0))
            || model.Changes.Any(change => change.Actions.Count > 0);
        return (outputsChange, actionsRun) switch
        {
            (false, false) => "✅\u00A0No changes.",
            (true, false) => "✅\u00A0No resource changes; only outputs change.",
            (false, true) => "✅\u00A0No resource changes; only actions run.",
            _ => "✅\u00A0No resource changes; only outputs change and actions run.",
        };
    }
}
