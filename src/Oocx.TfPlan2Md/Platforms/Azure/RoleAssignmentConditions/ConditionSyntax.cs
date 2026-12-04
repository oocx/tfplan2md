namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Base node of a parsed Azure ABAC condition. The tree drops whitespace and redundant
/// parentheses, so recognition does not depend on formatting (spec D2).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.1).
/// </summary>
internal interface IConditionExpression;

/// <summary>
/// Conjunction of two or more operands. Nested conjunctions are flattened into one node so
/// that <c>(a AND (b AND c))</c> and <c>a AND b AND c</c> look the same to the recogniser.
/// </summary>
/// <param name="Operands">The operands in source order.</param>
internal sealed record AndExpression(IReadOnlyList<IConditionExpression> Operands) : IConditionExpression;

/// <summary>
/// Disjunction of two or more operands, flattened like <see cref="AndExpression"/>.
/// </summary>
/// <param name="Operands">The operands in source order.</param>
internal sealed record OrExpression(IReadOnlyList<IConditionExpression> Operands) : IConditionExpression;

/// <summary>
/// Negation (<c>NOT</c> or <c>!</c>).
/// </summary>
/// <param name="Operand">The negated expression.</param>
internal sealed record NotExpression(IConditionExpression Operand) : IConditionExpression;

/// <summary>
/// Function call such as <c>ActionMatches{'…'}</c>.
/// </summary>
/// <param name="Name">The function name as written.</param>
/// <param name="Arguments">The arguments in source order.</param>
internal sealed record FunctionExpression(string Name, IReadOnlyList<ConditionValue> Arguments) : IConditionExpression;

/// <summary>
/// <c>Exists</c> check on an attribute.
/// </summary>
/// <param name="Attribute">The checked attribute.</param>
internal sealed record ExistsExpression(AttributeReference Attribute) : IConditionExpression;

/// <summary>
/// Binary comparison such as <c>@Request[…] ForAnyOfAnyValues:GuidEquals {…}</c>.
/// </summary>
/// <param name="Left">The left operand.</param>
/// <param name="Operator">The operator as written, including any quantifier prefix.</param>
/// <param name="Right">The right operand.</param>
internal sealed record ComparisonExpression(IConditionOperand Left, string Operator, IConditionOperand Right) : IConditionExpression;

/// <summary>
/// Base type of a comparison operand.
/// </summary>
internal interface IConditionOperand;

/// <summary>
/// Attribute reference such as <c>@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId]</c>.
/// </summary>
/// <param name="Source">The attribute source without <c>@</c>, for example <c>Request</c>.</param>
/// <param name="Key">The text between the brackets.</param>
internal sealed record AttributeReference(string Source, string Key) : IConditionOperand;

/// <summary>
/// A single literal value.
/// </summary>
/// <param name="Text">The value text without quotes.</param>
/// <param name="IsQuoted">Whether the value was written in single quotes.</param>
internal sealed record ConditionValue(string Text, bool IsQuoted) : IConditionOperand;

/// <summary>
/// A brace-delimited list of values such as <c>{a, b}</c>.
/// </summary>
/// <param name="Values">The values in source order.</param>
internal sealed record ValueSet(IReadOnlyList<ConditionValue> Values) : IConditionOperand;

/// <summary>
/// Result of a successful parse.
/// </summary>
/// <param name="Expression">The root expression.</param>
/// <param name="HasAmbiguousAndOr">
/// Whether some level mixes <c>AND</c> and <c>OR</c> without parentheses. Microsoft calls this
/// ambiguous, so the recogniser refuses such conditions instead of guessing a precedence (spec D3).
/// </param>
internal sealed record ParsedCondition(IConditionExpression Expression, bool HasAmbiguousAndOr);
