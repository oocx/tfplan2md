using AwesomeAssertions;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for the delegation warnings W2a–W2d and the privileged-role rule W3.
/// Related feature: docs/features/159-abac-condition-display/design.md (sections 3 and 4).
/// </summary>
public class ConditionWarningsTests
{
    /// <summary>
    /// Verifies a condition with only a delete clause raises W2a (High).
    /// </summary>
    [Test]
    public void Warnings_DeleteClauseOnly_RaisesW2aHigh()
    {
        var warnings = Warn(DeleteClause(Roles("Resource", BackupReader)));

        warnings.Should().ContainSingle();
        warnings[0].Severity.Should().Be(ConditionWarningSeverity.High);
        ConditionCellFormatter.Markdown(warnings[0].Text).Should().Be("`Assign roles` is not restricted by this condition. Any role may be assigned to any principal.");
    }

    /// <summary>
    /// Verifies a condition with only a write clause raises W2b (Medium).
    /// </summary>
    [Test]
    public void Warnings_WriteClauseOnly_RaisesW2bMedium()
    {
        var warnings = Warn(Example7WriteOnly);

        warnings.Should().ContainSingle();
        warnings[0].Severity.Should().Be(ConditionWarningSeverity.Medium);
        ConditionCellFormatter.Markdown(warnings[0].Text).Should().Be("`Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed.");
    }

    /// <summary>
    /// Verifies different role lists raise one W2c (Low) with both cells.
    /// </summary>
    [Test]
    public void Warnings_DifferentRoles_RaisesOneW2cLow()
    {
        var warnings = Warn($"{WriteClause(Roles("Request", BackupReader, BackupContributor))} AND {DeleteClause(Roles("Resource", BackupReader))}");

        warnings.Should().ContainSingle();
        warnings[0].Severity.Should().Be(ConditionWarningSeverity.Low);
        ConditionCellFormatter.Markdown(warnings[0].Text).Should().Be("`Assign roles` and `Remove roles` allow different roles: `Assign roles` allows 🛡️ Backup Reader, 🛡️ Backup Contributor; `Remove roles` allows 🛡️ Backup Reader.");
    }

    /// <summary>
    /// Verifies two differing dimensions raise two W2c warnings, roles first.
    /// </summary>
    [Test]
    public void Warnings_DifferentRolesAndPrincipalTypes_RaisesTwoW2c()
    {
        var write = WriteClause($"{Roles("Request", BackupReader)} AND {PrincipalTypes("Request", "User")}");
        var delete = DeleteClause($"{Roles("Resource", BackupContributor)} AND {PrincipalTypes("Resource", "Group")}");

        var warnings = Warn($"{write} AND {delete}");

        warnings.Should().HaveCount(2);
        ConditionCellFormatter.Markdown(warnings[0].Text).Should().Contain("allow different roles");
        ConditionCellFormatter.Markdown(warnings[1].Text).Should().Be("`Assign roles` and `Remove roles` allow different principal types: `Assign roles` allows 👤 User; `Remove roles` allows 👥 Group.");
    }

    /// <summary>
    /// Verifies an inclusion of Owner and User Access Administrator raises one W2d per role, in value order.
    /// </summary>
    [Test]
    public void Warnings_InclusionWithOwnerAndUaa_RaisesW2dPerRole()
    {
        var warnings = Warn(WriteClause(Roles("Request", UserAccessAdministrator, BackupReader, Owner)));

        var privileged = warnings.Where(warning => ConditionCellFormatter.Markdown(warning.Text).Contains("privileged", StringComparison.Ordinal)).ToList();
        privileged.Should().HaveCount(2);
        privileged.Should().OnlyContain(warning => warning.Severity == ConditionWarningSeverity.High);
        ConditionCellFormatter.Markdown(privileged[0].Text).Should().Be("`Assign roles` allows the privileged role 🛡️ User Access Administrator. The delegate can grant this role and escalate privileges.");
        ConditionCellFormatter.Markdown(privileged[1].Text).Should().Contain("🛡️ Owner.");
    }

    /// <summary>
    /// Verifies an exclusion of Owner only raises W2d for the two privileged roles it does not exclude.
    /// </summary>
    [Test]
    public void Warnings_ExclusionOfOwnerOnly_RaisesW2dForUaaAndRbacAdmin()
    {
        var warnings = Warn($"{WriteClause(RolesExcept("Request", Owner))} AND {DeleteClause(RolesExcept("Resource", Owner))}");

        warnings.Select(warning => ConditionCellFormatter.Markdown(warning.Text)).Should().Equal(
            "`Assign roles` allows the privileged role 🛡️ User Access Administrator. The delegate can grant this role and escalate privileges.",
            "`Assign roles` allows the privileged role 🛡️ Role Based Access Control Administrator. The delegate can grant this role and escalate privileges.");
    }

    /// <summary>
    /// Verifies Microsoft's "all except" example raises nothing.
    /// </summary>
    [Test]
    public void Warnings_ExclusionOfAllThreePrivileged_RaisesNoW2d()
    {
        Warn(Example8AllExceptPrivileged).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a write clause without a role constraint allows all three privileged roles.
    /// </summary>
    [Test]
    public void Warnings_WriteClauseWithAnyRoles_RaisesW2dForAllThree()
    {
        var text = $"{WriteClause(PrincipalTypes("Request", "User"))} AND {DeleteClause(PrincipalTypes("Resource", "User"))}";

        var warnings = Warn(text);

        warnings.Should().HaveCount(3);
        warnings.Should().OnlyContain(warning => ConditionCellFormatter.Markdown(warning.Text).Contains("privileged role", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies a custom role GUID is never privileged.
    /// </summary>
    [Test]
    public void Warnings_CustomRoleGuid_NeverPrivileged()
    {
        const string custom = "dddddddd-0000-0000-0000-000000000001";
        var text = $"{WriteClause(Roles("Request", custom))} AND {DeleteClause(Roles("Resource", custom))}";

        Warn(text).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies Contributor is not privileged.
    /// </summary>
    [Test]
    public void Warnings_ContributorAllowed_NotPrivileged()
    {
        var text = $"{WriteClause(Roles("Request", Contributor))} AND {DeleteClause(Roles("Resource", Contributor))}";

        Warn(text).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a correct "Constrain roles and principal types" template raises nothing.
    /// </summary>
    [Test]
    public void Warnings_ConstrainRolesAndPrincipalTypesTemplate_RaisesNothing()
    {
        Warn(Example2RolesAndPrincipalTypes).Should().BeEmpty();
        Warn(Issue695).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies the privileged-role list matches the built-in role catalog names.
    /// </summary>
    [Test]
    public void PrivilegedRoles_AllThree_MatchBuiltInCatalogNames()
    {
        var resolver = AzureRoleDefinitionResolver.CreateBuiltIn();

        PrivilegedAzureRoles.All.Should().HaveCount(3);
        foreach (var (id, name) in PrivilegedAzureRoles.All)
        {
            resolver.GetRoleDefinition(id, null).Name.Should().Be(name);
        }
    }

    /// <summary>
    /// Recognises a condition and raises its delegation warnings with built-in role names.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <returns>The warnings.</returns>
    private static IReadOnlyList<ConditionWarning> Warn(string text)
    {
        var condition = DelegationConditionRecognizer.Recognize(ConditionParser.Parse(text))!;
        condition.Should().NotBeNull();
        var references = ConditionReferenceResolver.Resolve(text, null, AzureRoleDefinitionResolver.CreateBuiltIn(), new NullPrincipalMapper(), "test");
        return ConditionWarnings.ForDelegation(condition, references);
    }
}
