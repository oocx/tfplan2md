using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;
using Oocx.TfPlan2Md.Providers.Shared.Html;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Html;

/// <summary>
/// Shows <c>azuread_conditional_access_policy</c> step by step above its attributes.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
internal sealed class ConditionalAccessPolicyHtmlView : IHtmlResourceView
{
    /// <inheritdoc/>
    public string ResourceType => "azuread_conditional_access_policy";

    /// <inheritdoc/>
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
        => context.Insights.Options.ConditionalAccessFlow && ReadPolicy(change) is { } policy
            ? new HtmlResourceViewParts { WriteBeforeTable = report => PolicyFlowView.Write(report, policy) }
            : null;

    /// <summary>
    /// Reads a policy.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The policy, or <c>null</c> for another resource.</returns>
    internal static PolicyFlow? ReadPolicy(ResourceChangeModel change)
        => string.Equals(change.Type, "azuread_conditional_access_policy", StringComparison.OrdinalIgnoreCase) ? PolicyFlow.Read(change, isGraph: false) : null;
}
