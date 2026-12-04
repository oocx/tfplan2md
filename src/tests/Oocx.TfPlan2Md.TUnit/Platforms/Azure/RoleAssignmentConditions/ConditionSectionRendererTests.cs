using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for the condition section markup (spec P2–P4, W1, D4, D5).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
public class ConditionSectionRendererTests
{
    /// <summary>
    /// Verifies the heading line and the summary table of the #695 condition.
    /// </summary>
    [Test]
    public void Render_Issue695Condition_HeadingAndTable()
    {
        var markdown = Render("create", null, Issue695, version: "2.0");

        markdown.Should().StartWith("**Condition (ABAC v2.0):** role assignment delegation\n\n| Action |");
        markdown.Should().Contain("| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |\n");
        markdown.Should().Contain("| Remove roles (`roleAssignments/delete`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |\n");
        markdown.Should().Contain("| Any other action | not restricted by this condition | | |\n");
    }

    /// <summary>
    /// Verifies warnings are a bullet list ordered by severity, with icons and labels.
    /// </summary>
    [Test]
    public void Render_Warnings_BulletListOrderedBySeverityWithIconsAndLabels()
    {
        var markdown = Render("update", Example1ConstrainRoles, WriteClause(Roles("Request", Owner)));

        markdown.Should().Contain(
            "- ⚠️ **High:** `Assign roles` allows the privileged role 🛡️ Owner. The delegate can grant this role and escalate privileges.\n"
            + "- ⚠️ **Medium:** `Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed.\n\n"
            + "Changes:\n\n");
    }

    /// <summary>
    /// Verifies a Low warning uses the information icon.
    /// </summary>
    [Test]
    public void Render_LowWarning_InformationIcon()
    {
        var markdown = Render("create", null, $"{WriteClause(Roles("Request", BackupReader, BackupContributor))} AND {DeleteClause(Roles("Resource", BackupReader))}");

        markdown.Should().Contain("- ℹ️ **Low:** `Assign roles` and `Remove roles` allow different roles:");
    }

    /// <summary>
    /// Verifies the update order: change list, then the after table, then the raw diff.
    /// </summary>
    [Test]
    public void Render_Update_ChangeListThenTableAfterThenRawDiff()
    {
        var markdown = Render("update", Example7WriteOnly, Example1ConstrainRoles);

        var changes = markdown.IndexOf("Changes:\n\n- Remove roles: now restricted\n", StringComparison.Ordinal);
        var table = markdown.IndexOf("| Action |", StringComparison.Ordinal);
        var raw = markdown.IndexOf("<summary>Raw condition</summary>", StringComparison.Ordinal);
        changes.Should().BeGreaterThan(0);
        table.Should().BeGreaterThan(changes);
        raw.Should().BeGreaterThan(table);
        markdown.Should().NotContain("Before the change:");
    }

    /// <summary>
    /// Verifies a reformat-only update has no change list but shows the table.
    /// </summary>
    [Test]
    public void Render_ReformattedOnly_NoChangeListTableShown()
    {
        var compact = string.Join(' ', Example1ConstrainRoles.Split(['\n', ' '], StringSplitOptions.RemoveEmptyEntries));

        var markdown = Render("update", Example1ConstrainRoles, compact);

        markdown.Should().StartWith("**Condition:** unchanged (reformatted)\n\n| Action |");
        markdown.Should().NotContain("Changes:");
    }

    /// <summary>
    /// Verifies the label of a table that shows only the before side.
    /// </summary>
    [Test]
    public void Render_OnlyBeforeRecognised_TableLabelledBefore()
    {
        Render("update", Example1ConstrainRoles, ClientIpCondition).Should().Contain("Before the change:\n\n| Action |");
    }

    /// <summary>
    /// Verifies the label of a table that shows only the after side.
    /// </summary>
    [Test]
    public void Render_OnlyAfterRecognised_TableLabelledAfter()
    {
        Render("update", ClientIpCondition, Example1ConstrainRoles).Should().Contain("After the change:\n\n| Action |");
    }

    /// <summary>
    /// Verifies a recognised delete shows a table without change list or warnings.
    /// </summary>
    [Test]
    public void Render_DeleteRecognised_TableWithoutChangeListOrWarnings()
    {
        var markdown = Render("delete", Example7WriteOnly, null);

        markdown.Should().Contain("| Action |");
        markdown.Should().NotContain("Changes:");
        markdown.Should().NotContain("**Medium:**");
    }

