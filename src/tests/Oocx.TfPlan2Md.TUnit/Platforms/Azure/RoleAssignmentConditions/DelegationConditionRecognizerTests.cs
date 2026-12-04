using AwesomeAssertions;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for recognising the role assignment delegation pattern (spec D1–D3, D5).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.2).
/// </summary>
public class DelegationConditionRecognizerTests
{
    /// <summary>The two backup roles in Microsoft's examples, in source order.</summary>
    private static readonly string[] BackupRoles = [BackupContributor, BackupReader];

    /// <summary>
    /// Verifies example 1: write and delete constrain two roles, nothing else.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample1ConstrainRoles_WriteAndDeleteWithTwoRoles()
    {
        var result = Recognize(Example1ConstrainRoles);

        AssertClause(result.Write, BackupRoles, null, null);
        AssertClause(result.Delete, BackupRoles, null, null);
    }

    /// <summary>
    /// Verifies example 2: roles and principal types on both actions.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample2RolesAndPrincipalTypes_RolesAndTypes()
    {
        var result = Recognize(Example2RolesAndPrincipalTypes);

        AssertClause(result.Write, BackupRoles, ["User", "Group"], null);
        AssertClause(result.Delete, BackupRoles, ["User", "Group"], null);
    }

    /// <summary>
    /// Verifies example 3: roles and two groups on both actions.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample3RolesAndGroups_RolesAndPrincipals()
    {
        var result = Recognize(Example3RolesAndGroups);

        AssertClause(result.Write, BackupRoles, null, [MarketingGroup, SalesGroup]);
        AssertClause(result.Delete, BackupRoles, null, [MarketingGroup, SalesGroup]);
    }

    /// <summary>
    /// Verifies example 4: virtual machine roles for one user.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample4VirtualMachines_RolesAndOneUser()
    {
        var result = Recognize(Example4VirtualMachines);

        string[] roles = ["1c0163c0-47e6-4577-8991-ea5c82e286e4", "fb879df8-f326-4884-b1cf-06f3ad86be52"];
        AssertClause(result.Write, roles, null, [DaraUser]);
        AssertClause(result.Delete, roles, null, [DaraUser]);
    }

    /// <summary>
    /// Verifies example 5: four AKS roles for one user.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample5Aks_FourRolesAndOneUser()
    {
        var result = Recognize(Example5Aks);

        string[] roles = ["3498e952-d568-435e-9b2c-8d77e338d7f7", "b1ff04bb-8a4e-4dc4-8eb5-8693973ce19b", "7f6c6a51-bcf8-42ba-9220-52d62157d7db", "a7ffa36f-339b-4b5c-8bdf-e2c188b2c0eb"];
        AssertClause(result.Write, roles, null, [DaraUser]);
        AssertClause(result.Delete, roles, null, [DaraUser]);
    }

    /// <summary>
    /// Verifies example 6: AcrPull for service principals.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample6Acr_AcrPullForServicePrincipals()
    {
        var result = Recognize(Example6Acr);

        AssertClause(result.Write, [AcrPull], ["ServicePrincipal"], null);
        AssertClause(result.Delete, [AcrPull], ["ServicePrincipal"], null);
    }

    /// <summary>
    /// Verifies example 7: only the write action is constrained.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample7WriteOnly_DeleteClauseAbsent()
    {
        var result = Recognize(Example7WriteOnly);

        AssertClause(result.Write, BackupRoles, null, null);
        result.Delete.Should().BeNull();
    }

    /// <summary>
    /// Verifies example 8: an exclusion of the three privileged roles on both actions.
    /// </summary>
    [Test]
    public void Recognize_MicrosoftExample8AllExceptPrivileged_ExclusionOnBothActions()
    {
        var result = Recognize(Example8AllExceptPrivileged);

        string[] excluded = [Owner, RbacAdministrator, UserAccessAdministrator];
        result.Write!.Roles!.IsExclusion.Should().BeTrue();
        result.Write.Roles.Values.Should().Equal(excluded);
        result.Delete!.Roles!.IsExclusion.Should().BeTrue();
        result.Delete.Roles.Values.Should().Equal(excluded);
        result.Write.PrincipalTypes.Should().BeNull();
        result.Write.Principals.Should().BeNull();
    }

