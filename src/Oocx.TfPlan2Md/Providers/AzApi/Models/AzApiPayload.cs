using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzApi.Models;

/// <summary>
/// One JSON payload of an AzAPI resource (<c>body</c>, <c>output</c> or their sensitive counterparts), arranged for
/// review: rows with short paths, groups of rows that share a path, and one table per list of simple objects.
/// </summary>
/// <remarks>
/// Format-neutral and complete by construction (ADR-013): every changed attribute row of the payload is in a group or in
/// a table, and <see cref="Claimed"/> holds exactly those rows of the resource. Values come from the attribute rows and
/// the masked state, so a sensitive value is never in the model as text.
/// Related features: docs/features/028-azapi-resource-template, 034-azapi-attribute-grouping, 111-azapi-output-values,
/// docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
/// <param name="Change">The resource the rows belong to: the resource itself, or its form with a JSON text payload expanded.</param>
/// <param name="Attribute">The payload attribute.</param>
/// <param name="Groups">The row groups: the rows without a group first, then each shared path.</param>
/// <param name="Tables">The lists shown as tables.</param>
/// <param name="Claimed">The attribute rows of the resource that the payload shows in full.</param>
/// <param name="LargeRows">The large rows, whose full values follow the payload.</param>
/// <param name="State">What the payload has to show.</param>
internal sealed record AzApiPayload(
    ResourceChangeModel Change,
    string Attribute,
    IReadOnlyList<AzApiPayloadGroup> Groups,
    IReadOnlyList<AzApiPayloadTable> Tables,
    IReadOnlyList<AttributeChangeModel> Claimed,
    IReadOnlyList<AttributeChangeModel> LargeRows,
    AzApiPayloadState State);

/// <summary>
/// What a payload has to show.
/// </summary>
internal enum AzApiPayloadState
{
    /// <summary>The resource has no such attribute.</summary>
    Absent,

    /// <summary>The payload is there but holds no values.</summary>
    Empty,

    /// <summary>The payload is on both sides and does not differ.</summary>
    Unchanged,

    /// <summary>The payload has rows or tables.</summary>
    Shown,
}

/// <summary>
/// Rows of a payload that share a path, or the rows without a shared path.
/// </summary>
/// <param name="Path">The shared path, or <c>null</c> for the rows without one.</param>
/// <param name="Rows">The rows with their paths relative to <paramref name="Path"/>.</param>
internal sealed record AzApiPayloadGroup(string? Path, IReadOnlyList<AzApiPayloadRow> Rows);

/// <summary>
/// One attribute row of a payload.
/// </summary>
/// <param name="Path">The path to show, relative to the group.</param>
/// <param name="Row">The attribute row.</param>
internal sealed record AzApiPayloadRow(string Path, AttributeChangeModel Row);

/// <summary>
/// A list of simple objects as a table: one row per object, one column per property.
/// </summary>
/// <param name="Path">The path of the list.</param>
/// <param name="Table">The table.</param>
/// <param name="ByName">Whether the objects are identified by their <c>name</c>; otherwise by their position.</param>
internal sealed record AzApiPayloadTable(string Path, ElementTable Table, bool ByName);
