using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift.DriftClassificationTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests classifying member collection drift against membership resources (C8).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
public class DriftMemberClassificationTests
{
    private const string Bob = "00000002-aaaa-4bbb-8ccc-000000000002";
    private const string Eve = "00000003-aaaa-4bbb-8ccc-000000000003";
    private const string Alice = "00000001-aaaa-4bbb-8ccc-000000000001";

    private static Resource AdGroup(string[] before, string[] after)
        => Res(["update"],
            "{\"id\":\"group-1\",\"display_name\":\"Admins\",\"members\":" + L(before) + "}",
            "{\"id\":\"group-1\",\"display_name\":\"Admins\",\"members\":" + L(after) + "}",
            "azuread_group.admins", "azuread_group");

    private static string AdMember(string address, string member, string group = "group-1")
        => State(address, "azuread_group_member", $"{{\"group_object_id\":\"{group}\",\"member_object_id\":\"{member}\"}}");

    private static Resource Team(string attribute, string[] before, string[] after)
        => Res(["update"],
            $"{{\"id\":\"team-1\",\"name\":\"platform\",\"{attribute}\":{L(before)}}}",
            $"{{\"id\":\"team-1\",\"name\":\"platform\",\"{attribute}\":{L(after)}}}",
            "azuredevops_team.platform", "azuredevops_team");

    private static IReadOnlyList<ClassifiedDriftElement> Matched(ReportModel model)
        => model.MatchedDrift.Should().ContainSingle().Subject.Parents.Should().ContainSingle().Subject.Elements;

    [Test]
    public void Classify_AzureAdMemberManaged_GroupsAsMatched()
    {
        var model = Build(Plan([AdGroup([Alice], [Alice, Bob])], [AdMember("azuread_group_member.bob", Bob)])).Model;

        var element = Matched(model).Should().ContainSingle().Subject;
        (element.Change, element.Name, element.ChildAddress).Should().Be((DriftElementChange.Added, Bob, "azuread_group_member.bob"));
        model.CollectionDrift.Should().BeEmpty();
    }

    [Test]
    public void Classify_AzureDevOpsGroupMembershipListingSeveralMembers_MatchesEach()
    {
        var group = Res(["update"],
            "{\"descriptor\":\"vssgp.release\",\"display_name\":\"Release\",\"members\":[]}",
            "{\"descriptor\":\"vssgp.release\",\"display_name\":\"Release\",\"members\":" + L("aad.one", "aad.two") + "}",
            "azuredevops_group.release", "azuredevops_group");
        var membership = State("azuredevops_group_membership.release", "azuredevops_group_membership", "{\"group\":\"vssgp.release\",\"members\":" + L("aad.one", "AAD.TWO") + "}");

        var elements = Matched(Build(Plan([group], [membership])).Model);

        elements.Select(element => (element.Name, element.ChildAddress)).Should().Equal(
            ("aad.one", "azuredevops_group_membership.release"),
            ("aad.two", "azuredevops_group_membership.release"));
    }

    [Test]
    public void Classify_AzureDevOpsTeamMembersManaged_GroupsAsMatched()
    {
        var members = State("azuredevops_team_members.platform", "azuredevops_team_members", "{\"team_id\":\"team-1\",\"members\":" + L("aad.one") + "}");

        var element = Matched(Build(Plan([Team("members", [], ["aad.one"])], [members])).Model).Should().ContainSingle().Subject;

        element.ChildAddress.Should().Be("azuredevops_team_members.platform");
    }

    [Test]
    public void Classify_AzureDevOpsTeamAdministratorsManaged_GroupsAsMatched()
    {
        var administrators = State("azuredevops_team_administrators.platform", "azuredevops_team_administrators", "{\"team_id\":\"team-1\",\"administrators\":" + L("aad.lead") + "}");

        var model = Build(Plan([Team("administrators", [], ["aad.lead"])], [administrators])).Model;

        var group = model.MatchedDrift.Should().ContainSingle().Subject;
        (group.Collection, group.ChildType).Should().Be(("administrators", "azuredevops_team_administrators"));
    }

