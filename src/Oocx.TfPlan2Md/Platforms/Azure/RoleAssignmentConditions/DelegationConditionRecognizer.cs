using System.Diagnostics.CodeAnalysis;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Matches a parsed condition against the role assignment delegation pattern (spec D1).
/// Every rule is a structural check on the tree; anything unexpected rejects the whole
/// condition, so a partially understood condition is never summarised (D3).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.2).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "The recogniser inspects every node type of the condition grammar.")]
internal static class DelegationConditionRecognizer
{
    /// <summary>The write action of a delegation clause.</summary>
    internal const string WriteAction = "Microsoft.Authorization/roleAssignments/write";

    /// <summary>The delete action of a delegation clause.</summary>
    internal const string DeleteAction = "Microsoft.Authorization/roleAssignments/delete";

    /// <summary>Attribute key of the role definition ID.</summary>
    internal const string RoleDefinitionIdKey = "Microsoft.Authorization/roleAssignments:RoleDefinitionId";

    /// <summary>Attribute key of the principal ID.</summary>
    internal const string PrincipalIdKey = "Microsoft.Authorization/roleAssignments:PrincipalId";

    /// <summary>Attribute key of the principal type.</summary>
    internal const string PrincipalTypeKey = "Microsoft.Authorization/roleAssignments:PrincipalType";

    /// <summary>Function that names the action of a clause.</summary>
    private const string ActionMatchesFunction = "ActionMatches";