    /// <summary>
    /// Verifies an unrecognised condition gets the not summarised verdict, the raw view and no warnings.
    /// </summary>
    [Test]
    public void Render_UnrecognisedCondition_NotSummarisedWithRawViewAndNoWarnings()
    {
        var markdown = Render("create", null, ClientIpCondition);

        markdown.Should().Be("**Condition:** not summarised\n\n<details>\n<summary>Raw condition</summary>\n\n```\nrequest.clientip != '10.0.0.0/24'\n```\n\n</details>\n");
    }

    /// <summary>
    /// Verifies values keep the source order.
    /// </summary>
    [Test]
    public void Render_Table_ValuesInSourceOrder()
    {
        Render("create", null, WriteClause(Roles("Request", BackupReader, BackupContributor)))
            .Should().Contain("| 🛡️ Backup Reader, 🛡️ Backup Contributor |");
    }

    /// <summary>
    /// Verifies an exclusion cell is prefixed with all except.
    /// </summary>
    [Test]
    public void Render_Table_ExclusionPrefixedAllExcept()
    {
        Render("create", null, Example8AllExceptPrivileged)
            .Should().Contain("| all except 🛡️ Owner, 🛡️ Role Based Access Control Administrator, 🛡️ User Access Administrator | any | any |");
    }

    /// <summary>
    /// Verifies an unconstrained column shows any.
    /// </summary>
    [Test]
    public void Render_Table_UnconstrainedColumnShowsAny()
    {
        Render("create", null, Example7WriteOnly).Should().Contain("| 🛡️ Backup Contributor, 🛡️ Backup Reader | any | any |");
    }

    /// <summary>
    /// Verifies an action without a clause is not restricted.
    /// </summary>
    [Test]
    public void Render_Table_ActionWithoutClauseNotRestricted()
    {
        Render("create", null, Example7WriteOnly).Should().Contain("| Remove roles (`roleAssignments/delete`) | not restricted by this condition | | |");
    }

    /// <summary>
    /// Verifies principal types match case-insensitively and unknown types stay plain.
    /// </summary>
    [Test]
    public void Render_Table_PrincipalTypeCaseInsensitiveIcon()
    {
        Render("create", null, WriteClause($"{Roles("Request", BackupReader)} AND {PrincipalTypes("Request", "serviceprincipal", "ForeignGroup")}"))
            .Should().Contain("| 💻 ServicePrincipal, ForeignGroup |");
    }

    /// <summary>
    /// Verifies a free-text version (azapi <c>conditionVersion</c>) with markdown and HTML characters is escaped in the heading.
    /// </summary>
    [Test]
    public void Render_VersionWithMarkdownAndHtml_EscapedInHeading()
    {
        var markdown = Render("create", null, Issue695, version: "2.0 *x* <b>|");

        markdown.Should().StartWith("**Condition (ABAC v2.0 \\*x\\* &lt;b&gt;&#124;):** role assignment delegation\n\n");
        markdown.Should().NotContain("<b>");
    }

    /// <summary>
    /// Verifies a mapped name with markdown characters is escaped.
    /// </summary>
    [Test]
    public void Render_Table_MappedNameWithPipeEscaped()
    {
        var mapper = new PrincipalMapper(
            new Dictionary<string, string> { [MarketingGroup] = "Mark|eting *team* `x`" },
            new Dictionary<string, string> { [MarketingGroup] = "Group" });

        var markdown = Render("create", null, WriteClause(Principals("Request", MarketingGroup)), principalMapper: mapper);

        markdown.Should().Contain("| 👥 Mark&#124;eting \\*team\\* \\`x\\` |");
    }

    /// <summary>
    /// Verifies an unresolved principal is shown as a code span.
    /// </summary>
    [Test]
    public void Render_UnresolvedPrincipal_ShownAsCodeSpanGuid()
    {
        Render("create", null, Example4VirtualMachines).Should().Contain($"| `{DaraUser}` |");
    }

    /// <summary>
    /// Verifies the raw view keeps the condition text character for character.
    /// </summary>
    [Test]
    public void Render_RawView_ContainsConditionTextCharacterForCharacter()
    {
        var markdown = Render("create", null, Example1ConstrainRoles);

        markdown.Should().Contain("```\n" + Example1ConstrainRoles + "\n```\n");
    }

    /// <summary>
    /// Verifies the storage condition with braces, angle brackets, pipe and star is not reformatted.
    /// </summary>
    [Test]
    public void Render_RawView_StorageConditionKeptVerbatim()
    {
        var markdown = Render("create", null, StorageTagCondition);

        markdown.Should().Contain("```\n" + StorageTagCondition + "\n```\n");
        markdown.Should().NotContain("Referenced ID");
    }

