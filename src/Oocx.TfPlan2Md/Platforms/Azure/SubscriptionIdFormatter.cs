using System;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Shows a mapped <c>subscription_id</c> as <c>🔑 Name</c> with a legend row while identity resolution is active; in
/// every other case the semantic formatting from before feature 147 applies.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3).
/// </summary>
internal sealed class SubscriptionIdFormatter : IValueFormatter
{
    /// <summary>The entity mapper.</summary>
    private readonly AzureEntityMapper _entityMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubscriptionIdFormatter"/> class.
    /// </summary>
    /// <param name="entityMapper">Mapper used to resolve subscription display names.</param>
    internal SubscriptionIdFormatter(AzureEntityMapper entityMapper)
    {
        ArgumentNullException.ThrowIfNull(entityMapper);
        _entityMapper = entityMapper;
    }

    /// <inheritdoc/>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var id = context.Value?.Trim();
        return context.Identity is { IsActive: true } identity
            && !string.IsNullOrEmpty(id)
            && _entityMapper.TryGetSubscriptionName(id, out var name)
            ? identity.NameDisplay(IdentityIcons.Subscription, name, id, IdentitySourceLabels.Mapping("subscriptions"))
            : null;
    }
}
