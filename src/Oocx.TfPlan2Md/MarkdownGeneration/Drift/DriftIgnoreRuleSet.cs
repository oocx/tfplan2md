using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// The drift ignore rules in effect, in note order: command-line rules first, then each file's rules in file order.
/// A rule given more than once counts once and keeps its first position.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Combining sources).
/// </summary>
internal sealed class DriftIgnoreRuleSet
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DriftIgnoreRuleSet"/> class.
    /// </summary>
    private DriftIgnoreRuleSet(IReadOnlyList<DriftIgnoreRule> rules) => Rules = rules;

    /// <summary>
    /// Gets a rule set without rules.
    /// </summary>
    internal static DriftIgnoreRuleSet Empty { get; } = new([]);

    /// <summary>
    /// Gets the distinct rules in note order.
    /// </summary>
    internal IReadOnlyList<DriftIgnoreRule> Rules { get; }

    /// <summary>
    /// Creates a rule set, keeping the first occurrence of each rule text.
    /// </summary>
    /// <param name="inOrder">The rules of every source, in note order.</param>
    /// <returns>The deduplicated rule set.</returns>
    internal static DriftIgnoreRuleSet Create(IEnumerable<DriftIgnoreRule> inOrder)
        => new(inOrder.DistinctBy(rule => rule.Text, StringComparer.Ordinal).ToList());
}
