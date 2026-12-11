namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Carries provider, resource, attribute, and value data for service resolution.
/// </summary>
/// <remarks>
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
/// <param name="ProviderName">The provider name associated with the value being resolved.</param>
/// <param name="ResourceType">The Terraform resource type (if available).</param>
/// <param name="AttributeName">The attribute name (if available).</param>
/// <param name="Value">The attribute value (if available).</param>
internal sealed record ServiceResolutionContext(
    string? ProviderName,
    string? ResourceType,
    string? AttributeName,
    string? Value)
{
    /// <summary>
    /// Gets the run's identity services; set by <see cref="ValueFormatterRegistry"/> before formatters run, so every
    /// registered formatter can present resolved identities without constructor changes.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
    /// </summary>
    internal Identity.IdentityServices? Identity { get; init; }

    /// <summary>
    /// Gets the type of the resource that shows the value when <see cref="ResourceType"/> is not passed (icon lookup
    /// uses <see cref="ResourceType"/>); identity resolution needs it to keep a resource's own IDs raw.
    /// </summary>
    internal string? OwnerResourceType { get; init; }

    /// <summary>
    /// Gets the resource type identity resolution uses.
    /// </summary>
    internal string? IdentityResourceType => OwnerResourceType ?? ResourceType ?? Identity?.CurrentResourceType;
}
