using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;
using Oocx.TfPlan2Md.Providers.Shared.Html;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Payloads;

namespace Oocx.TfPlan2Md.Providers.MsGraph.Html;

/// <summary>
/// The HTML view of a Microsoft Graph resource: the request body and the output as payload sections, then the provider
/// settings as facts, as the markdown report's "Provider settings" section.
/// </summary>
/// <remarks>
/// The kind, display name and state of the object are on the summary line. A setting that changes stays in the attribute
/// table with both values; the view claims only what it shows (ADR-013).
/// Related features: docs/features/146-generic-resource-review-clarity, docs/features/171-html-output/architecture.md
/// (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="resourceType">The Terraform resource type.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the payload model, the provider settings and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class MsGraphHtmlView(string resourceType) : IHtmlResourceView
{
    /// <summary>The request body.</summary>
    private const string Body = "body";

    /// <summary>The provider settings with their labels, in the order of the markdown section.</summary>
    private static readonly (string Attribute, string Label)[] Settings =
    [
        ("api_version", "API version"),
        ("url", "URL"),
        ("ignore_missing_property", "Ignore missing property"),
    ];

    /// <summary>The payload attributes with their headings.</summary>
    private static readonly (string Attribute, string Heading)[] Payloads =
    [
        (Body, "Body"),
        ("output", "Output values"),
    ];

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var sections = Payloads
            .Select(payload => (payload.Heading, Payload: JsonPayloadBuilder.Build(change, change, payload.Attribute, stripPropertiesPrefix: false)))
            .ToList();
        var settings = SettingFacts(change);
        var claimed = new HashSet<AttributeChangeModel>(sections.SelectMany(section => section.Payload.Claimed), ReferenceEqualityComparer.Instance);
        claimed.UnionWith(settings.Select(setting => setting.Row));

        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            WriteBeforeTable = context.Insights.Options.ConditionalAccessFlow && ReadPolicy(change) is { } policy ? report => PolicyFlowView.Write(report, policy) : null,
            WriteAfterTable = report =>
            {
                foreach (var (heading, payload) in sections)
                {
                    JsonPayloadView.Write(report, payload, heading, hasOtherSection: false);
                }

                WriteSettings(report, change, settings);
            },
        };
    }

    /// <summary>
    /// Reads a Conditional Access policy. <c>msgraph_update_resource</c> can have a part of one, which would be misleading
    /// as a flow, because it does not say what the rest of the policy is.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The policy, or <c>null</c> for another resource.</returns>
    internal static PolicyFlow? ReadPolicy(ResourceChangeModel change)
        => string.Equals(change.Type, "msgraph_resource", StringComparison.OrdinalIgnoreCase)
            && MsGraphObjectKinds.Resolve((change.MaskedAfterJson ?? change.MaskedBeforeJson) as System.Text.Json.JsonElement?) == MsGraphObjectKinds.ConditionalAccessPolicy
                ? PolicyFlow.Read(change, isGraph: true)
                : null;

    /// <summary>
    /// Returns the settings that have one value: the ones the report set aside from the diff, and those of a destroyed
    /// object.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The settings.</returns>
    private static List<(string Attribute, string Label, string Value, AttributeChangeModel Row)> SettingFacts(ResourceChangeModel change)
    {
        var destroyed = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var rows = destroyed ? change.AttributeChanges : change.SecondaryAttributeChanges;
        var facts = new List<(string, string, string, AttributeChangeModel)>();
        foreach (var (attribute, label) in Settings)
        {
            var row = rows.FirstOrDefault(candidate => string.Equals(candidate.Name, attribute, StringComparison.Ordinal));
            var value = destroyed ? row?.Before : row?.After ?? row?.Before;
            if (row is { IsLarge: false } && !string.IsNullOrEmpty(value))
            {
                facts.Add((attribute, label, value, row));
            }
        }

        return facts;
    }

    /// <summary>
    /// Writes the provider settings.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="settings">The settings.</param>
    private static void WriteSettings(HtmlReportContext context, ResourceChangeModel change, List<(string Attribute, string Label, string Value, AttributeChangeModel Row)> settings)
    {
        if (settings.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("p").Element("strong", "Provider settings").End();
        html.Start("dl", "rule-header");
        foreach (var (attribute, label, value, row) in settings)
        {
            html.Start("div").Element("dt", label).Start("dd");
            FactValueView.Write(context, change, attribute, value);
            ElementTableView.WriteMarkers(context, change, [row]);
            html.End().End();
        }

        html.End();
    }
}
