using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Formats Azure tenant identifiers with mapped display names and icons.
/// </summary>
/// <remarks>
/// Applies tenant mapping enrichment for Azure provider attribute values.
/// Related feature: docs/features/065-tenant-display-mapping/specification.md.
/// </remarks>
internal sealed class TenantIdFormatter : IValueFormatter
{
    /// <summary>
    /// Mapper used to resolve tenant display names.
    /// </summary>
    private readonly AzureEntityMapper _entityMapper;

    /// <summary>
    /// Whether this instance is the GUID-value fallback registration, which leaves values to the generic identity
    /// formatter when identity resolution is on (feature 147).
    /// </summary>
    private readonly bool _isGuidFallback;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantIdFormatter"/> class.
    /// </summary>
    /// <param name="entityMapper">Mapper used to resolve tenant display names.</param>
    /// <param name="isGuidFallback">Whether this is the GUID-value fallback registration.</param>
    internal TenantIdFormatter(AzureEntityMapper entityMapper, bool isGuidFallback = false)
    {
        ArgumentNullException.ThrowIfNull(entityMapper);
        _entityMapper = entityMapper;
        _isGuidFallback = isGuidFallback;
    }

    /// <summary>
    /// Attempts to format tenant identifiers into mapped display names with icons.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>Formatted tenant label when resolved; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        if (_isGuidFallback && context.Identity is { IsActive: true })
        {
            return null;
        }

        if (context.Identity is { IsActive: true } identity && _entityMapper.TryGetTenantName(context.Value.Trim(), out var name))
        {
            return identity.NameDisplay(AzureLabelFormatter.TenantIcon, name, context.Value.Trim(), MarkdownGeneration.Identity.IdentitySourceLabels.Mapping("tenants"));
        }

        var displayName = _entityMapper.GetTenantDisplayName(context.Value);
        if (string.IsNullOrWhiteSpace(displayName)
            || displayName.Equals(context.Value, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var label = AzureLabelFormatter.FormatTenantLabel(displayName);
        return DisplayValue.Code(label);
    }
}