    /// <summary>
    /// Verifies whitespace and line breaks do not change the result.
    /// </summary>
    [Test]
    public void Recognize_WhitespaceAndLineBreaksRemoved_SameResult()
    {
        var compact = string.Join(' ', Example2RolesAndPrincipalTypes.Split(['\n', '\r', ' '], StringSplitOptions.RemoveEmptyEntries));

        Recognize(compact).Should().Be(Recognize(Example2RolesAndPrincipalTypes));
    }

    /// <summary>
    /// Verifies CRLF line endings do not change the result.
    /// </summary>
    [Test]
    public void Recognize_CrLfLineEndings_SameResult()
    {
        Recognize(Example2RolesAndPrincipalTypes.Replace("\n", "\r\n", StringComparison.Ordinal)).Should().Be(Recognize(Example2RolesAndPrincipalTypes));
    }

    /// <summary>
    /// Verifies redundant parentheses do not change the result.
    /// </summary>
    [Test]
    public void Recognize_RedundantParentheses_SameResult()
    {
        var text = $"((({WriteClause($"(({Roles("Request", BackupContributor)}))")})) AND ((({DeleteClause(Roles("Resource", BackupContributor))}))))";

        Recognize(text).Should().Be(Recognize($"{WriteClause(Roles("Request", BackupContributor))} AND {DeleteClause(Roles("Resource", BackupContributor))}"));
    }

    /// <summary>
    /// Verifies the clause order does not change the result.
    /// </summary>
    [Test]
    public void Recognize_ClauseOrderSwapped_SameResult()
    {
        var write = WriteClause(Roles("Request", BackupContributor));
        var delete = DeleteClause(Roles("Resource", BackupReader));

        Recognize($"{delete} AND {write}").Should().Be(Recognize($"{write} AND {delete}"));
    }

    /// <summary>
    /// Verifies the comparison order within a clause does not change the result.
    /// </summary>
    [Test]
    public void Recognize_ComparisonOrderSwapped_SameResult()
    {
        var a = WriteClause($"{Roles("Request", BackupContributor)} AND {PrincipalTypes("Request", "User")}");
        var b = WriteClause($"{PrincipalTypes("Request", "User")} AND {Roles("Request", BackupContributor)}");

        Recognize(b).Should().Be(Recognize(a));
    }

    /// <summary>
    /// Verifies the operands of the clause OR may be swapped.
    /// </summary>
    [Test]
    public void Recognize_OrOperandsSwapped_SameResult()
    {
        var swapped = $"(({Roles("Request", BackupContributor)}) OR !(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}))";

        Recognize(swapped).Should().Be(Recognize(WriteClause(Roles("Request", BackupContributor))));
    }

    /// <summary>
    /// Verifies lowercase keywords, sources, operators and attribute keys are recognised.
    /// </summary>
    [Test]
    public void Recognize_LowercaseKeywordsAndAttributes_SameResult()
    {
        var lower = "(not(actionmatches{'microsoft.authorization/roleassignments/write'}) or (@request[microsoft.authorization/roleassignments:roledefinitionid] forAnyOfAnyValues:guidequals {5e467623-bb1f-42f4-a55d-6e525e11384b} and @request[microsoft.authorization/roleassignments:principaltype] stringequalsignorecase {'serviceprincipal'}))";

        var result = Recognize(lower);

        AssertClause(result.Write, [BackupContributor], ["serviceprincipal"], null);
    }

