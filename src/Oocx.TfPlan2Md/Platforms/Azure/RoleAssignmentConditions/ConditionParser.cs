using System.Diagnostics.CodeAnalysis;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Recursive-descent parser for Azure ABAC conditions, following Microsoft's
/// "condition format and syntax" grammar. A failed parse is never an error: the caller shows
/// the condition as not summarised (spec, Error behaviour).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.1).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "A grammar parser necessarily touches every node type of the grammar it builds.")]
internal sealed class ConditionParser
{
    /// <summary>Name of the existence operator, matched case-insensitively.</summary>
    private const string ExistsKeyword = "Exists";

    /// <summary>The tokens being parsed.</summary>
    private readonly IReadOnlyList<ConditionToken> _tokens;

    /// <summary>The position of the next unread token.</summary>
    private int _position;

    /// <summary>Set when some level mixes AND and OR without parentheses.</summary>
    private bool _hasAmbiguousAndOr;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConditionParser"/> class.
    /// </summary>
    /// <param name="tokens">The tokens to parse.</param>
    private ConditionParser(IReadOnlyList<ConditionToken> tokens)
    {
        _tokens = tokens;
    }

    /// <summary>
    /// Parses condition text.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <returns>The parsed condition, or <c>null</c> when the text is empty or does not follow the grammar.</returns>
    internal static ParsedCondition? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var tokens = ConditionTokenizer.Tokenize(text);
        if (tokens is null || tokens.Count == 0)
        {
            return null;
        }

        var parser = new ConditionParser(tokens);
        var expression = parser.ParseOr();
        if (expression is null || parser._position != tokens.Count)
        {
            return null;
        }

