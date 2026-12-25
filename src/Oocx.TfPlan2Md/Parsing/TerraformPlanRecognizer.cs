namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Tells a plan that changes no resource from JSON that is not a plan.
/// Related feature: docs/features/170-reduce-binary-size/specification.md (Input without resource_changes).
/// </summary>
internal static class TerraformPlanRecognizer
{
    /// <summary>The message for JSON that is not a plan.</summary>
    private const string NotAPlan =
        "The input is not a Terraform plan: it has no 'resource_changes' and no other plan section. Create the input with 'terraform show -json <plan file>'.";

    /// <summary>
    /// Gives a plan without resource changes an empty list. Terraform leaves the list out when a plan changes no
    /// resource. Everything that uses the plan can rely on a list.
    /// </summary>
    /// <param name="plan">The document as read.</param>
    /// <returns>The plan with a list.</returns>
    /// <exception cref="TerraformPlanParseException">The document is not a plan.</exception>
    internal static TerraformPlan EnsureResourceChanges(TerraformPlan plan)
    {
        if (plan.ResourceChanges is not null)
        {
            return plan;
        }

        return IsPlan(plan) ? plan with { ResourceChanges = [] } : throw new TerraformPlanParseException(NotAPlan);
    }

    /// <summary>
    /// Checks whether a document without resource changes is a plan. State files have versions too, so at least one
    /// section that only plans have is required: a state file must not become a report that says "No changes". Check
    /// results do not count, because <c>terraform show -json</c> writes them for a state file too.
    /// </summary>
    /// <param name="plan">The document as read.</param>
    /// <returns><c>true</c> for a plan.</returns>
    private static bool IsPlan(TerraformPlan plan)
        => !string.IsNullOrEmpty(plan.FormatVersion)
           && !string.IsNullOrEmpty(plan.TerraformVersion)
           && (plan.HasPlannedValues
               || plan is not
               {
                   Configuration: null,
                   OutputChanges: null,
                   ResourceDrift: null,
                   RelevantAttributes: null,
                   PriorState: null,
                   ActionInvocations: null,
                   DeferredActionInvocations: null,
                   Applyable: null,
                   Complete: null,
                   Errored: null,
               });
}
