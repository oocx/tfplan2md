using System;
using Oocx.TfPlan2Md.Reporting.Values;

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
    /// <returns>A display value when handled; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _registry.TryResolveFirst(WithIdentity(context), static (formatter, ctx) => formatter.TryFormat(ctx));
    }

    /// <summary>
    /// Formats a value in the formats from before feature 147: no name-only cells and no legend entries. Used for text
    /// that is out of the feature's scope, such as plain-text resource summaries.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>A display value when handled; otherwise null.</returns>
    public DisplayValue? TryFormatWithoutIdentity(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _registry.TryResolveFirst(context with { Identity = null }, static (formatter, ctx) => formatter.TryFormat(ctx));
    }

    /// <summary>
    /// Attempts to format a value as a markdown table cell.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>The cell text when handled; otherwise <c>null</c>.</returns>
    internal string? TryFormatTable(ServiceResolutionContext context)
        => TryFormat(context) is { } display ? Helpers.DisplayValueMarkdown.TableCell(display, Identity?.Markers) : null;

    /// <summary>
    /// Returns the legend candidates of a value that stays raw because it is ambiguous, so the central formatting
    /// helpers can add them to the default text; <c>null</c> for every other value.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
    /// </summary>
    /// <param name="context">The resolution context.</param>
    /// <returns>The reference, or <c>null</c>.</returns>
    internal DisplayIdentityReference? AmbiguousIdentity(ServiceResolutionContext context)
    {
        if (Identity is not { IsActive: true } identity || string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        var resolution = identity.Resolver.Resolve(new Identity.IdentityQuery(context.Value, context.AttributeName, context.IdentityResourceType));
        return identity.AmbiguityReference(resolution);
    }

    /// <summary>
    /// Returns the resolved name that the table cell of a value shows. The formatter that writes the cell decides, so
    /// every other presentation of the value agrees with the cell.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Presentation rules).
    /// </summary>
    /// <param name="context">The resolution context of the cell.</param>
    /// <returns>The name with its identity, or <c>null</c> when the cell does not consist of one resolved name or
    /// resolution is off.</returns>
    internal DisplayPart? TryResolveName(ServiceResolutionContext context)
        => Identity is { IsActive: true } && !string.IsNullOrWhiteSpace(context.Value)
            && TryFormat(context) is { Parts: [{ IsName: true, IsVerbatimInMarkdown: false, Identity.Name: not null } name] }
            ? name
            : null;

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
            formatter.TryFormat(ctx) is not { IsBlank: false }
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
