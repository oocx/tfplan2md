using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// One managed resource of the refreshed <c>prior_state</c>.
/// </summary>
/// <param name="Address">The Terraform address, including any module path.</param>
/// <param name="Type">The Terraform resource type.</param>
/// <param name="Values">The resource's attribute values (always a JSON object).</param>
/// <param name="SensitiveValues">The resource's <c>sensitive_values</c> map, or <c>null</c> when absent.</param>
internal sealed record PriorStateResource(string Address, string Type, JsonElement Values, JsonElement? SensitiveValues);

/// <summary>
/// Indexes the managed resources of the plan's refreshed <c>prior_state</c> by type, across the root module and every
/// child module. The walk is defensive: any unexpected shape is skipped, never thrown, because missing or partial
/// <c>prior_state</c> content must never fail a report.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 2).
/// </summary>
internal sealed class PriorStateIndex
{
    /// <summary>
    /// The indexed resources by type, each list ordered by address.
    /// </summary>
    private readonly Dictionary<string, List<PriorStateResource>> _resourcesByType;

    /// <summary>
    /// Initializes a new instance of the <see cref="PriorStateIndex"/> class.
    /// </summary>
    private PriorStateIndex(Dictionary<string, List<PriorStateResource>> resourcesByType) => _resourcesByType = resourcesByType;

    /// <summary>
    /// Builds the index from the plan's <c>prior_state</c>.
    /// </summary>
    /// <param name="priorState">The <c>prior_state</c> element, or <c>null</c> when the plan has none.</param>
    /// <returns>The index; empty when <c>prior_state</c> is missing or malformed.</returns>
    internal static PriorStateIndex Build(JsonElement? priorState)
    {
        var resources = new List<PriorStateResource>();
        if (priorState is { ValueKind: JsonValueKind.Object } state
            && TryGetObject(state, "values", out var values)
            && TryGetObject(values, "root_module", out var rootModule))
        {
            CollectModule(rootModule, resources);
        }

        var byType = resources
            .GroupBy(resource => resource.Type, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(resource => resource.Address, StringComparer.Ordinal).ToList(),
                StringComparer.Ordinal);
        return new PriorStateIndex(byType);
    }

    /// <summary>
    /// Gets the managed resources of one type, ordered by address.
    /// </summary>
    /// <param name="type">The Terraform resource type.</param>
    /// <returns>The resources; empty when the state has none of this type.</returns>
    internal IReadOnlyList<PriorStateResource> ResourcesOfType(string type)
        => _resourcesByType.TryGetValue(type, out var resources) ? resources : [];

    /// <summary>
    /// Collects the resources of one module and, recursively, of its child modules.
    /// </summary>
    private static void CollectModule(JsonElement module, List<PriorStateResource> resources)
    {
        if (TryGetArray(module, "resources", out var moduleResources))
        {
            foreach (var resource in moduleResources.EnumerateArray())
            {
                if (TryReadResource(resource, out var indexed))
                {
                    resources.Add(indexed);
                }
            }
        }

        if (TryGetArray(module, "child_modules", out var childModules))
        {
            foreach (var child in childModules.EnumerateArray().Where(child => child.ValueKind == JsonValueKind.Object))
            {
                CollectModule(child, resources);
            }
        }
    }

    /// <summary>
    /// Reads one state resource; only managed resources with a string address and type and object values qualify.
    /// </summary>
    private static bool TryReadResource(JsonElement resource, out PriorStateResource indexed)
    {
        indexed = null!;
        if (resource.ValueKind != JsonValueKind.Object
            || !TryGetString(resource, "mode", out var mode) || mode != "managed"
            || !TryGetString(resource, "address", out var address)
            || !TryGetString(resource, "type", out var type)
            || !TryGetObject(resource, "values", out var values))
        {
            return false;
        }

        JsonElement? sensitiveValues = resource.TryGetProperty("sensitive_values", out var sensitive) ? sensitive : null;
        indexed = new PriorStateResource(address, type, values, sensitiveValues);
        return true;
    }

    /// <summary>
    /// Gets an object-valued property.
    /// </summary>
    private static bool TryGetObject(JsonElement element, string name, out JsonElement value)
        => element.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;

    /// <summary>
    /// Gets an array-valued property.
    /// </summary>
    private static bool TryGetArray(JsonElement element, string name, out JsonElement value)
        => element.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Array;

    /// <summary>
    /// Gets a string-valued property.
    /// </summary>
    private static bool TryGetString(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString()!;
        return true;
    }
}
