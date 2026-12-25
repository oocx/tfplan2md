namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Says what a failing action does to the run.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 4).</remarks>
internal static class ActionFailureText
{
    /// <summary>The prefix of the values as Terraform writes them, such as <c>ActionOnFailureTaint</c>.</summary>
    private const string Prefix = "ActionOnFailure";

    /// <summary>
    /// Returns the effect of a failing action.
    /// </summary>
    /// <param name="onFailure">The value in the plan.</param>
    /// <returns>The text, the value itself when it is not known, or <c>null</c> for the default: the run stops.</returns>
    internal static string? For(string? onFailure)
    {
        var value = onFailure?.StartsWith(Prefix, StringComparison.Ordinal) == true ? onFailure[Prefix.Length..] : onFailure;
        return value?.ToLowerInvariant() switch
        {
            null or "" or "halt" => null,
            "taint" => "Stop and mark the resource as tainted",
            "continue" => "Show a warning and continue",
            _ => onFailure,
        };
    }
}