    [Test]
    public void Classify_MemberNotListedByAnyChild_NotManaged()
    {
        var model = Build(Plan([AdGroup([Alice], [Alice, Bob, Eve])], [AdMember("azuread_group_member.bob", Bob)])).Model;

        Matched(model).Select(element => element.Name).Should().Equal(Bob);
        var attention = model.AttentionDrift.Should().ContainSingle().Subject;
        (attention.Kind, attention.Collection, attention.ChildType).Should().Be((DriftCollectionKind.Members, "members", "azuread_group_member"));
        var element = attention.Elements.Should().ContainSingle().Subject;
        (element.Name, element.Class).Should().Be((Eve, DriftElementClass.NotManaged));
    }

    [Test]
    public void Classify_RemovedMemberStillListed_Differs()
    {
        var model = Build(Plan([AdGroup([Alice, Bob], [Alice])], [AdMember("azuread_group_member.bob", Bob)])).Model;

        var element = model.AttentionDrift.Should().ContainSingle().Subject.Elements.Should().ContainSingle().Subject;
        (element.Change, element.Class, element.ChildAddress).Should().Be((DriftElementChange.Removed, DriftElementClass.Differs, "azuread_group_member.bob"));
    }

    [Test]
    public void Classify_RemovedMemberNoChildLeft_GroupsAsMatched()
    {
        var model = Build(Plan([AdGroup([Alice, Bob], [Alice])], [AdMember("azuread_group_member.alice", Alice)])).Model;

        var element = Matched(model).Should().ContainSingle().Subject;
        (element.Change, element.ChildAddress).Should().Be((DriftElementChange.Removed, null));
    }

    [Test]
    public void Classify_MemberOfOtherGroup_DoesNotManage()
    {
        var model = Build(Plan([AdGroup([], [Bob])], [AdMember("azuread_group_member.bob", Bob, group: "group-2")])).Model;

        model.AttentionDrift.Should().ContainSingle().Which.Elements.Should().ContainSingle().Which.Class.Should().Be(DriftElementClass.NotManaged);
    }

    [Test]
    public void Classify_MaskedMemberCollection_RendersAsToday()
    {
        var group = Res(["update"],
            "{\"id\":\"group-1\",\"members\":" + L(Alice) + "}",
            "{\"id\":\"group-1\",\"members\":" + L(Alice, Bob) + "}",
            "azuread_group.admins", "azuread_group",
            beforeSensitive: "{\"members\":true}",
            afterSensitive: "{\"members\":true}");

        var model = Build(Plan([group])).Model;

        model.AttentionDrift.Should().BeEmpty();
        model.MatchedDrift.Should().BeEmpty();
        model.CollectionDrift.Should().ContainSingle();
    }

    [Test]
    public void Render_MemberNotManaged_UsesEntryNounAndMemberValue()
    {
        var group = Res(["update"],
            "{\"descriptor\":\"vssgp.release\",\"members\":[]}",
            "{\"descriptor\":\"vssgp.release\",\"members\":" + L("aad.MDAwMDAwMDItYWFhYS00YmJi") + "}",
            "azuredevops_group.release_managers", "azuredevops_group");

        var markdown = Build(Plan([group])).Markdown;

        markdown.Should().Contain(
            $"<details><summary>🚩{Nbsp}azuredevops_group <code>azuredevops_group.release_managers</code> — 1 <code>members</code> entry not managed by any " +
            "<code>azuredevops_group_membership</code> in this state: <code>aad.MDAwMDAwMDItYWFhYS00YmJi</code></summary>\n\n" +
            $"- ➕{Nbsp}<code>aad.MDAwMDAwMDItYWFhYS00YmJi</code>\n\n</details>");
    }
}
