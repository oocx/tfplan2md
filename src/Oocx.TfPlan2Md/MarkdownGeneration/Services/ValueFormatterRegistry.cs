using System;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Resolves and executes value formatters in specificity order.
/// </summary>
/// <remarks>
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
internal sealed class ValueFormatterRegistry
{
    /// <summary>
    /// The underlying pattern-matching registry for value formatters.
    /// </summary>
    private readonly PatternMatchingRegistry<IValueFormatter> _registry = new();

    /// <summary>
    /// Gets or sets the run's identity services, passed to every formatter through the resolution context.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
    /// </summary>
    internal Identity.IdentityServices? Identity { get; set; }

    /// <summary>
    /// Registers a value formatter with its match pattern.
    /// </summary>
    /// <param name="pattern">The match pattern that determines applicability.</param>
    /// <param name="formatter">The formatter to register.</param>
    public void Register(MatchPattern pattern, IValueFormatter formatter)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(formatter);

        _registry.Register(pattern, formatter);
    }

    /// <summary>
    /// Attempts to format a value by returning the first non-null result from registered formatters.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>A formatted string when handled; otherwise null.</returns>
    public string? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _registry.TryResolveFirst(WithIdentity(context), static (formatter, ctx) => formatter.TryFormat(ctx));
    }

    /// <summary>
    /// Formats a value in the formats from before feature 147: no name-only cells and no markers. Used for text
    /// that is out of the feature's scope, such as plain-text resource summaries.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>A formatted string when handled; otherwise null.</returns>
    public string? TryFormatWithoutIdentity(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _registry.TryResolveFirst(context with { Identity = null }, static (formatter, ctx) => formatter.TryFormat(ctx));
    }

    /// <summary>
    /// Returns the legend marker of a value that stays raw because it is ambiguous, so the central formatting helpers
    /// can append it to the default text; <c>null</c> for every other value.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
    /// </summary>
    /// <param name="context">The resolution context.</param>
    /// <returns>The marker, or <c>null</c>.</returns>
    internal string? TryGetIdentityMarker(ServiceResolutionContext context)
    {
        if (Identity is not { IsActive: true } identity || string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        var resolution = identity.Resolver.Resolve(new Identity.IdentityQuery(context.Value, context.AttributeName, context.IdentityResourceType));
        return identity.AmbiguityMarker(resolution);
    }

    /// <summary>
    /// Returns the resolved name that the table cell of a value shows. The formatter that writes the cell decides, so
    /// every other presentation of the value agrees with the cell.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Presentation rules).
    /// </summary>
    /// <param name="context">The resolution context of the cell.</param>
    /// <returns>The name, or <c>null</c> when the cell does not consist of one resolved name or resolution is off.</returns>
    internal Identity.IdentityName? TryResolveName(ServiceResolutionContext context)
    {
        if (Identity is not { IsActive: true } identity || string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        var cell = TryFormat(context);
        return cell is not null && identity.LastTableName is { } name && string.Equals(cell, name.ToTableCell(), StringComparison.Ordinal)
            ? name
            : null;
    }

    /// <summary>
    /// Adds the identity services to a context.
    /// </summary>
    private ServiceResolutionContext WithIdentity(ServiceResolutionContext context)
        => Identity is null || context.Identity is not null ? context : context with { Identity = Identity };

    /// <summary>
    /// Attempts to return the short plain-text display value of a value, such as the icon and display name of a mapped
    /// principal without its identifier. The formatter that would format the value decides: when it cannot provide a
    /// display value, the result is <c>null</c>.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>The display value when available; otherwise <c>null</c>.</returns>
    public string? TryFormatDisplayValue(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var resolution = _registry.TryResolveFirst(WithIdentity(context), static (formatter, ctx) =>
            string.IsNullOrWhiteSpace(formatter.TryFormat(ctx))
                ? null
                : new DisplayResolution((formatter as IDisplayValueFormatter)?.TryFormatDisplayValue(ctx)));
        return string.IsNullOrWhiteSpace(resolution?.DisplayValue) ? null : resolution.DisplayValue;
    }

    /// <summary>
    /// Holds the display value of the formatter that handled a value; <c>null</c> when it has none.
    /// </summary>
    /// <param name="DisplayValue">The display value, or <c>null</c>.</param>
    private sealed record DisplayResolution(string? DisplayValue);
}
