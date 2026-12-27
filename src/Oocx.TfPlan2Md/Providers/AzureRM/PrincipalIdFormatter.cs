using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM;

/// <summary>
/// Formats Azure principal identifiers with mapped display names.
/// </summary>
/// <remarks>
/// Related feature: docs/features/063-azure-display-enhancements/specification.md.
/// </remarks>
internal sealed class PrincipalIdFormatter : IValueFormatter
{
    /// <summary>
    /// Mapper used to resolve principal display names.
    /// </summary>
    private readonly IPrincipalMapper _principalMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrincipalIdFormatter"/> class.
    /// </summary>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    internal PrincipalIdFormatter(IPrincipalMapper principalMapper)
    {
        ArgumentNullException.ThrowIfNull(principalMapper);
        _principalMapper = principalMapper;
    }

    /// <summary>
    /// Attempts to format principal identifiers into mapped display names.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>Formatted principal name when resolved; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        var displayName = _principalMapper.GetName(context.Value, null, null);
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Equals(context.Value, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        _principalMapper.TryGetPrincipalType(context.Value, out var principalType);
        var icon = principalType switch
        {
            "ServicePrincipal" => "💻",
            "Group" => "👥",
            _ => "👤"
        };

        // Name only with a legend row when identity resolution is on (feature 147, decision R3).
        var resolved = context.Identity?.NameDisplay(icon, displayName, context.Value.Trim(), PrincipalMappingSources.ForType(principalType));
        if (resolved is not null)
        {
            return resolved;
        }

        var enriched = $"{icon}{MarkdownHelpers.NonBreakingSpace}{displayName} ({context.Value})";
        return DisplayValue.Code(enriched);
    }
}
