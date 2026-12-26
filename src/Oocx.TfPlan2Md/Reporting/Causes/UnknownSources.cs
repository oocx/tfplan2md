using System.Globalization;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// Names the resources that will give a value that is known only after apply.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5 and 8).
/// </remarks>
/// <param name="resources">All resources of the plan.</param>
/// <param name="configuration">The configuration in the plan, or <c>null</c>.</param>
internal sealed class UnknownSources(IEnumerable<ResourceChangeModel> resources, JsonElement? configuration)
{
    /// <summary>Gets the reader that follows the references. It reads the whole configuration, so it waits for the first question.</summary>
    private ReferenceTracer Tracer => field ??= new ReferenceTracer(ConfigurationModule.Read(configuration), resources);

    /// <summary>
    /// Tells whether the configuration of a resource has an attribute or a block.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="attribute">The name.</param>
    /// <returns><c>true</c> if it does, or if the plan has no configuration.</returns>
    internal bool IsConfigured(ResourceChangeModel resource, string attribute)
        => Tracer.Configuration(resource) is not { } block || ConfigurationExpression.Property(block.Expressions, attribute) is not null;

    /// <summary>
    /// Finds the resources whose attributes an attribute takes over.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="path">The attribute path, as the attribute rows write it.</param>
    /// <returns>The resources; empty when the plan does not prove all of them.</returns>
    internal IReadOnlyList<ResourceChangeModel> Of(ResourceChangeModel change, string path)
    {
        if (Tracer.Configuration(change) is not { } block || ConfigurationExpression.Find(block.Expressions, Segments(path), change.AfterJson as JsonElement?) is not { } expression)
        {
            return [];
        }

        var trace = Tracer.Trace(change, block, expression);
        return trace.Unresolved.Count > 0 ? [] : trace.Sources.Values.SelectMany(found => found).ToList();
    }

    /// <summary>
    /// Splits a path into names and positions.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The segments.</returns>
    private static List<object> Segments(string path)
        => path.Split(['.', '[', ']'], StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? (object)index : segment).ToList();
}
