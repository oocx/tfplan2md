using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers;

/// <summary>
/// Shared helpers for resource change processing used across provider factory implementations.
/// </summary>
internal static class ResourceChangeHelpers
{
    /// <summary>
    /// Resolves the JSON state object to use for summary generation based on the action.
    /// For delete and forget actions the <c>Before</c> state is used; all other actions use <c>After</c>.
    /// Falls back to whichever side is non-null when the preferred side is null. The state comes without its sensitive
    /// values, because summaries only display context and have no masking of their own
    /// (docs/issues/167-rendering-fixes/analysis.md, D4).
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="action">The normalized Terraform action (e.g. "create", "delete", "forget", "update").</param>
    /// <returns>The visible state object to use for summary generation.</returns>
    internal static object? ResolveVisibleState(ResourceChangeModel model, string action)
    {
        var state = action is TerraformActions.Delete or TerraformActions.Forget
            ? model.MaskedBeforeJson
            : model.MaskedAfterJson;
        return state ?? model.MaskedAfterJson ?? model.MaskedBeforeJson;
    }
}
