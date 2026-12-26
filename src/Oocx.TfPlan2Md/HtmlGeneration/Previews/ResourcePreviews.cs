using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Links;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Previews;

/// <summary>
/// Finds the resource a name, ID or reference in the report belongs to, and collects one preview per such resource. All
/// links to the resource share the preview, which is written once at the end of the report.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
/// <param name="ids">The element ids.</param>
/// <param name="resources">Every resource of the plan.</param>
internal sealed class ResourcePreviews(ElementIds ids, IReadOnlyList<ResourceChangeModel> resources)
{
    /// <summary>The previews by the address of their resource.</summary>
    private readonly Dictionary<string, ResourcePreview> _byAddress = new(StringComparer.Ordinal);

    /// <summary>The previews in the order of first use.</summary>
    private readonly List<ResourcePreview> _previews = [];

    /// <summary>Gets the index of the plan's resources.</summary>
    internal PlanResourceIndex Index { get; } = new(resources);

    /// <summary>Gets the previews in the order of first use.</summary>
    internal IReadOnlyList<ResourcePreview> All => _previews;

    /// <summary>
    /// Returns the preview of a resource by its address.
    /// </summary>
    /// <param name="address">The full address.</param>
    /// <returns>The preview, or <c>null</c> when the plan has no such resource.</returns>
    internal ResourcePreview? ByAddress(string address) => Open(null, Index.ByAddress(address));

    /// <summary>
    /// Returns the preview of the resource with an ID.
    /// </summary>
    /// <param name="source">The resource that shows the ID, or <c>null</c> outside a card.</param>
    /// <param name="id">The shown ID.</param>
    /// <returns>The preview, or <c>null</c>.</returns>
    internal ResourcePreview? ById(ResourceChangeModel? source, string id) => Open(source, Index.ById(id));

    /// <summary>
    /// Returns the preview of the resource that a value known only after apply comes from.
    /// </summary>
    /// <param name="source">The resource that shows the value, or <c>null</c> outside a card.</param>
    /// <param name="reference">The configuration reference.</param>
    /// <returns>The preview, or <c>null</c>.</returns>
    internal ResourcePreview? ByReference(ResourceChangeModel? source, string reference)
        => source is null ? null : Open(source, Index.ByReference(source, reference));

    /// <summary>
    /// Returns the preview of the resource whose name an attribute shows. An equal name alone proves nothing, so the
    /// configuration of the attribute must reference the resource, and the resource must have the name.
    /// </summary>
    /// <param name="source">The resource that shows the name.</param>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The shown value.</param>
    /// <returns>The preview, or <c>null</c>.</returns>
    internal ResourcePreview? ByName(ResourceChangeModel source, string path, string? value)
        => !string.IsNullOrEmpty(value) && Index.ByConfiguration(source, path) is { } target && ResourceIdentifiers.Shows(target, value) ? Open(source, target) : null;

    /// <summary>
    /// Returns the preview of a resource, creating it on first use.
    /// </summary>
    /// <param name="source">The resource that shows the link.</param>
    /// <param name="target">The resource, or <c>null</c>.</param>
    /// <returns>The preview; <c>null</c> for no resource and for a link from a card to itself.</returns>
    private ResourcePreview? Open(ResourceChangeModel? source, ResourceChangeModel? target)
    {
        if (target is null || string.Equals(source?.Address, target.Address, StringComparison.Ordinal))
        {
            return null;
        }

        if (!_byAddress.TryGetValue(target.Address, out var preview))
        {
            preview = new ResourcePreview(target, ids.Next("rp"));
            _byAddress.Add(target.Address, preview);
            _previews.Add(preview);
        }

        return preview;
    }
}

/// <summary>
/// The preview of one resource, with what its links would otherwise show in popovers of their own.
/// </summary>
/// <param name="Target">The resource.</param>
/// <param name="Id">The popover's element id.</param>
internal sealed record ResourcePreview(ResourceChangeModel Target, string Id)
{
    /// <summary>Gets the references of values known only after apply.</summary>
    internal List<string> References { get; } = [];

    /// <summary>Gets the identities whose names the links show.</summary>
    internal List<DisplayIdentity> Identities { get; } = [];

    /// <summary>Gets the full resource IDs behind shortened links, with their readable form when the link leaves it out.</summary>
    internal Dictionary<string, DisplayValue?> ResourceIds { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Adds a reference.
    /// </summary>
    /// <param name="reference">The reference.</param>
    internal void AddReference(string reference)
    {
        if (!References.Contains(reference, StringComparer.Ordinal))
        {
            References.Add(reference);
        }
    }

    /// <summary>
    /// Adds an identity.
    /// </summary>
    /// <param name="identity">The identity.</param>
    internal void AddIdentity(DisplayIdentity identity)
    {
        if (!Identities.Exists(known => DisplayIdentity.SameRow(known, identity)))
        {
            Identities.Add(identity);
        }
    }

    /// <summary>
    /// Adds a full resource ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="readable">Its readable form, or <c>null</c> when the link shows it.</param>
    internal void AddResourceId(string id, DisplayValue? readable)
        => ResourceIds[id] = readable ?? ResourceIds.GetValueOrDefault(id);
}
