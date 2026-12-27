using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// One selected drifted resource and the drift rows that still need rendering. Each drift pipeline step returns new
/// records with fewer rows, so no <see cref="ResourceChangeModel"/> is mutated and planned changes stay untouched.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 1).
/// </summary>
/// <param name="Model">The resource model built from the drift entry.</param>
/// <param name="Rows">The drift rows not yet consumed by an earlier pipeline step.</param>
internal sealed record DriftResource(ResourceChangeModel Model, IReadOnlyList<AttributeChangeModel> Rows)
{
    /// <summary>
    /// Gets the Terraform resource type of the drifted resource.
    /// </summary>
    public string Type => Model.Type;

    /// <summary>
    /// Gets the Terraform address of the drifted resource.
    /// </summary>
    public string Address => Model.Address;
}
