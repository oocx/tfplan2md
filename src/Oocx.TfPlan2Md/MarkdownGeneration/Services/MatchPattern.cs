using System;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Defines pattern-based matching rules for provider, resource, attribute, and value dimensions.
/// </summary>
/// <remarks>
/// The patterns use the subset of regular expression syntax that <see cref="TextPattern"/> supports.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
internal sealed class MatchPattern
{
    /// <summary>
    /// Weight used for provider name specificity.
    /// </summary>
    private const int ProviderPriority = 1;
    /// <summary>
    /// Weight used for resource type specificity.
    /// </summary>
    private const int ResourceTypePriority = 2;
    /// <summary>
    /// Weight used for attribute name specificity.
    /// </summary>
    private const int AttributeNamePriority = 4;
    /// <summary>
    /// Weight used for value specificity.
    /// </summary>
    private const int ValuePriority = 8;

    /// <summary>
    /// Initializes a new instance of the <see cref="MatchPattern"/> class.
    /// </summary>
    /// <param name="providerPattern">Regex for provider names or null to match all.</param>
    /// <param name="resourceTypePattern">Regex for resource types or null to match all.</param>
    /// <param name="attributeNamePattern">Regex for attribute names or null to match all.</param>
    /// <param name="valuePattern">Regex for attribute values or null to match all.</param>
    public MatchPattern(
        string? providerPattern,
        string? resourceTypePattern,
        string? attributeNamePattern,
        string? valuePattern)
    {
        ProviderPattern = CompilePattern(providerPattern, "provider");
        ResourceTypePattern = CompilePattern(resourceTypePattern, "resource type");
        AttributeNamePattern = CompilePattern(attributeNamePattern, "attribute name");
        ValuePattern = CompilePattern(valuePattern, "value");

        (Specificity, DimensionPriority) = ComputeSpecificityAndPriority();
    }

    /// <summary>
    /// Gets the compiled provider regex, or null when matching all providers.
    /// </summary>
    /// <value>The provider regex or null for wildcard matching.</value>
    public TextPattern? ProviderPattern { get; }

    /// <summary>
    /// Gets the compiled resource type regex, or null when matching all resource types.
    /// </summary>
    /// <value>The resource type regex or null for wildcard matching.</value>
    public TextPattern? ResourceTypePattern { get; }

    /// <summary>
    /// Gets the compiled attribute name regex, or null when matching all attributes.
    /// </summary>
    /// <value>The attribute name regex or null for wildcard matching.</value>
    public TextPattern? AttributeNamePattern { get; }

    /// <summary>
    /// Gets the compiled value regex, or null when matching all values.
    /// </summary>
    /// <value>The value regex or null for wildcard matching.</value>
    public TextPattern? ValuePattern { get; }

    /// <summary>
    /// Gets the specificity score based on the number of non-null patterns.
    /// </summary>
    /// <value>The count of non-null patterns across all dimensions.</value>
    public int Specificity { get; }

    /// <summary>
    /// Gets the dimension priority score used for tie-breaking between patterns.
    /// </summary>
    /// <value>The weighted priority score for non-null patterns.</value>
    public int DimensionPriority { get; }

    /// <summary>
    /// Determines whether the pattern of the provider matches.
    /// </summary>
    /// <param name="providerName">The name of the provider.</param>
    /// <returns>True when the pattern matches; otherwise, false.</returns>
    internal bool IsProviderMatch(string? providerName) => Matches(ProviderPattern, providerName);

    /// <summary>
    /// Determines whether the patterns of the resource type and the attribute name match.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>True when both patterns match; otherwise, false.</returns>
    internal bool IsNameMatch(ServiceResolutionContext context)
        => Matches(AttributeNamePattern, context.AttributeName) && Matches(ResourceTypePattern, context.ResourceType);

    /// <summary>
    /// Determines whether the pattern of the value matches.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>True when the pattern matches; otherwise, false.</returns>
    internal bool IsValueMatch(ServiceResolutionContext context) => Matches(ValuePattern, context.Value);

    /// <summary>
    /// Compares how specific two patterns are: the number of patterns decides, then their weights.
    /// </summary>
    /// <param name="other">The pattern to compare with.</param>
    /// <returns>A positive number when this pattern is more specific, zero when both are equal.</returns>
    internal int CompareTo(MatchPattern other)
        => (Specificity, DimensionPriority).CompareTo((other.Specificity, other.DimensionPriority));

    /// <summary>
    /// Compiles a regex pattern, throwing a registration exception when invalid.
    /// </summary>
    /// <param name="pattern">The regex pattern or null to disable matching.</param>
    /// <param name="patternName">The friendly name of the pattern for error messages.</param>
    /// <returns>The compiled regex or null when no pattern is supplied.</returns>
    private static TextPattern? CompilePattern(string? pattern, string patternName)
    {
        if (pattern is null)
        {
            return null;
        }

        try
        {
            return new TextPattern(pattern);
        }
        catch (ArgumentException ex)
        {
            throw new ServiceRegistrationException($"Invalid {patternName} regex pattern: '{pattern}'.", ex);
        }
    }

    /// <summary>
    /// Evaluates whether a value matches a regex pattern, honoring wildcard behavior.
    /// </summary>
    /// <param name="pattern">The compiled regex pattern or null for wildcard.</param>
    /// <param name="value">The value to match.</param>
    /// <returns>True when the value matches the pattern or the pattern is null.</returns>
    private static bool Matches(TextPattern? pattern, string? value)
    {
        if (pattern is null)
        {
            return true;
        }

        if (value is null)
        {
            return false;
        }

        return pattern.IsMatch(value);
    }

    /// <summary>
    /// Computes both the specificity score and dimension priority score in a single pass over the four pattern dimensions.
    /// </summary>
    /// <remarks>
    /// Combining both calculations avoids iterating the same set of nullable properties twice,
    /// replacing the former <c>CountSpecificity</c> and <c>CalculateDimensionPriority</c> methods.
    /// </remarks>
    /// <returns>A tuple of (specificity, dimensionPriority).</returns>
    private (int Specificity, int DimensionPriority) ComputeSpecificityAndPriority()
    {
        var specificity = 0;
        var priority = 0;

        if (ProviderPattern is not null)
        {
            specificity++;
            priority += ProviderPriority;
        }

        if (ResourceTypePattern is not null)
        {
            specificity++;
            priority += ResourceTypePriority;
        }

        if (AttributeNamePattern is not null)
        {
            specificity++;
            priority += AttributeNamePriority;
        }

        if (ValuePattern is not null)
        {
            specificity++;
            priority += ValuePriority;
        }

        return (specificity, priority);
    }
}

