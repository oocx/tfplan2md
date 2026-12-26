namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// What the value of an attribute can come from, after following its references through module inputs and outputs.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed class ReferenceTrace
{
    /// <summary>Gets the resources that the references lead to and whose referenced value is known only after apply, by address without any index.</summary>
    internal Dictionary<string, List<ResourceChangeModel>> Sources { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the references that the plan does not explain, such as <c>local.subnet_id</c>.</summary>
    internal List<string> Unresolved { get; } = [];

    /// <summary>
    /// Gets or sets how many values the references to <see cref="Sources"/> stand for: one per reference and instance. A
    /// conditional that leaves out one of the references gives fewer.
    /// </summary>
    internal int Values { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the attribute uses only a part of a value on the way, such as
    /// <c>var.network.subnet_id</c>. The plan does not say which reference belongs to that part.
    /// </summary>
    internal bool IsPart { get; set; }

    /// <summary>Gets or sets a value indicating whether a reference leads through a module input, a module output or <c>for_each</c>.</summary>
    internal bool IsIndirect { get; set; }
}
