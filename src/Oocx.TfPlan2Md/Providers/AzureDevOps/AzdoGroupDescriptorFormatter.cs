using System;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps;

/// <summary>
/// Formats Azure DevOps group descriptors with mapped display names.
/// </summary>
/// <remarks>
/// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
/// </remarks>
internal sealed class AzdoGroupDescriptorFormatter : IDisplayValueFormatter
{
    /// <summary>
    /// Mapper used to resolve Azure DevOps group display names.
    /// </summary>
    private readonly AzdoGroupMapper _groupMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzdoGroupDescriptorFormatter"/> class.
    /// </summary>
    /// <param name="groupMapper">Mapper used for group name resolution.</param>
    internal AzdoGroupDescriptorFormatter(AzdoGroupMapper groupMapper)
    {
        ArgumentNullException.ThrowIfNull(groupMapper);
        _groupMapper = groupMapper;
    }

    /// <summary>
    /// Attempts to format Azure DevOps group descriptors into mapped display names.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>Formatted group name when resolved; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return AzdoFormatterHelper.TryFormat(context.Value, _groupMapper.GetName, "👥", context.Identity, "azdoGroups");
    }

    /// <summary>
    /// Attempts to resolve the identifier into its display value (icon and display name, without the identifier).
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>The display value when resolved; otherwise null.</returns>
    public string? TryFormatDisplayValue(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return AzdoFormatterHelper.TryFormatDisplayValue(context.Value, _groupMapper.GetName, "👥", context.Identity, "azdoGroups");
    }
}
