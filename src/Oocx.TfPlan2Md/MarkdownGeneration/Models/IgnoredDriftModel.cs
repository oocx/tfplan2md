using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// One drift ignore rule that matched, with the resources whose drift it removed.
/// </summary>
/// <param name="Rule">The rule as written.</param>
/// <param name="Addresses">The ordinally ordered addresses of the resources with drift the rule matched.</param>
internal sealed record IgnoredDriftRuleModel(string Rule, IReadOnlyList<string> Addresses);

/// <summary>
/// The transparency note for drift removed by user-defined ignore rules. It lists only rules that matched, in note
/// order, and never shows where a rule came from or its reason.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Transparency note).
/// </summary>
/// <param name="ResourceCount">The number of distinct resources with ignored drift across all rules.</param>
/// <param name="Rules">The matching rules in note order.</param>
internal sealed record IgnoredDriftModel(int ResourceCount, IReadOnlyList<IgnoredDriftRuleModel> Rules);
