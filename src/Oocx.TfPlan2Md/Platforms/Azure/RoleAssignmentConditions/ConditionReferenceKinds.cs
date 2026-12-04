using System.Diagnostics.CodeAnalysis;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Finds out from the parse tree which GUIDs of a condition are roles and which are principals.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 5).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Walking the parse tree touches every node type of the condition grammar.")]
internal static class ConditionReferenceKinds
{
    /// <summary>
    /// Collects the kinds of the GUIDs in both sides of a condition change.
    /// </summary>
    /// <param name="before">The before text, or <c>null</c>.</param>
    /// <param name="after">The after text, or <c>null</c>.</param>
    /// <returns>The kind per GUID, case-insensitive; GUIDs without context are absent.</returns>
    internal static Dictionary<string, ConditionReferenceKind> Collect(string? before, string? after)
    {
        var kinds = new Dictionary<string, ConditionReferenceKind>(StringComparer.OrdinalIgnoreCase);
        CollectKinds(ConditionParser.Parse(before)?.Expression, kinds);
        CollectKinds(ConditionParser.Parse(after)?.Expression, kinds);
        return kinds;
    }

    /// <summary>
    /// Records the kind of every GUID compared with the role definition ID or the principal ID.
    /// The role kind wins when a GUID appears in both.
    /// </summary>
    /// <param name="expression">The expression to walk, or <c>null</c>.</param>
    /// <param name="kinds">The kinds found so far.</param>
    private static void CollectKinds(IConditionExpression? expression, Dictionary<string, ConditionReferenceKind> kinds)
    {
        switch (expression)
        {
            case AndExpression and:
                foreach (var operand in and.Operands)
                {
                    CollectKinds(operand, kinds);
                }

                break;
            case OrExpression or:
                foreach (var operand in or.Operands)
                {
                    CollectKinds(operand, kinds);
                }

                break;
            case NotExpression not:
                CollectKinds(not.Operand, kinds);
                break;
            case ComparisonExpression comparison:
                CollectComparison(comparison, kinds);
                break;
        }
    }

    /// <summary>
    /// Records the kind of the GUIDs on the value side of one comparison.
    /// </summary>
    /// <param name="comparison">The comparison.</param>
    /// <param name="kinds">The kinds found so far.</param>
    private static void CollectComparison(ComparisonExpression comparison, Dictionary<string, ConditionReferenceKind> kinds)
    {
        var (attribute, values) = comparison.Left is AttributeReference left
            ? (left, comparison.Right)
            : (comparison.Right as AttributeReference, comparison.Left);
        if (attribute is null)
        {
            return;
        }

        var kind = attribute.Key switch
        {
            _ when string.Equals(attribute.Key, DelegationConditionRecognizer.RoleDefinitionIdKey, StringComparison.OrdinalIgnoreCase) => ConditionReferenceKind.Role,
            _ when string.Equals(attribute.Key, DelegationConditionRecognizer.PrincipalIdKey, StringComparison.OrdinalIgnoreCase) => ConditionReferenceKind.Principal,
            _ => ConditionReferenceKind.Other,
        };
        if (kind == ConditionReferenceKind.Other)
        {
            return;
        }

        foreach (var id in ValueTexts(values).SelectMany(text => ConditionReferenceResolver.GuidPattern().Matches(text)).Select(match => match.Value))
        {
            if (kinds.GetValueOrDefault(id) != ConditionReferenceKind.Role)
            {
                kinds[id] = kind;
            }
        }
    }

    /// <summary>
    /// Reads the texts of a value operand.
    /// </summary>
    /// <param name="operand">The operand.</param>
    /// <returns>The value texts; empty for an attribute operand.</returns>
    private static IEnumerable<string> ValueTexts(IConditionOperand? operand) => operand switch
    {
        ValueSet set => set.Values.Select(value => value.Text),
        ConditionValue value => [value.Text],
        _ => [],
    };
}
