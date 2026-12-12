namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Represents a single icon rule loaded from JSON configuration.
/// </summary>
/// <remarks>
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
internal sealed record IconRule
{
    /// <summary>
    /// Gets the provider regex pattern, or null to match all providers.
    /// </summary>
    /// <value>The provider pattern.</value>
    public string? ProviderPattern { get; init; }

    /// <summary>
    /// Gets the resource type regex pattern, or null to match all resource types.
    /// </summary>
    /// <value>The resource type pattern.</value>
    public string? ResourceTypePattern { get; init; }

    /// <summary>
    /// Gets the attribute name regex pattern, or null to match all attributes.
    /// </summary>
    /// <value>The attribute name pattern.</value>
    public string? AttributeNamePattern { get; init; }

    /// <summary>
    /// Gets the value regex pattern, or null to match all values.
    /// </summary>
    /// <value>The value pattern.</value>
    public string? ValuePattern { get; init; }

    /// <summary>
    /// Gets the icon value to return when the rule matches.
    /// </summary>
    /// <value>The icon value.</value>
    public string? Icon { get; init; }
}
