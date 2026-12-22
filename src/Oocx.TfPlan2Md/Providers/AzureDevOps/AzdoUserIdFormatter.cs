using System;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps;

/// <summary>
/// Formats Azure DevOps user identifiers with mapped display names.
/// </summary>
/// <remarks>
/// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
/// </remarks>
internal sealed class AzdoUserIdFormatter : IDisplayValueFormatter
{
    /// <summary>
    /// Mapper used to resolve Azure DevOps user display names.
    /// </summary>
    private readonly AzdoUserMapper _userMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzdoUserIdFormatter"/> class.
    /// </summary>
    /// <param name="userMapper">Mapper used for user name resolution.</param>
    internal AzdoUserIdFormatter(AzdoUserMapper userMapper)
    {
        ArgumentNullException.ThrowIfNull(userMapper);
        _userMapper = userMapper;
    }

    /// <summary>
    /// Attempts to format Azure DevOps user identifiers into mapped display names.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>Formatted user name when resolved; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return AzdoFormatterHelper.TryFormat(context.Value, _userMapper.GetName, "👤", context.Identity, "azdoUsers");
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
        return AzdoFormatterHelper.TryFormatDisplayValue(context.Value, _userMapper.GetName, "👤", context.Identity, "azdoUsers");
    }
}
