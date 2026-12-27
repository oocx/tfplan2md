using AwesomeAssertions;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for the per-action change list of a condition update (spec C2, C4).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
public class ConditionChangeListTests
{
    /// <summary>
    /// Verifies a role added on both actions is listed per action.
    /// </summary>
    [Test]
    public void ChangeList_RoleAddedOnBothActions_ListsAddedPerAction()
    {
        var before = Both(Roles("Request", BackupReader), Roles("Resource", BackupReader));
        var after = Both(Roles("Request", BackupReader, StorageQueueDataReader), Roles("Resource", BackupReader, StorageQueueDataReader));

        Changes(before, after).Should().Equal(
            "Assign roles — allowed roles: added 🛡️ Storage Queue Data Reader",
            "Remove roles — allowed roles: added 🛡️ Storage Queue Data Reader");
    }

    /// <summary>
    /// Verifies a removed role is listed with its added counterpart.
    /// </summary>
    [Test]
    public void ChangeList_RoleRemoved_ListsRemoved()
    {
        var before = WriteClause(Roles("Request", StorageBlobDataReader, StorageBlobDataContributor));
        var after = WriteClause(Roles("Request", StorageBlobDataReader, StorageQueueDataReader));

        Changes(before, after).Should().Equal(
            "Assign roles — allowed roles: added 🛡️ Storage Queue Data Reader; removed 🛡️ Storage Blob Data Contributor");
    }

    /// <summary>
    /// Verifies changed principal types list added and removed types.
    /// </summary>
    [Test]
    public void ChangeList_PrincipalTypesChanged_ListsAddedAndRemoved()
    {
        var before = DeleteClause($"{Roles("Resource", BackupReader)} AND {PrincipalTypes("Resource", "ServicePrincipal")}");
        var after = DeleteClause($"{Roles("Resource", BackupReader)} AND {PrincipalTypes("Resource", "Group")}");

        Changes(before, after).Should().Equal(
            "Remove roles — allowed principal types: added 👥 Group; removed 💻 ServicePrincipal");
    }

    /// <summary>
    /// Verifies a new clause is reported as now restricted.
    /// </summary>
    [Test]
    public void ChangeList_ClauseAdded_NowRestricted()
    {
        Changes(Example7WriteOnly, Example1ConstrainRoles).Should().Equal("Remove roles: now restricted");
    }

    /// <summary>
    /// Verifies a dropped clause is reported as no longer restricted.
    /// </summary>
    [Test]
    public void ChangeList_ClauseRemoved_NoLongerRestricted()
    {
        Changes(Example1ConstrainRoles, Example7WriteOnly).Should().Equal("Remove roles: no longer restricted");
    }

    /// <summary>
    /// Verifies an inclusion/exclusion switch shows the old and the new cell.
    /// </summary>
    [Test]
    public void ChangeList_InclusionToExclusion_ShowsOldAndNewCells()
    {
        var before = WriteClause(Roles("Request", BackupReader));
        var after = WriteClause(RolesExcept("Request", Owner));

        Changes(before, after).Should().Equal("Assign roles — allowed roles: 🛡️ Backup Reader → all except 🛡️ Owner");
    }

    /// <summary>
    /// Verifies a change from any to a list shows the old and the new cell.
    /// </summary>
    [Test]
    public void ChangeList_AnyToList_ShowsOldAndNewCells()
    {
        var before = WriteClause(Roles("Request", BackupReader));
        var after = WriteClause($"{Roles("Request", BackupReader)} AND {PrincipalTypes("Request", "User")}");

        Changes(before, after).Should().Equal("Assign roles — allowed principal types: any → 👤 User");
    }

    /// <summary>
    /// Verifies a growing exclusion list is labelled as excluded.
    /// </summary>
    [Test]
    public void ChangeList_ExclusionListGrows_UsesExcludedLabel()
    {
        var before = WriteClause(RolesExcept("Request", Owner));
        var after = WriteClause(RolesExcept("Request", Owner, UserAccessAdministrator));

        Changes(before, after).Should().Equal("Assign roles — excluded roles: added 🛡️ User Access Administrator");
    }

    /// <summary>
    /// Verifies reordered values produce no change items.
    /// </summary>
    [Test]
    public void ChangeList_ReorderedValues_Empty()
    {
        Changes(WriteClause(Roles("Request", BackupReader, BackupContributor)), WriteClause(Roles("Request", BackupContributor, BackupReader))).Should().BeEmpty();
    }

    /// <summary>
    /// Builds a two-clause condition.
    /// </summary>
    /// <param name="write">Write constraints.</param>
    /// <param name="delete">Delete constraints.</param>
    /// <returns>The condition text.</returns>
    private static string Both(string write, string delete) => $"{WriteClause(write)} AND {DeleteClause(delete)}";

    /// <summary>
    /// Builds the change list between two recognised conditions with built-in role names.
    /// </summary>
    /// <param name="before">Before text.</param>
    /// <param name="after">After text.</param>
    /// <returns>The change items as markdown.</returns>
    private static List<string> Changes(string before, string after)
    {
        var references = ConditionReferenceResolver.Resolve(before, after, AzureRoleDefinitionResolver.CreateBuiltIn(), new NullPrincipalMapper(), "test");
        return ConditionChangeList.Build(
            DelegationConditionRecognizer.Recognize(ConditionParser.Parse(before))!,
            DelegationConditionRecognizer.Recognize(ConditionParser.Parse(after))!,
            references).Select(ConditionCellFormatter.Markdown).ToList();
    }
}