    /// <summary>
    /// Verifies the symbolic forms of AND, OR and NOT give the same result.
    /// </summary>
    [Test]
    public void Recognize_SymbolicOperators_SameResult()
    {
        var symbolic = $"(!(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}) || ({Roles("Request", BackupContributor)} && {PrincipalTypes("Request", "User")})) && (!(ActionMatches{{'Microsoft.Authorization/roleAssignments/delete'}}) || {Roles("Resource", BackupContributor)})";
        var keyword = $"{WriteClause($"{Roles("Request", BackupContributor)} AND {PrincipalTypes("Request", "User")}")} AND {DeleteClause(Roles("Resource", BackupContributor))}";

        Recognize(symbolic).Should().Be(Recognize(keyword));
    }

    /// <summary>
    /// Verifies NOT without parentheses around the function is recognised.
    /// </summary>
    [Test]
    public void Recognize_NotWithoutParentheses_SameResult()
    {
        var text = $"(NOT ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}} OR {Roles("Request", BackupContributor)})";

        Recognize(text).Should().Be(Recognize(WriteClause(Roles("Request", BackupContributor))));
    }

    /// <summary>
    /// Verifies a single value without braces and a quoted GUID are recognised.
    /// </summary>
    [Test]
    public void Recognize_SingleValueWithoutBracesAndQuotedGuid_Recognised()
    {
        var text = WriteClause($"@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] GuidEquals '{BackupContributor}'");

        AssertClause(Recognize(text).Write, [BackupContributor], null, null);
    }

    /// <summary>
    /// Verifies semantic equality ignores value order and value case.
    /// </summary>
    [Test]
    public void Recognize_ReorderedAndUppercaseValues_EqualCondition()
    {
        var a = WriteClause(Roles("Request", BackupContributor, BackupReader));
        var b = WriteClause(Roles("Request", BackupReader.ToUpperInvariant(), BackupContributor));

        Recognize(b).Should().Be(Recognize(a));
    }

    /// <summary>
    /// Verifies an OR between constraints is not recognised.
    /// </summary>
    [Test]
    public void Recognize_OrBetweenConstraints_ReturnsNull()
        => AssertNotRecognised(WriteClause($"({Roles("Request", BackupContributor)}) OR ({PrincipalTypes("Request", "User")})"));

    /// <summary>
    /// Verifies an unknown attribute is not recognised.
    /// </summary>
    [Test]
    public void Recognize_UnknownAttribute_ReturnsNull()
        => AssertNotRecognised(WriteClause("@Request[Microsoft.Authorization/roleAssignments:Scope] StringEquals 'x'"));

    /// <summary>
    /// Verifies an unknown operator is not recognised.
    /// </summary>
    [Test]
    public void Recognize_UnknownOperator_ReturnsNull()
        => AssertNotRecognised(WriteClause($"@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAllOfAnyValues:GuidEquals {{{BackupContributor}}}"));

    /// <summary>
    /// Verifies a third clause is not recognised.
    /// </summary>
    [Test]
    public void Recognize_ThirdClause_ReturnsNull()
        => AssertNotRecognised($"{WriteClause(Roles("Request", BackupContributor))} AND {DeleteClause(Roles("Resource", BackupContributor))} AND {WriteClause(Roles("Request", BackupReader))}");

    /// <summary>
    /// Verifies the same action in two clauses is not recognised.
    /// </summary>
    [Test]
    public void Recognize_SameActionTwice_ReturnsNull()
        => AssertNotRecognised($"{WriteClause(Roles("Request", BackupContributor))} AND {WriteClause(Roles("Request", BackupReader))}");

    /// <summary>
    /// Verifies a Resource attribute in the write clause is not recognised.
    /// </summary>
    [Test]
    public void Recognize_ResourceSourceInWriteClause_ReturnsNull()
        => AssertNotRecognised(WriteClause(Roles("Resource", BackupContributor)));

    /// <summary>
    /// Verifies a Request attribute in the delete clause is not recognised.
    /// </summary>
    [Test]
    public void Recognize_RequestSourceInDeleteClause_ReturnsNull()
        => AssertNotRecognised(DeleteClause(Roles("Request", BackupContributor)));

