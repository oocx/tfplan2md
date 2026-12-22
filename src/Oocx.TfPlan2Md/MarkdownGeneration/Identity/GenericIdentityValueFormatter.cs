using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// The lowest-specificity value formatter: resolves standalone GUIDs and Conditional Access keywords in any attribute
/// of any resource. Attribute-specific formatters registered by providers keep priority.
/// </summary>
/// <remarks>
/// Ambiguous values return <c>null</c> (default formatting); the central helpers add their legend candidates.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
/// </remarks>
internal sealed class GenericIdentityValueFormatter : IDisplayValueFormatter
{
    /// <inheritdoc/>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        if (context.Identity is { } identity && KnownAfterApplyIdentityLabels.TryFormat(context.Value, context.AttributeName, identity) is { } named)
        {
            return named;
        }

        return Resolve(context) is { } resolution ? context.Identity!.NameDisplay(resolution) : null;
    }

    /// <inheritdoc/>
    public string? TryFormatDisplayValue(ServiceResolutionContext context)
        => Resolve(context) is { } resolution ? context.Identity!.FormatPlain(resolution) : null;

    /// <summary>
    /// Resolves the context value when presentation is active and the value is visible.
    /// </summary>
    /// <param name="context">The resolution context.</param>
    /// <returns>A resolved resolution, or <c>null</c>.</returns>
    private static IdentityResolution? Resolve(ServiceResolutionContext context)
    {
        if (context.Identity is not { IsActive: true } identity
            || string.IsNullOrWhiteSpace(context.Value)
            || SensitiveValueTokens.IsToken(context.Value))
        {
            return null;
        }

        var resolution = identity.Resolver.Resolve(new IdentityQuery(context.Value, context.AttributeName, context.IdentityResourceType));
        return resolution.Status == IdentityResolutionStatus.Resolved ? resolution : null;
    }
}
