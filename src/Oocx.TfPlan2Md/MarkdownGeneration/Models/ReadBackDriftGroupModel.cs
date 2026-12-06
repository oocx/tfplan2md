using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// One resource of a likely provider read-back group with the value its attribute gained.
/// </summary>
/// <param name="Address">The Terraform address of the drifted resource.</param>
/// <param name="After">The display after value; already <c>(sensitive)</c> when masked.</param>
internal sealed record ReadBackDriftEntry(string Address, string? After);

/// <summary>
/// Drift of one resource type and attribute path that went from <c>null</c> to a known value, grouped whatever the
/// after values are (Maintainer decision Q1).
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §2).
/// </summary>
/// <param name="ResourceType">The Terraform resource type.</param>
/// <param name="AttributePath">The attribute path as drift entries display it.</param>
/// <param name="Entries">The resources ordered by address.</param>
internal sealed record ReadBackDriftGroupModel(string ResourceType, string AttributePath, IReadOnlyList<ReadBackDriftEntry> Entries);