    /// <summary>
    /// Verifies the Referenced IDs table lists every GUID of both sides.
    /// </summary>
    [Test]
    public void Render_RawView_ReferencedIdsListEveryGuidOnBothSides()
    {
        var markdown = Render("update", WriteClause(Roles("Request", BackupReader)), WriteClause($"{Roles("Request", BackupContributor)} AND {Principals("Request", DaraUser)}"));

        markdown.Should().Contain("| Referenced ID | Resolved as |\n| ------------- | ----------- |\n"
            + $"| `{BackupReader}` | 🛡️ Backup Reader |\n"
            + $"| `{BackupContributor}` | 🛡️ Backup Contributor |\n"
            + $"| `{DaraUser}` | not resolved |\n");
    }

    /// <summary>
    /// Verifies a condition without GUIDs has no Referenced IDs table.
    /// </summary>
    [Test]
    public void Render_ConditionWithoutGuids_NoReferencedIdsTable()
    {
        Render("create", null, ClientIpCondition).Should().NotContain("Referenced ID");
    }

    /// <summary>
    /// Verifies a malformed condition still lists its GUIDs, unresolved.
    /// </summary>
    [Test]
    public void Render_MalformedConditionWithGuids_GuidsListedNotResolved()
    {
        var markdown = Render("create", null, WriteClause(Roles("Request", BackupReader)) + ")");

        markdown.Should().Contain("not summarised");
        markdown.Should().Contain($"| `{BackupReader}` | not resolved |");
    }

    /// <summary>
    /// Verifies the Azure DevOps raw diff is an inline diff.
    /// </summary>
    [Test]
    public void Render_RawDiff_AzureDevOpsUsesInlineDiff()
    {
        var markdown = Render("update", Example1ConstrainRoles, Example2RolesAndPrincipalTypes);

        markdown.Should().Contain("<pre");
        markdown.Should().NotContain("```diff");
    }

    /// <summary>
    /// Verifies the GitHub raw diff is a simple diff fence.
    /// </summary>
    [Test]
    public void Render_RawDiff_GitHubUsesSimpleDiffFence()
    {
        Render("update", Example1ConstrainRoles, Example2RolesAndPrincipalTypes, target: RenderTarget.GitHub).Should().Contain("```diff\n- (");
    }

    /// <summary>
    /// Verifies angle brackets and braces are escaped in the inline diff.
    /// </summary>
    [Test]
    public void Render_RawView_AngleBracketsAndBracesEscapedInInlineDiff()
    {
        var markdown = Render("update", ClientIpCondition, StorageTagCondition);

        markdown.Should().Contain("&lt;$key_case_sensitive$&gt;");
        markdown.Should().NotContain("<$key_case_sensitive$>");
    }

    /// <summary>
    /// Verifies a symbolic OR in an inline diff keeps the blank line before the Referenced IDs table.
    /// </summary>
    [Test]
    public void Render_InlineDiffWithPipes_ReferencedIdsTableSeparatedByBlankLine()
    {
        var before = $"!(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}) || {Roles("Request", BackupReader)}";
        var after = $"!(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}) || {Roles("Request", BackupContributor)}";

        var markdown = Render("update", before, after);

        markdown.Should().Contain("</code></pre>\n\n| Referenced ID |");
    }

    /// <summary>
    /// Builds and renders a section through the markdown writer.
    /// </summary>
    /// <param name="action">The Terraform action.</param>
    /// <param name="before">Before text.</param>
    /// <param name="after">After text.</param>
    /// <param name="version">The version for both sides.</param>
    /// <param name="target">The render target.</param>
    /// <param name="principalMapper">Optional principal mapper.</param>
    /// <returns>The markdown.</returns>
    private static string Render(string action, string? before, string? after, string? version = null, RenderTarget target = RenderTarget.AzureDevOps, IPrincipalMapper? principalMapper = null)
    {
        var context = new RenderContext(false, false, false, target, DetailsDisplayMode.Auto);
        var model = ConditionSectionBuilder.Build(
            new ConditionInput(new ConditionSide(before, version, false, false), new ConditionSide(after, version, false, false), action, "azurerm_role_assignment.test"),
            context,
            AzureRoleDefinitionResolver.CreateBuiltIn(),
            principalMapper ?? new NullPrincipalMapper())!;
        var writer = new MarkdownWriter();
        ConditionSectionRenderer.Render(writer, model, context);
        return writer.Build();
    }
}
