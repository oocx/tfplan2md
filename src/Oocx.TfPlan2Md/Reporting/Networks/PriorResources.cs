using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// A resource or a data source in the state before the plan.
/// </summary>
/// <param name="Address">The Terraform address.</param>
/// <param name="Type">The type.</param>
/// <param name="IsData">Whether it is a data source.</param>
/// <param name="State">The state.</param>
internal sealed record PriorResource(string Address, string Type, bool IsData, StateNode State);

/// <summary>
/// Lists all resources and data sources in the state before the plan.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </summary>
internal static class PriorResources
{
    /// <summary>
    /// Lists the resources of all modules.
    /// </summary>
    /// <param name="priorState">The state, or <c>null</c>.</param>
    /// <returns>The resources.</returns>
    internal static IEnumerable<PriorResource> Of(JsonElement? priorState)
        => priorState is { ValueKind: JsonValueKind.Object } state
            && state.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Object
            && values.TryGetProperty("root_module", out var root)
                ? OfModule(root)
                : [];

    private static IEnumerable<PriorResource> OfModule(JsonElement module)
    {
        foreach (var resource in Items(module, "resources"))
        {
            if (Text(resource, "address") is { } address && Text(resource, "type") is { } type
                && resource.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Object)
            {
                yield return new PriorResource(address, type, Text(resource, "mode") == "data", StateNode.Of(values, resource.TryGetProperty("sensitive_values", out var marks) ? marks : null));
            }
        }

        foreach (var resource in Items(module, "child_modules").SelectMany(OfModule))
        {
            yield return resource;
        }
    }

    private static IEnumerable<JsonElement> Items(JsonElement module, string name)
        => module.ValueKind == JsonValueKind.Object && module.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)
            : [];

    private static string? Text(JsonElement resource, string name)
        => resource.TryGetProperty(name, out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
}
