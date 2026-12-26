using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Reporting;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Builds plans with drift on parent collections and a refreshed <c>prior_state</c> holding child resources, and builds
/// them through the command-line composition so every provider relationship is registered.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (Test Plan).
/// </summary>
internal static class DriftClassificationTestSupport
{
    internal const string Nbsp = "\u00A0";

    internal const string Rg = "rg-net";

    /// <summary>
    /// Builds a state resource entry for <c>prior_state.values.root_module.resources</c>.
    /// </summary>
    internal static string State(string address, string type, string valuesJson, string? sensitiveValues = null)
    {
        var name = address[(address.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
        var sensitive = sensitiveValues is null ? string.Empty : $",\"sensitive_values\":{sensitiveValues}";
        return $"{{\"address\":{JsonSerializer.Serialize(address)},\"mode\":\"managed\",\"type\":\"{type}\",\"name\":\"{name}\",\"values\":{valuesJson}{sensitive}}}";
    }

    /// <summary>
    /// Builds a plan with drift, optional planned changes and a prior state with root and child module resources.
    /// </summary>
    internal static string Plan(IEnumerable<Resource> drift, IEnumerable<string>? state = null, IEnumerable<Resource>? changes = null, IEnumerable<string>? childModuleState = null)
    {
        var plan = PlanJson(changes ?? [], drift);
        var builder = new StringBuilder(plan[..^1]);
        builder.Append(",\"prior_state\":{\"format_version\":\"1.0\",\"values\":{\"root_module\":{\"resources\":[")
            .AppendJoin(',', state ?? [])
            .Append(']');
        if (childModuleState is not null)
        {
            builder.Append(",\"child_modules\":[{\"address\":\"module.network\",\"resources\":[").AppendJoin(',', childModuleState).Append("]}]");
        }

        return builder.Append("}}}}").ToString();
    }

    /// <summary>
    /// Builds the model and Markdown the way the command line does.
    /// </summary>
    internal static (ReportModel Model, string Markdown) Build(string planJson, params string[] args)
        => RenderWithCliDefaults(planJson, ["--hide-metadata", .. args]);

    /// <summary>
    /// Builds a route JSON object.
    /// </summary>
    internal static string RouteJson(string name, string nextHop = "10.0.0.4", string prefix = "10.250.0.0/24")
        => $"{{\"name\":\"{name}\",\"address_prefix\":\"{prefix}\",\"next_hop_type\":\"VirtualAppliance\",\"next_hop_in_ip_address\":\"{nextHop}\"}}";

    /// <summary>
    /// Builds a route table drift resource.
    /// </summary>
    internal static Resource RouteTable(string address, string[] beforeRoutes, string[] afterRoutes, string name = "rt", string rg = Rg, string? extraBefore = null, string? extraAfter = null)
        => Res(["update"],
            $"{{\"name\":\"{name}\",\"resource_group_name\":\"{rg}\",\"route\":[{string.Join(',', beforeRoutes)}]{extraBefore}}}",
            $"{{\"name\":\"{name}\",\"resource_group_name\":\"{rg}\",\"route\":[{string.Join(',', afterRoutes)}]{extraAfter}}}",
            address, "azurerm_route_table");

    /// <summary>
    /// Builds a managed <c>azurerm_route</c> state entry.
    /// </summary>
    internal static string RouteState(string address, string name, string table = "rt", string nextHop = "10.0.0.4", string rg = Rg, string prefix = "10.250.0.0/24")
        => State(address, "azurerm_route",
            $"{{\"name\":\"{name}\",\"route_table_name\":\"{table}\",\"resource_group_name\":\"{rg}\",\"address_prefix\":\"{prefix}\",\"next_hop_type\":\"VirtualAppliance\",\"next_hop_in_ip_address\":\"{nextHop}\"}}");

    /// <summary>
    /// Builds a security rule JSON object.
    /// </summary>
    internal static string RuleJson(string name, int priority = 100, string access = "Allow")
        => $"{{\"name\":\"{name}\",\"priority\":{priority},\"direction\":\"Inbound\",\"access\":\"{access}\",\"protocol\":\"*\",\"source_address_prefix\":\"*\",\"destination_port_range\":\"*\"}}";

    /// <summary>
    /// Builds an NSG drift resource.
    /// </summary>
    internal static Resource Nsg(string address, string[] beforeRules, string[] afterRules, string name = "nsg")
        => Res(["update"],
            $"{{\"name\":\"{name}\",\"resource_group_name\":\"{Rg}\",\"security_rule\":[{string.Join(',', beforeRules)}]}}",
            $"{{\"name\":\"{name}\",\"resource_group_name\":\"{Rg}\",\"security_rule\":[{string.Join(',', afterRules)}]}}",
            address, "azurerm_network_security_group");

    /// <summary>
    /// Builds a managed <c>azurerm_network_security_rule</c> state entry.
    /// </summary>
    internal static string RuleState(string address, string name, string nsg = "nsg", int priority = 100, string access = "Allow")
        => State(address, "azurerm_network_security_rule",
            $"{{\"name\":\"{name}\",\"network_security_group_name\":\"{nsg}\",\"resource_group_name\":\"{Rg}\",\"priority\":{priority},\"direction\":\"Inbound\",\"access\":\"{access}\",\"protocol\":\"*\",\"source_address_prefix\":\"*\",\"destination_port_range\":\"*\"}}");
}
