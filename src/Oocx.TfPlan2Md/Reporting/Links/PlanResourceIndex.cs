namespace Oocx.TfPlan2Md.Reporting.Links;

/// <summary>
/// Finds the resource of the plan that an address, a configuration reference or an ID belongs to.
/// </summary>
/// <remarks>
/// It only finds what the plan proves: a reference with several possible instances and an ID that two resources share
/// find nothing. IDs come from the masked states, so a sensitive ID never finds its resource (R7).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
internal sealed class PlanResourceIndex
{
    /// <summary>The resources by address; a deposed object never hides the current one.</summary>
    private readonly Dictionary<string, ResourceChangeModel> _byAddress = new(StringComparer.Ordinal);

    /// <summary>The only instance of each resource with an index, by the address without it; <c>null</c> for several.</summary>
    private readonly Dictionary<string, ResourceChangeModel?> _onlyInstance = new(StringComparer.Ordinal);

    /// <summary>The resources by ID; <c>null</c> for an ID that several resources have.</summary>
    private readonly Dictionary<string, ResourceChangeModel?> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="PlanResourceIndex"/> class.
    /// </summary>
    /// <param name="resources">Every resource of the plan, unchanged ones included.</param>
    internal PlanResourceIndex(IEnumerable<ResourceChangeModel> resources)
    {
        foreach (var resource in resources.Where(resource => string.IsNullOrWhiteSpace(resource.Deposed)))
        {
            if (!_byAddress.TryAdd(resource.Address, resource))
            {
                continue;
            }

            if (resource.ResourceInstanceSuffix is { Length: > 0 } suffix)
            {
                var address = resource.Address[..^suffix.Length];
                _onlyInstance[address] = _onlyInstance.ContainsKey(address) ? null : resource;
            }

            foreach (var id in ResourceIdentifiers.Of(resource.MaskedBeforeJson).Concat(ResourceIdentifiers.Of(resource.MaskedAfterJson)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                _byId[id] = _byId.ContainsKey(id) ? null : resource;
            }
        }
    }

    /// <summary>
    /// Finds a resource by its full address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The resource, or <c>null</c>.</returns>
    internal ResourceChangeModel? ByAddress(string address) => _byAddress.GetValueOrDefault(address);

    /// <summary>
    /// Finds a resource by one of its IDs.
    /// </summary>
    /// <param name="id">The ID, in any case.</param>
    /// <returns>The resource, or <c>null</c> when none or several have the ID.</returns>
    internal ResourceChangeModel? ById(string id) => _byId.GetValueOrDefault(id);

    /// <summary>
    /// Finds the resource a configuration reference names, such as <c>azurerm_subnet.app.id</c>.
    /// </summary>
    /// <param name="source">The resource whose configuration holds the reference.</param>
    /// <param name="reference">The reference, relative to the module of <paramref name="source"/> or with its module.</param>
    /// <returns>The resource, or <c>null</c> when the reference names none or one of several instances.</returns>
    internal ResourceChangeModel? ByReference(ResourceChangeModel source, string reference)
    {
        var module = string.IsNullOrEmpty(source.ModuleAddress) || reference.StartsWith("module.", StringComparison.Ordinal) ? string.Empty : source.ModuleAddress + ".";
        var segments = TerraformReference.Segments(reference);
        for (var count = segments.Count; count >= 2; count--)
        {
            var address = module + string.Join('.', segments.Take(count));
            if (_byAddress.TryGetValue(address, out var resource) || _onlyInstance.TryGetValue(address, out resource))
            {
                return resource;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the one resource that the configuration of an attribute references.
    /// </summary>
    /// <param name="source">The resource with the attribute.</param>
    /// <param name="attribute">The top-level attribute.</param>
    /// <returns>The resource, or <c>null</c> when the configuration references none or several.</returns>
    internal ResourceChangeModel? ByConfiguration(ResourceChangeModel source, string attribute)
    {
        if (!source.ConfigurationReferences.TryGetValue(attribute, out var references))
        {
            return null;
        }

        // Terraform lists a reference together with each of its prefixes: "a.b[0].id", "a.b[0]" and "a.b". Only the longest
        // names the instance.
        var targets = references.Where(reference => !references.Any(other => IsPrefix(reference, other))).Select(reference => ByReference(source, reference)).Distinct().ToList();
        return targets.Count == 1 ? targets[0] : null;
    }

    /// <summary>
    /// Returns whether a reference is the beginning of a longer one.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="other">The other reference.</param>
    /// <returns><c>true</c> when <paramref name="other"/> continues with an attribute or an instance key.</returns>
    private static bool IsPrefix(string reference, string other)
        => other.Length > reference.Length && other.StartsWith(reference, StringComparison.Ordinal) && other[reference.Length] is '.' or '[';
}
