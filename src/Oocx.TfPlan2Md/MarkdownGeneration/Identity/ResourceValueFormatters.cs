using System.Runtime.CompilerServices;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Remembers the run's value formatters per resource, so markdown summary lines name an ID exactly like its table cell.
/// </summary>
/// <remarks>
/// The registry used to be a property of <see cref="ResourceChangeModel"/>. The model moved to the format-neutral
/// <c>Reporting</c> namespace, which must not depend on markdown services, so the markdown side keeps the link.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Summary lines of existing resource
/// types), docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class ResourceValueFormatters
{
    /// <summary>The registry of each resource built in this process.</summary>
    private static readonly ConditionalWeakTable<ResourceChangeModel, ValueFormatterRegistry> Registries = new();

    /// <summary>
    /// Links a resource to the run's value formatters.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="registry">The run's value formatters, or <c>null</c> for none.</param>
    internal static void Bind(ResourceChangeModel model, ValueFormatterRegistry? registry)
    {
        if (registry is not null)
        {
            Registries.AddOrUpdate(model, registry);
        }
    }

    /// <summary>
    /// Returns the value formatters linked to a resource.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <returns>The registry, or <c>null</c> when none was linked.</returns>
    internal static ValueFormatterRegistry? Get(ResourceChangeModel model)
        => Registries.TryGetValue(model, out var registry) ? registry : null;
}
