using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Represents the JSON document containing icon rules.
/// </summary>
/// <remarks>
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
internal sealed record IconRulesModel
{
    /// <summary>
    /// Gets the list of icon rules.
    /// </summary>
    /// <value>The icon rules defined in the configuration file.</value>
    public List<IconRule>? Rules { get; init; }
}
