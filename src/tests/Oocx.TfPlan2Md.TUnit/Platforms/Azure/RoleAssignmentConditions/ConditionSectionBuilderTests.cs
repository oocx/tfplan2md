using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for the condition section rules (spec P2, P5–P8, C1, C3–C5, W2, W5).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 6).
/// </summary>
public class ConditionSectionBuilderTests
{
    /// <summary>
    /// Verifies no section is built when both sides are null.
    /// </summary>
    [Test]
    public void Build_NullOnBothSides_NoSection()
    {
        Build("update", Side(null), Side(null)).Should().BeNull();
    }

    /// <summary>
    /// Verifies no section is built when both sides are empty or whitespace.
    /// </summary>
    [Test]
    public void Build_EmptyOnBothSides_NoSection()
    {
        Build("update", Side(string.Empty), Side("  \n")).Should().BeNull();
    }

    /// <summary>
    /// Verifies a create of a recognised condition gets the recognised verdict, version and table.
    /// </summary>
    [Test]
    public void Heading_CreateWithVersion_BoldLabelPlainVerdict()
    {
        var model = Build("create", Side(null), Side(Issue695, "2.0"))!;

        model.VersionText.Should().Be("ABAC v2.0");
        model.Verdict.Should().Be("role assignment delegation");
        model.Table!.Label.Should().BeNull();
        model.Table.Rows.Should().HaveCount(3);
        model.Warnings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a version change shows an arrow.
    /// </summary>
    [Test]
    public void Heading_VersionChanged_ShowsArrow()
    {
        var model = Build("update", Side(Example1ConstrainRoles, "1.0"), Side(Example2RolesAndPrincipalTypes, "2.0"))!;

        model.VersionText.Should().Be("ABAC v1.0 → v2.0");
    }

    /// <summary>
    /// Verifies a removed condition shows only the before version.
    /// </summary>
    [Test]
    public void Heading_ConditionRemoved_ShowsBeforeVersionOnly()
    {
        var model = Build("update", Side(Example1ConstrainRoles, "2.0"), Side(null, "2.0"))!;

        model.VersionText.Should().Be("ABAC v2.0");
        model.Verdict.Should().Be("removed");
    }

    /// <summary>
    /// Verifies a missing version leaves the version text out.
    /// </summary>
    [Test]
    public void Heading_NoVersion_OmitsParentheses()
    {
        Build("create", Side(null), Side(Example1ConstrainRoles))!.VersionText.Should().BeNull();
    }

    /// <summary>
    /// Verifies an identical condition is hidden by default on update.
    /// </summary>
    [Test]
    public void Build_UpdateIdenticalCondition_NoSectionByDefault()
    {
        Build("update", Side(Example1ConstrainRoles, "2.0"), Side(Example1ConstrainRoles, "2.0")).Should().BeNull();
    }

    /// <summary>
    /// Verifies an identical condition is shown as unchanged with --show-unchanged-values, without warnings.
    /// </summary>
    [Test]
    public void Build_UpdateIdenticalConditionShowUnchanged_VerdictUnchanged()
    {
        var model = Build("update", Side(Example7WriteOnly, "2.0"), Side(Example7WriteOnly, "2.0"), showUnchanged: true)!;

        model.Verdict.Should().Be("unchanged");
        model.Warnings.Should().BeEmpty();
        model.Table.Should().NotBeNull();
        model.RawView!.Before.Should().BeNull();
        model.RawView.After.Should().Be(Example7WriteOnly);
    }

    /// <summary>
    /// Verifies a version-only change is shown with verdict unchanged.
    /// </summary>
    [Test]
    public void Build_VersionOnlyChange_SectionShownVerdictUnchanged()
    {
        var model = Build("update", Side(Example1ConstrainRoles, "1.0"), Side(Example1ConstrainRoles, "2.0"))!;

        model.Verdict.Should().Be("unchanged");
        model.VersionText.Should().Be("ABAC v1.0 → v2.0");
        model.Warnings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a reformat-only update is reported as unchanged (reformatted) without a change list.
    /// </summary>
    [Test]
    public void Build_ReformattedOnly_VerdictUnchangedReformatted()
    {
        var compact = string.Join(' ', Example1ConstrainRoles.Split(['\n', ' '], StringSplitOptions.RemoveEmptyEntries));

        var model = Build("update", Side(Example1ConstrainRoles), Side(compact))!;

        model.Verdict.Should().Be("unchanged (reformatted)");
        model.Changes.Should().BeEmpty();
        model.Table!.Label.Should().BeNull();
    }

    /// <summary>
    /// Verifies a reorder-only update is reported as unchanged (reformatted).
    /// </summary>
    [Test]
    public void Build_ReorderedValuesOnly_VerdictUnchangedReformatted()
    {
        var model = Build("update", Side(WriteClause(Roles("Request", BackupReader, BackupContributor))), Side(WriteClause(Roles("Request", BackupContributor, BackupReader))))!;

        model.Verdict.Should().Be("unchanged (reformatted)");
    }

    /// <summary>
    /// Verifies a semantic update lists changes and shows the after state without a label.
    /// </summary>
    [Test]
    public void Build_SemanticUpdate_ChangedWithChangeListAndAfterTable()
    {
        var model = Build("update", Side(Example7WriteOnly), Side(Example1ConstrainRoles))!;

        model.Verdict.Should().Be("changed");
        model.Changes.Select(ConditionCellFormatter.Markdown).Should().Equal("Remove roles: now restricted");
        model.Table!.Label.Should().BeNull();
        ConditionCellFormatter.Markdown(model.Table.Rows[1].Roles).Should().Contain("Backup Contributor");
        model.RawView!.Before.Should().Be(Example7WriteOnly);
        model.RawView.After.Should().Be(Example1ConstrainRoles);
    }

    /// <summary>
    /// Verifies removing an unrecognised condition raises W5.
    /// </summary>
    [Test]
    public void Build_UpdateRemovesUnrecognisedCondition_RaisesW5()
    {
        var model = Build("update", Side(ClientIpCondition), Side(null))!;

        model.Warnings.Should().ContainSingle().Which.Should().Be(ConditionWarnings.ConditionRemoved);
        model.Table.Should().BeNull();
    }

    /// <summary>
    /// Verifies emptying a condition raises W5.
    /// </summary>
    [Test]
    public void Build_UpdateEmptiesCondition_RaisesW5()
    {
        Build("update", Side(Example1ConstrainRoles), Side(string.Empty))!.Warnings.Should().Contain(ConditionWarnings.ConditionRemoved);
    }

    /// <summary>
    /// Verifies a whitespace-only after side raises W5 and labels the before table.
    /// </summary>
    [Test]
    public void Build_UpdateWhitespaceOnlyCondition_RaisesW5()
    {
        var model = Build("update", Side(Example1ConstrainRoles), Side(" \n "))!;

        model.Warnings.Should().Contain(ConditionWarnings.ConditionRemoved);
        model.Table!.Label.Should().Be("Before the change:");
    }

    /// <summary>
    /// Verifies an added condition labels the after table and raises W2 warnings for the after side.
    /// </summary>
    [Test]
    public void Build_UpdateAddsCondition_AfterLabelAndWarnings()
    {
        var model = Build("update", Side(null), Side(Example7WriteOnly))!;

        model.Verdict.Should().Be("added");
        model.Table!.Label.Should().Be("After the change:");
        model.Warnings.Should().ContainSingle().Which.Severity.Should().Be(ConditionWarningSeverity.Medium);
    }

    /// <summary>
    /// Verifies no table is shown when neither side is recognised.
    /// </summary>
    [Test]
    public void Build_NeitherRecognised_NoTable()
    {
        var model = Build("update", Side(ClientIpCondition), Side(StorageTagCondition))!;

        model.Verdict.Should().Be("changed");
        model.Table.Should().BeNull();
        model.Changes.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a delete shows the table without warnings or a change list.
    /// </summary>
    [Test]
    public void Build_Delete_RaisesNoWarnings()
    {
        var model = Build("delete", Side(Example7WriteOnly), Side(null))!;

        model.Verdict.Should().Be("role assignment delegation");
        model.Warnings.Should().BeEmpty();
        model.Changes.Should().BeEmpty();
        model.Table.Should().NotBeNull();
        model.RawView!.After.Should().Be(Example7WriteOnly);
    }

    /// <summary>
    /// Verifies an unchanged condition raises no warnings even if it would warrant some.
    /// </summary>
    [Test]
    public void Build_UnchangedText_RaisesNoWarnings()
    {
        Build("update", Side(Example7WriteOnly), Side(Example7WriteOnly), showUnchanged: true)!.Warnings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies an unrecognised condition on create gets no summary and no warnings.
    /// </summary>
    [Test]
    public void Build_CreateUnrecognised_NotSummarisedWithoutWarnings()
    {
        var model = Build("create", Side(null), Side(StorageTagCondition))!;

        model.Verdict.Should().Be("not summarised");
        model.Warnings.Should().BeEmpty();
        model.Table.Should().BeNull();
        model.RawView!.ReferencedIds.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies a sensitive condition shows only its heading.
    /// </summary>
    [Test]
    public void Build_SensitiveCondition_HeadingOnlyNoWarnings()
    {
        var model = Build("create", Side(null), Side(Example7WriteOnly, "2.0", sensitive: true))!;

        model.Verdict.Should().Be("(sensitive)");
        model.Warnings.Should().BeEmpty();
        model.Table.Should().BeNull();
        model.RawView.Should().BeNull();
    }

    /// <summary>
    /// Verifies a sensitive condition is shown in full with --show-sensitive.
    /// </summary>
    [Test]
    public void Build_SensitiveConditionWithShowSensitive_FullSection()
    {
        var model = Build("create", Side(null), Side(Example7WriteOnly, "2.0", sensitive: true), showSensitive: true)!;

        model.Verdict.Should().Be("role assignment delegation");
        model.Warnings.Should().NotBeEmpty();
        model.RawView.Should().NotBeNull();
    }

    /// <summary>
    /// Verifies a condition known after apply shows only its heading.
    /// </summary>
    [Test]
    public void Build_UnknownCondition_HeadingKnownAfterApplyNoWarnings()
    {
        var model = Build("create", Side(null), new ConditionSide(null, null, IsSensitive: false, IsUnknown: true))!;

        model.Verdict.Should().Be("(known after apply)");
        model.Warnings.Should().BeEmpty();
        model.RawView.Should().BeNull();
    }

    /// <summary>
    /// Creates a side.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="version">The version.</param>
    /// <param name="sensitive">Whether the side is sensitive.</param>
    /// <returns>The side.</returns>
    private static ConditionSide Side(string? text, string? version = null, bool sensitive = false)
        => new(text, version, sensitive, IsUnknown: false);

    /// <summary>
    /// Builds a section with built-in role names.
    /// </summary>
    /// <param name="action">The Terraform action.</param>
    /// <param name="before">The before side.</param>
    /// <param name="after">The after side.</param>
    /// <param name="showUnchanged">Whether --show-unchanged-values is set.</param>
    /// <param name="showSensitive">Whether --show-sensitive is set.</param>
    /// <returns>The model.</returns>
    private static ConditionSectionModel? Build(string action, ConditionSide before, ConditionSide after, bool showUnchanged = false, bool showSensitive = false)
    {
        var context = new RenderContext(showSensitive, showUnchanged, ignoreAzureIdCaseChanges: false, RenderTarget.AzureDevOps, DetailsDisplayMode.Auto);
        return ConditionSectionBuilder.Build(
            new ConditionInput(before, after, action, "azurerm_role_assignment.test"),
            context,
            AzureRoleDefinitionResolver.CreateBuiltIn(),
            new NullPrincipalMapper());
    }
}
