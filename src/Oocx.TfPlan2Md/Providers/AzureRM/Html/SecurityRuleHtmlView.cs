using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Traffic;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an <c>azurerm_network_security_rule</c>: the traffic matrix of its security group, if the group has no
/// card of its own.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="plans">The security groups of the plan.</param>
internal sealed class SecurityRuleHtmlView(TrafficPlans plans) : IHtmlResourceView
{
    /// <inheritdoc/>
    public string ResourceType => SecurityPlan.RuleType;

    /// <inheritdoc/>
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
        => TrafficMatrixView.Prepare(context, plans, change) is { } write ? new HtmlResourceViewParts { WriteBeforeTable = write } : null;
}