    /// <summary>"Is one of" operators (D1).</summary>
    private static readonly HashSet<string> InclusionOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "GuidEquals",
        "ForAnyOfAnyValues:GuidEquals",
        "StringEqualsIgnoreCase",
        "ForAnyOfAnyValues:StringEqualsIgnoreCase",
    };

    /// <summary>"Is none of" operators (D1).</summary>
    private static readonly HashSet<string> ExclusionOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "GuidNotEquals",
        "ForAnyOfAllValues:GuidNotEquals",
        "StringNotEqualsIgnoreCase",
        "ForAnyOfAllValues:StringNotEqualsIgnoreCase",
    };

    /// <summary>
    /// Recognises a delegation condition.
    /// </summary>
    /// <param name="parsed">The parsed condition, or <c>null</c> when parsing failed.</param>
    /// <returns>The delegation condition, or <c>null</c> when the condition does not fully match D1.</returns>
    internal static DelegationCondition? Recognize(ParsedCondition? parsed)
    {
        if (parsed?.HasAmbiguousAndOr != false)
        {
            return null;
        }

        var clauses = parsed.Expression switch
        {
            AndExpression { Operands.Count: 2 } and => and.Operands,
            OrExpression or => new IConditionExpression[] { or },
            _ => Array.Empty<IConditionExpression>(),
        };

        DelegationClause? write = null;
        DelegationClause? delete = null;
        foreach (var clauseExpression in clauses)
        {
            if (!TryReadClause(clauseExpression, out var isWrite, out var clause))
            {
                return null;
            }

            if (isWrite ? write is not null : delete is not null)
            {
                return null;
            }

            if (isWrite)
            {
                write = clause;
            }
            else
            {
                delete = clause;
            }
        }

        return write is null && delete is null ? null : new DelegationCondition(write, delete);
    }

    /// <summary>
    /// Reads "action is not A, or constraints hold", with the two operands in either order.
    /// </summary>
    /// <param name="expression">The clause expression.</param>
    /// <param name="isWrite">Whether the clause is for the write action.</param>
    /// <param name="clause">The constraints of the clause.</param>
    /// <returns>Whether the expression is a valid clause.</returns>
    private static bool TryReadClause(IConditionExpression expression, out bool isWrite, [NotNullWhen(true)] out DelegationClause? clause)
    {
        isWrite = false;
        clause = null;
        if (expression is not OrExpression { Operands.Count: 2 } or)
        {
            return false;
        }

        var (actionOperand, constraintsOperand) = or.Operands[0] is NotExpression
            ? (or.Operands[0], or.Operands[1])
            : (or.Operands[1], or.Operands[0]);

        if (!TryReadAction(actionOperand, out isWrite))
        {
            return false;
        }

        clause = ReadConstraints(constraintsOperand, isWrite ? "Request" : "Resource");
        return clause is not null;
    }

    /// <summary>
    /// Reads <c>NOT ActionMatches{'…/write'}</c> or the delete equivalent.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="isWrite">Whether the action is the write action.</param>
    /// <returns>Whether the expression is a negated write or delete action.</returns>
    private static bool TryReadAction(IConditionExpression expression, out bool isWrite)
    {
        isWrite = false;
        if (expression is not NotExpression { Operand: FunctionExpression { Arguments.Count: 1 } function }
            || !string.Equals(function.Name, ActionMatchesFunction, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var action = function.Arguments[0].Text;
        isWrite = string.Equals(action, WriteAction, StringComparison.OrdinalIgnoreCase);
        return isWrite || string.Equals(action, DeleteAction, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads one comparison or an AND of comparisons, each on a different known attribute.
    /// </summary>
    /// <param name="expression">The constraints expression.</param>
    /// <param name="source">The only allowed attribute source.</param>
    /// <returns>The clause, or <c>null</c> when any comparison breaks D1.</returns>
    private static DelegationClause? ReadConstraints(IConditionExpression expression, string source)
    {
        var comparisons = expression is AndExpression and ? and.Operands : new[] { expression };
        ConstraintSet? roles = null;
        ConstraintSet? types = null;
        ConstraintSet? principals = null;
        foreach (var item in comparisons)
        {
            if (item is not ComparisonExpression { Left: AttributeReference attribute } comparison
                || !string.Equals(attribute.Source, source, StringComparison.OrdinalIgnoreCase)
                || ReadSet(comparison) is not { } set)
            {
                return null;
            }

            var assigned = attribute.Key switch
            {
                _ when IsKey(attribute, RoleDefinitionIdKey) => TryAssign(ref roles, set),
                _ when IsKey(attribute, PrincipalTypeKey) => TryAssign(ref types, set),
                _ when IsKey(attribute, PrincipalIdKey) => TryAssign(ref principals, set),
                _ => false,
            };

            if (!assigned)
            {
                return null;
            }
        }

        return new DelegationClause(roles, types, principals);
    }

    /// <summary>
    /// Reads the operator and values of a comparison.
    /// </summary>
    /// <param name="comparison">The comparison.</param>
    /// <returns>The constraint set, or <c>null</c> for an unknown operator or a non-value right operand.</returns>
    private static ConstraintSet? ReadSet(ComparisonExpression comparison)
    {
        var isInclusion = InclusionOperators.Contains(comparison.Operator);
        if (!isInclusion && !ExclusionOperators.Contains(comparison.Operator))
        {
            return null;
        }

        var values = comparison.Right switch
        {
            ValueSet set => set.Values,
            ConditionValue value => new[] { value },
            _ => null,
        };

        return values is null ? null : new ConstraintSet(!isInclusion, values.Select(value => value.Text).ToList());
    }

    /// <summary>
    /// Compares an attribute key case-insensitively (D2).
    /// </summary>
    /// <param name="attribute">The attribute reference.</param>
    /// <param name="key">The expected key.</param>
    /// <returns>Whether the key matches.</returns>
    private static bool IsKey(AttributeReference attribute, string key)
        => string.Equals(attribute.Key, key, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Stores a set unless the attribute already has one in this clause.
    /// </summary>
    /// <param name="target">The slot for the attribute.</param>
    /// <param name="set">The set to store.</param>
    /// <returns><c>false</c> when the attribute appears twice in one clause.</returns>
    private static bool TryAssign(ref ConstraintSet? target, ConstraintSet set)
    {
        if (target is not null)
        {
            return false;
        }

        target = set;
        return true;
    }
}