    /// <summary>
    /// Verifies the same attribute twice in one clause is not recognised.
    /// </summary>
    [Test]
    public void Recognize_AttributeTwiceInClause_ReturnsNull()
        => AssertNotRecognised(WriteClause($"{Roles("Request", BackupContributor)} AND {Roles("Request", BackupReader)}"));

    /// <summary>
    /// Verifies a wildcard action is not recognised.
    /// </summary>
    [Test]
    public void Recognize_WildcardAction_ReturnsNull()
        => AssertNotRecognised($"(!(ActionMatches{{'Microsoft.Authorization/roleAssignments/*'}}) OR ({Roles("Request", BackupContributor)}))");

    /// <summary>
    /// Verifies a storage data-plane condition is not recognised.
    /// </summary>
    [Test]
    public void Recognize_StorageDataPlaneCondition_ReturnsNull() => AssertNotRecognised(StorageTagCondition);

    /// <summary>
    /// Verifies the client IP condition is not recognised.
    /// </summary>
    [Test]
    public void Recognize_ClientIpCondition_ReturnsNull() => AssertNotRecognised(ClientIpCondition);

    /// <summary>
    /// Verifies mixing AND and OR without parentheses is not recognised.
    /// </summary>
    [Test]
    public void Recognize_MixedAndOrWithoutParentheses_ReturnsNull()
        => AssertNotRecognised($"!(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}) OR {Roles("Request", BackupContributor)} AND {PrincipalTypes("Request", "User")}");

    /// <summary>
    /// Verifies a value on the left of a comparison is not recognised.
    /// </summary>
    [Test]
    public void Recognize_ValueOnLeft_ReturnsNull()
        => AssertNotRecognised(WriteClause($"'{BackupContributor}' GuidEquals @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId]"));

    /// <summary>
    /// Verifies an action without negation is not recognised.
    /// </summary>
    [Test]
    public void Recognize_ActionWithoutNegation_ReturnsNull()
        => AssertNotRecognised($"(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}} OR {Roles("Request", BackupContributor)})");

    /// <summary>
    /// Verifies malformed text is not recognised.
    /// </summary>
    [Test]
    public void Recognize_UnbalancedParentheses_ReturnsNull()
        => AssertNotRecognised(WriteClause(Roles("Request", BackupContributor)) + ")");

    /// <summary>
    /// Parses and recognises a condition, failing when it is not recognised.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <returns>The recognised condition.</returns>
    private static DelegationCondition Recognize(string text)
    {
        var result = DelegationConditionRecognizer.Recognize(ConditionParser.Parse(text));
        result.Should().NotBeNull();
        return result!;
    }

    /// <summary>
    /// Asserts that a condition is not recognised.
    /// </summary>
    /// <param name="text">The condition text.</param>
    private static void AssertNotRecognised(string text)
        => DelegationConditionRecognizer.Recognize(ConditionParser.Parse(text)).Should().BeNull();

    /// <summary>
    /// Asserts the inclusion lists of a clause.
    /// </summary>
    /// <param name="clause">The clause.</param>
    /// <param name="roles">Expected roles, or <c>null</c> for any.</param>
    /// <param name="types">Expected principal types, or <c>null</c> for any.</param>
    /// <param name="principals">Expected principals, or <c>null</c> for any.</param>
    private static void AssertClause(DelegationClause? clause, string[]? roles, string[]? types, string[]? principals)
    {
        clause.Should().NotBeNull();
        AssertSet(clause!.Roles, roles);
        AssertSet(clause.PrincipalTypes, types);
        AssertSet(clause.Principals, principals);
    }

    /// <summary>
    /// Asserts one inclusion constraint set.
    /// </summary>
    /// <param name="set">The constraint set.</param>
    /// <param name="expected">The expected values, or <c>null</c> for no constraint.</param>
    private static void AssertSet(ConstraintSet? set, string[]? expected)
    {
        if (expected is null)
        {
            set.Should().BeNull();
            return;
        }

        set.Should().NotBeNull();
        set!.IsExclusion.Should().BeFalse();
        set.Values.Should().Equal(expected);
    }
}
