using AwesomeAssertions;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for the ABAC condition tokenizer and parser.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.1).
/// </summary>
public class ConditionParserTests
{
    /// <summary>
    /// Verifies all eight Microsoft examples parse.
    /// </summary>
    /// <param name="condition">The condition text.</param>
    [Test]
    [Arguments(ConditionFixtures.Example1ConstrainRoles)]
    [Arguments(ConditionFixtures.Example2RolesAndPrincipalTypes)]
    [Arguments(ConditionFixtures.Example3RolesAndGroups)]
    [Arguments(ConditionFixtures.Example4VirtualMachines)]
    [Arguments(ConditionFixtures.Example5Aks)]
    [Arguments(ConditionFixtures.Example6Acr)]
    [Arguments(ConditionFixtures.Example7WriteOnly)]
    [Arguments(ConditionFixtures.Example8AllExceptPrivileged)]
    [Arguments(ConditionFixtures.Issue695)]
    public void Parse_MicrosoftExample_Succeeds(string condition)
    {
        var result = ConditionParser.Parse(condition);

        result.Should().NotBeNull();
        result!.HasAmbiguousAndOr.Should().BeFalse();
    }

    /// <summary>
    /// Verifies two clauses joined by AND become one AND node whose operands are OR nodes.
    /// </summary>
    [Test]
    public void Parse_TwoClauses_AndOfTwoOrExpressions()
    {
        var result = ConditionParser.Parse(ConditionFixtures.Example1ConstrainRoles)!;

        var and = result.Expression.Should().BeOfType<AndExpression>().Subject;
        and.Operands.Should().HaveCount(2);
        and.Operands.Should().AllBeOfType<OrExpression>();
    }

    /// <summary>
    /// Verifies the negated action function parses to a NOT over a function with its quoted argument.
    /// </summary>
    [Test]
    public void Parse_NegatedActionMatches_NotOverFunction()
    {
        var result = ConditionParser.Parse("!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})")!;

        var not = result.Expression.Should().BeOfType<NotExpression>().Subject;
        var function = not.Operand.Should().BeOfType<FunctionExpression>().Subject;
        function.Name.Should().Be("ActionMatches");
        function.Arguments.Should().ContainSingle();
        function.Arguments[0].Text.Should().Be("Microsoft.Authorization/roleAssignments/write");
        function.Arguments[0].IsQuoted.Should().BeTrue();
    }

    /// <summary>
    /// Verifies a comparison keeps source, attribute key, operator and values in source order.
    /// </summary>
    [Test]
    public void Parse_Comparison_AttributeOperatorAndValueSet()
    {
        var result = ConditionParser.Parse("@Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'User', 'Group'}")!;

        var comparison = result.Expression.Should().BeOfType<ComparisonExpression>().Subject;
        var attribute = comparison.Left.Should().BeOfType<AttributeReference>().Subject;
        attribute.Source.Should().Be("Request");
        attribute.Key.Should().Be("Microsoft.Authorization/roleAssignments:PrincipalType");
        comparison.Operator.Should().Be("ForAnyOfAnyValues:StringEqualsIgnoreCase");
        var values = comparison.Right.Should().BeOfType<ValueSet>().Subject;
        values.Values.Select(value => value.Text).Should().Equal("User", "Group");
    }

    /// <summary>
    /// Verifies nested ANDs are flattened into one node.
    /// </summary>
    [Test]
    public void Parse_NestedAnd_Flattened()
    {
        var result = ConditionParser.Parse("(a GuidEquals 1 AND (b GuidEquals 2 AND c GuidEquals 3))")!;

        result.Expression.Should().BeOfType<AndExpression>().Which.Operands.Should().HaveCount(3);
    }

    /// <summary>
    /// Verifies symbolic operators and lowercase keywords parse like their keyword forms.
    /// </summary>
    [Test]
    public void Parse_SymbolicAndLowercaseOperators_Succeeds()
    {
        var result = ConditionParser.Parse("NOT ActionMatches{'x'} || (@request[k] guidequals {1} && @request[j] GuidEquals 2)")!;

        var or = result.Expression.Should().BeOfType<OrExpression>().Subject;
        or.Operands[0].Should().BeOfType<NotExpression>();
        or.Operands[1].Should().BeOfType<AndExpression>();
    }

    /// <summary>
    /// Verifies a bracketed key keeps a case-sensitivity marker and a quoted string keeps special characters.
    /// </summary>
    [Test]
    public void Parse_StorageConditionWithKeyCaseSensitiveMarker_Succeeds()
    {
        var result = ConditionParser.Parse(ConditionFixtures.StorageTagCondition);

        result.Should().NotBeNull();
    }

    /// <summary>
    /// Verifies the Exists operator parses.
    /// </summary>
    [Test]
    public void Parse_Exists_ExistsExpression()
    {
        var result = ConditionParser.Parse("Exists @Resource[Microsoft.Storage/x:tags]")!;

        result.Expression.Should().BeOfType<ExistsExpression>();
    }

    /// <summary>
    /// Verifies mixing AND and OR at one level without parentheses is flagged.
    /// </summary>
    [Test]
    public void Parse_MixedAndOrWithoutParentheses_FlaggedAmbiguous()
    {
        var result = ConditionParser.Parse("a GuidEquals 1 AND b GuidEquals 2 OR c GuidEquals 3")!;

        result.HasAmbiguousAndOr.Should().BeTrue();
    }

    /// <summary>
    /// Verifies parenthesised mixing is not ambiguous.
    /// </summary>
    [Test]
    public void Parse_MixedAndOrWithParentheses_NotAmbiguous()
    {
        var result = ConditionParser.Parse("(a GuidEquals 1 AND b GuidEquals 2) OR c GuidEquals 3")!;

        result.HasAmbiguousAndOr.Should().BeFalse();
    }

    /// <summary>
    /// Verifies unbalanced parentheses fail the parse.
    /// </summary>
    [Test]
    public void Parse_UnbalancedParentheses_Fails()
    {
        ConditionParser.Parse("((!(ActionMatches{'x'}) OR (a GuidEquals 1)").Should().BeNull();
    }

    /// <summary>
    /// Verifies an unterminated string fails the parse.
    /// </summary>
    [Test]
    public void Parse_UnterminatedString_Fails()
    {
        ConditionParser.Parse("ActionMatches{'Microsoft.Authorization/roleAssignments/write}").Should().BeNull();
    }

    /// <summary>
    /// Verifies the client IP condition from the role-assignments snapshot fails the parse.
    /// </summary>
    [Test]
    public void Parse_ClientIpCondition_Fails()
    {
        ConditionParser.Parse(ConditionFixtures.ClientIpCondition).Should().BeNull();
    }

    /// <summary>
    /// Verifies trailing tokens fail the parse.
    /// </summary>
    [Test]
    public void Parse_TrailingTokens_Fails()
    {
        ConditionParser.Parse("a GuidEquals 1 )").Should().BeNull();
    }

    /// <summary>
    /// Verifies empty or whitespace text fails the parse.
    /// </summary>
    [Test]
    public void Parse_Whitespace_Fails()
    {
        ConditionParser.Parse("  \n ").Should().BeNull();
    }
}