        return new ParsedCondition(expression, parser._hasAmbiguousAndOr);
    }

    /// <summary>
    /// Gets the next token without consuming it.
    /// </summary>
    private ConditionToken? Peek => _position < _tokens.Count ? _tokens[_position] : null;

    /// <summary>
    /// Gets the token after the next one without consuming anything.
    /// </summary>
    private ConditionToken? PeekSecond => _position + 1 < _tokens.Count ? _tokens[_position + 1] : null;

    /// <summary>
    /// Parses <c>or := and (OR and)*</c>.
    /// </summary>
    /// <returns>The expression, or <c>null</c> on a syntax error.</returns>
    private IConditionExpression? ParseOr()
    {
        List<IConditionExpression> operands = [];
        var hasBareAnd = false;
        do
        {
            var operand = ParseAnd(out var combined);
            if (operand is null)
            {
                return null;
            }

            hasBareAnd |= combined;
            AddFlattened<OrExpression>(operands, operand, or => or.Operands);
        }
        while (TryConsume(ConditionTokenKind.Or));

        if (operands.Count == 1)
        {
            return operands[0];
        }

        _hasAmbiguousAndOr |= hasBareAnd;
        return new OrExpression(operands);
    }

    /// <summary>
    /// Parses <c>and := unary (AND unary)*</c>.
    /// </summary>
    /// <param name="combined">Whether more than one operand was joined at this level, without parentheses.</param>
    /// <returns>The expression, or <c>null</c> on a syntax error.</returns>
    private IConditionExpression? ParseAnd(out bool combined)
    {
        combined = false;
        List<IConditionExpression> operands = [];
        var count = 0;
        do
        {
            var operand = ParseUnary();
            if (operand is null)
            {
                return null;
            }

            count++;
            AddFlattened<AndExpression>(operands, operand, and => and.Operands);
        }
        while (TryConsume(ConditionTokenKind.And));

        combined = count > 1;
        return operands.Count == 1 ? operands[0] : new AndExpression(operands);
    }

    /// <summary>
    /// Parses <c>unary := NOT unary | primary</c>.
    /// </summary>
    /// <returns>The expression, or <c>null</c> on a syntax error.</returns>
    private IConditionExpression? ParseUnary()
    {
        if (TryConsume(ConditionTokenKind.Not))
        {
            var operand = ParseUnary();
            return operand is null ? null : new NotExpression(operand);
        }

        return ParsePrimary();
    }

    /// <summary>
    /// Parses a parenthesised expression, a function call, an <c>Exists</c> check or a comparison.
    /// </summary>
    /// <returns>The expression, or <c>null</c> on a syntax error.</returns>
    private IConditionExpression? ParsePrimary()
    {
        if (TryConsume(ConditionTokenKind.OpenParen))
        {
            var inner = ParseOr();
            return inner is not null && TryConsume(ConditionTokenKind.CloseParen) ? inner : null;
        }

        if (Peek is { Kind: ConditionTokenKind.Word } word)
        {
            if (string.Equals(word.Text, ExistsKeyword, StringComparison.OrdinalIgnoreCase)
                && PeekSecond is { Kind: ConditionTokenKind.Attribute } attribute)
            {
                _position += 2;
                return new ExistsExpression(new AttributeReference(attribute.Text, attribute.Key!));
            }

            if (PeekSecond is { Kind: ConditionTokenKind.OpenBrace })
            {
                _position++;
                var arguments = ParseValueSet();
                return arguments is null ? null : new FunctionExpression(word.Text, arguments.Values);
            }
        }

        return ParseComparison();
    }

    /// <summary>
    /// Parses <c>operand Operator operand</c>.
    /// </summary>
    /// <returns>The comparison, or <c>null</c> on a syntax error.</returns>
    private ComparisonExpression? ParseComparison()
    {
        var left = ParseOperand();
        if (left is null || Peek is not { Kind: ConditionTokenKind.Word } op || !char.IsLetter(op.Text[0]))
        {
            return null;
        }

        _position++;
        var right = ParseOperand();
        return right is null ? null : new ComparisonExpression(left, op.Text, right);
    }

    /// <summary>
    /// Parses an attribute reference, a single value or a value set.
    /// </summary>
    /// <returns>The operand, or <c>null</c> on a syntax error.</returns>
    private IConditionOperand? ParseOperand()
    {
        switch (Peek?.Kind)
        {
            case ConditionTokenKind.Attribute:
                var attribute = _tokens[_position++];
                return new AttributeReference(attribute.Text, attribute.Key!);
            case ConditionTokenKind.OpenBrace:
                return ParseValueSet();
            default:
                return ParseValue();
        }
    }

    /// <summary>
    /// Parses <c>{ value (, value)* }</c>.
    /// </summary>
    /// <returns>The value set, or <c>null</c> on a syntax error or an empty set.</returns>
    private ValueSet? ParseValueSet()
    {
        if (!TryConsume(ConditionTokenKind.OpenBrace))
        {
            return null;
        }

        List<ConditionValue> values = [];
        do
        {
            var value = ParseValue();
            if (value is null)
            {
                return null;
            }

            values.Add(value);
        }
        while (TryConsume(ConditionTokenKind.Comma));

        return TryConsume(ConditionTokenKind.CloseBrace) ? new ValueSet(values) : null;
    }

    /// <summary>
    /// Parses a quoted string or a bare word as a value.
    /// </summary>
    /// <returns>The value, or <c>null</c> when the next token is not a value.</returns>
    private ConditionValue? ParseValue()
    {
        switch (Peek?.Kind)
        {
            case ConditionTokenKind.String:
                return new ConditionValue(_tokens[_position++].Text, IsQuoted: true);
            case ConditionTokenKind.Word:
                return new ConditionValue(_tokens[_position++].Text, IsQuoted: false);
            default:
                return null;
        }
    }

    /// <summary>
    /// Consumes the next token when it has the given kind.
    /// </summary>
    /// <param name="kind">The expected kind.</param>
    /// <returns>Whether the token was consumed.</returns>
    private bool TryConsume(ConditionTokenKind kind)
    {
        if (Peek?.Kind != kind)
        {
            return false;
        }

        _position++;
        return true;
    }

    /// <summary>
    /// Adds an operand, inlining the operands of a nested node of the same kind.
    /// </summary>
    /// <typeparam name="T">The node kind that is flattened.</typeparam>
    /// <param name="operands">The operand list being built.</param>
    /// <param name="operand">The operand to add.</param>
    /// <param name="children">Reads the operands of a node of kind <typeparamref name="T"/>.</param>
    private static void AddFlattened<T>(List<IConditionExpression> operands, IConditionExpression operand, Func<T, IReadOnlyList<IConditionExpression>> children)
        where T : IConditionExpression
    {
        if (operand is T nested)
        {
            operands.AddRange(children(nested));
            return;
        }

        operands.Add(operand);
    }
}
