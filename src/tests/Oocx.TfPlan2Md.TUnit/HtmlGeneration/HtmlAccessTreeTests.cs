using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the tree of scopes with their role assignments, and its review notes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </summary>
public class HtmlAccessTreeTests
{
    private const string Sub = "/subscriptions/00000000-0000-0000-0000-000000000001";
    private const string Rg = Sub + "/resourceGroups/rg-app";
    private const string Vault = Rg + "/providers/Microsoft.KeyVault/vaults/kv-app";
    private const string GroupA = "/providers/Microsoft.Management/managementGroups/mg-a";
    private const string GroupB = "/providers/Microsoft.Management/managementGroups/mg-b";
    private const string Alice = "aaaaaaaa-0000-0000-0000-000000000001";
    private const string Bob = "bbbbbbbb-0000-0000-0000-000000000002";
    private const string SubName = "Subscription 00000000-0000-0000-0000-000000000001";
    private const string OwnerId = "/providers/Microsoft.Authorization/roleDefinitions/8e3af657-a8ff-443c-a75c-2fe8c4bcb635";
    private const string Hidden = "(sensitive)";

    private static readonly string[] AllScopes = [SubName, "Resource group rg-app", "Key Vault kv-app"];

    [Test]
    public void Tree_ShowsEveryAssignmentAtItsScope_AndMarksWhatAnIdentityReaches()
    {
        var page = Page(Grant("sub", null, (Sub, Alice, "Reader")), Grant("vault", (Vault, Bob, "Key Vault Reader"), (Vault, Bob, "Key Vault Reader")), Grant("old", (Rg, Bob, "Contributor"), null));

        page.Identities.Should().Equal("Everyone", Alice, Bob);
        page.Scopes.Select(scope => scope.Name).Should().Equal(AllScopes);
        page.Find(SubName).Grants.Should().Equal($"create: Add {Alice} Reader");
        page.Find("Resource group rg-app").Grants.Should().Equal($"delete: Destroy {Bob} Contributor");
        page.Find("Key Vault kv-app").Grants.Should().Equal($"no-op: {Bob} Key Vault Reader");
        page.Marked(Alice).Should().Equal(AllScopes);
        page.Marked(Bob).Should().Equal("Key Vault kv-app");
        page.Inherited(page.Find("Key Vault kv-app"), Alice).Should().Equal("Inherited: 🛡️ Reader from Subscription 🔑 00000000-0000-0000-0000-000000000001");
        page.Inherited(page.Find("Key Vault kv-app"), Bob).Should().BeEmpty(because: "a role that is removed gives no access");
        page.Text.Should().Contain("only the role assignments in this plan").And.Contain("members of a group are not listed one by one");
    }

    [Test]
    public void Tree_NeedsTwoAssignments_AndOneChange()
    {
        Page(Grant("a", null, (Rg, Alice, "Reader"))).IsShown.Should().BeFalse();
        Page(Grant("a", (Rg, Alice, "Reader"), (Rg, Alice, "Reader")), Grant("b", (Rg, Bob, "Reader"), (Rg, Bob, "Reader"))).IsShown.Should().BeFalse();
        Page(Grant("a", (Rg, Alice, "Reader"), (Rg, Alice, "Reader")), Grant("b", null, (Rg, Bob, "Reader"))).IsShown.Should().BeTrue();
        InsightPlans.Render([Grant("a", null, (Rg, Alice, "Reader")), Grant("b", null, (Rg, Bob, "Owner"))], "--no-html-access-tree").Should().NotContain("access-tree\"").And.NotContain("review note");
    }

    [Test]
    public void ManagementGroups_ContainASubscription_OnlyIfThePlanSaysSo()
    {
        JsonObject[] grants = [Grant("mg", null, (GroupA, Alice, "Reader")), Grant("sub", null, (Sub, Bob, "Reader"))];
        const string May = "May inherit, the plan does not show it: 🛡️ Reader from Management group 🗂️ mg-a";

        var open = Page(grants);
        open.Marked(Alice).Should().Equal("Management group mg-a");
        open.Inherited(open.Find(SubName), Alice).Should().Equal(May);
        open.Text.Should().Contain("The plan does not say which management group a subscription belongs to");

        foreach (var link in new[]
        {
            Resource("azurerm_management_group.a", new() { ["id"] = GroupA, ["name"] = "mg-a", ["subscription_ids"] = new JsonArray(Sub.Split('/')[^1]) }),
            Resource("azurerm_management_group_subscription_association.a", new() { ["id"] = "/managementGroup/mg-a/subscription/x", ["management_group_id"] = GroupA, ["subscription_id"] = Sub.ToUpperInvariant() }),
        })
        {
            var known = Page([.. grants.Select(grant => grant.DeepClone().AsObject()), link]);
            known.Find(SubName).Parent!.Name.Should().Be("Management group mg-a");
            known.Marked(Alice).Should().Equal("Management group mg-a", SubName);
            known.Text.Should().NotContain("May inherit").And.NotContain("does not say which management group");
        }

        var nested = Page(
            Grant("mg", null, (GroupB, Alice, "Reader")), Grant("sub", null, (GroupA, Bob, "Reader")),
            Resource("azurerm_management_group.a", new() { ["id"] = GroupA, ["name"] = "mg-a", ["parent_management_group_id"] = GroupB }));
        nested.Marked(Alice).Should().Equal("Management group mg-b", "Management group mg-a");
    }

    [Test]
    public void ManagementGroupsInACircle_EndTheTree()
        => Page(
            Grant("a", null, (GroupA, Alice, "Reader")), Grant("b", null, (GroupB, Bob, "Reader")),
            Resource("azurerm_management_group.a", new() { ["id"] = GroupA, ["parent_management_group_id"] = GroupB }),
            Resource("azurerm_management_group.b", new() { ["id"] = GroupB, ["parent_management_group_id"] = GroupA })).Scopes.Should().HaveCount(2);

    [Test]
    public void Tenant_ContainsEverything()
    {
        var page = Page(Grant("all", null, ("/", Alice, "Reader")), Grant("mg", null, (GroupA, Bob, "Reader")), Grant("rg", null, (Rg, Bob, "Reader")));

        page.Marked(Alice).Should().Equal("Whole tenant", "Management group mg-a", SubName, "Resource group rg-app");
        page.Inherited(page.Find(SubName), Bob).Should().ContainSingle().Which.Should().StartWith("May inherit");
    }

    [Test]
    public void ScopeKnownAfterApply_ShowsWhatItRefersTo()
    {
        JsonObject[] changes =
        [
            Grant("group", null, (null, Alice, "Reader")), Grant("vault", null, (null, Bob, "Key Vault Reader")), Grant("sub", null, (Sub, Alice, "Contributor")),
            Resource("azurerm_resource_group.new", new() { ["name"] = "rg-new" }, "create", "{\"id\": true}"),
            Resource("azurerm_key_vault.new", new() { ["name"] = "kv", ["resource_group_name"] = "rg-new" }, "create", "{\"id\": true}"),
        ];

        var page = new AccessTreePage(InsightPlans.RenderWithReferences(
            changes,
            ("azurerm_role_assignment.group", "scope", "azurerm_resource_group.new.id"),
            ("azurerm_role_assignment.vault", "scope", "azurerm_key_vault.new.id"),
            ("azurerm_key_vault.new", "resource_group_name", "azurerm_resource_group.new.name")));

        var vault = page.Find("Known after apply, refers to azurerm_key_vault.new");
        vault.Parent!.Name.Should().Be("Known after apply, refers to azurerm_resource_group.new");
        page.Marked(Alice).Should().Equal(SubName, "Known after apply, refers to azurerm_resource_group.new");
        page.Inherited(vault, Alice).Should().Equal("May inherit, the plan does not show it: 🛡️ Contributor from Subscription 🔑 00000000-0000-0000-0000-000000000001, 🛡️ Reader from ⏳ Known after apply, refers to azurerm_resource_group.new");
        page.Text.Should().Contain("The plan does not show the ID of some scopes.");
    }

    [Test]
    public void ReferenceToAnotherAttribute_IsNotPlacedInsideTheResourceGroup()
    {
        JsonObject[] changes =
        [
            Grant("nodes", null, (null, Alice, "Reader")), Grant("rg", null, (Rg, Bob, "Reader")),
            Resource("azurerm_resource_group.app", new() { ["id"] = Rg, ["name"] = "rg-app" }),
            Resource("azurerm_kubernetes_cluster.aks", new() { ["name"] = "aks", ["resource_group_name"] = "rg-app" }, "create", "{\"id\": true, \"node_resource_group_id\": true}"),
        ];
        var group = ("azurerm_kubernetes_cluster.aks", "resource_group_name", "azurerm_resource_group.app.name");

        AccessTreePage.Scope Scope(string attribute) => new AccessTreePage(InsightPlans.RenderWithReferences(changes.Select(change => change.DeepClone().AsObject()), ("azurerm_role_assignment.nodes", "scope", "azurerm_kubernetes_cluster.aks." + attribute), group))
            .Find("Known after apply, refers to azurerm_kubernetes_cluster.aks");

        Scope("id").Parent!.Name.Should().Be("Resource group rg-app");
        Scope("node_resource_group_id").Parent.Should().BeNull();
    }

    [Test]
    public void ScopeWithoutAReference_IsNotGuessed()
    {
        var page = Page(Grant("a", null, (null, Alice, "Reader")), Grant("b", null, (Rg, Bob, "Reader")));

        page.Find("Scope is known only after apply").Grants.Should().Equal($"create: Add {Alice} Reader");
        page.Inherited(page.Find("Scope is known only after apply"), Bob).Should().ContainSingle().Which.Should().StartWith("May inherit");
    }

    [Test]
    [Arguments("rg-app")]
    [Arguments("/subscriptions/")]
    [Arguments("/subscriptions//resourceGroups/rg")]
    [Arguments("/subscriptions/x/resourceGroups")]
    [Arguments("//")]
    [Arguments("https://example.org/a")]
    [Arguments("/a/b|/c/d")]
    [Arguments("/subscriptions/x/providers/a")]
    [Arguments("///////////////////////")]
    public void UnexpectedScope_IsShownAsItIs(string scope)
    {
        var page = Page(Grant("a", null, (scope, Alice, "Reader")), Grant("b", null, (Rg, Bob, "Reader")));

        page.Scopes.Should().Contain(found => found.Name.StartsWith("Scope", StringComparison.Ordinal) || found.Name == "Whole tenant");
        page.Text.Should().Contain("Reader");
    }

    [Test]
    public void NamesThatStartTheSame_AndOtherCapitals_AreToldApart()
    {
        var page = Page(
            Grant("a", null, (Rg.ToUpperInvariant(), Alice, "Reader")), Grant("b", null, (Rg + "-2", Bob, "Reader")),
            Grant("c", null, (Rg + "-2/providers/Microsoft.KeyVault/vaults/kv-2", Bob, "Key Vault Reader")), Grant("d", null, (Vault.ToLowerInvariant() + "/", Bob, "Key Vault Reader")));

        page.Marked(Alice).Should().HaveCount(2).And.Contain(name => name.EndsWith("kv-app", StringComparison.Ordinal)).And.NotContain(name => name.EndsWith("-2", StringComparison.Ordinal));
        page.Marked(Bob).Should().HaveCount(3);
    }

    [Test]
    public void EligibleAndConditional_AreTagged()
    {
        var conditional = Grant("b", null, (Rg, Bob, "Reader"));
        conditional["change"]!["after"]!["condition"] = "((!(ActionMatches{'x'})))";
        var page = Page(Grant("a", null, (Rg, Alice, "Reader"), "azurerm_pim_eligible_role_assignment"), conditional);

        page.Find("Resource group rg-app").Grants.Should().Equal($"create: Add {Alice} Reader eligible, has to be activated", $"create: Add {Bob} Reader with a condition");
    }

    [Test]
    public void SeveralRolesAndScopes_AreAllInTheTable_AndTheListEndsAtTwelve()
    {
        var page = Page([.. Enumerable.Range(0, 14).Select(index => Grant($"n{index:d2}", index < 13 ? (Rg, $"id-{index:d2}", "Reader") : null, (Rg, $"id-{index:d2}", "Reader"))), Grant("more", (Sub, "id-00", "Reader"), (Sub, "id-00", "Reader"))]);

        page.Identities.Should().HaveCount(13);
        page.Identities[1].Should().Be("id-13", because: "identities with changes are first");
        page.Text.Should().Contain("The list has 12 of 14 identities").And.Contain("id-12 | 🛡️ Reader | 📁 rg-app");
        page.Inherited(page.Find("Resource group rg-app"), "id-00").Should().ContainSingle();
    }

    [Test]
    public void SensitiveValues_AreHidden_AndNotCompared()
    {
        const string Secret = "Sentinel-7f3a";
        JsonObject Marked(string name, string attribute)
        {
            var grant = Grant(name, (Rg, Alice, "Reader"), (Rg, Alice, "Reader"));
            grant["change"]!["before"]![attribute] = Secret + "-old";
            grant["change"]!["after"]![attribute] = Secret;
            grant["change"]!["before_sensitive"] = new JsonObject { [attribute] = true };
            grant["change"]!["after_sensitive"] = new JsonObject { [attribute] = true };
            grant["change"]!["actions"] = new JsonArray("delete", "create");
            return grant;
        }

        var html = InsightPlans.Render([Marked("scope", "scope"), Marked("identity", "principal_id"), Marked("role", "role_definition_name"), Grant("bob", null, (Rg, Bob, "Reader"))]);
        var page = new AccessTreePage(html);

        html.Should().NotContain(Secret);
        page.Find("Scope is sensitive").Grants.Should().Equal($"replace: Replace {Alice} Reader");
        page.Find("Resource group rg-app").Grants.Should().Contain($"replace: Replace {Hidden} Reader").And.Contain($"replace: Replace {Alice} {Hidden}");
        page.Text.Should().Contain("The plan does not show the identity of 1 role assignment.");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void SensitiveOnOneSide_HidesOnlyThatSide()
    {
        var grant = Grant("a", (Rg, "Sentinel-7f3a", "Reader"), (Rg, Alice, "Reader"));
        grant["change"]!["before_sensitive"] = new JsonObject { ["principal_id"] = true };

        var html = InsightPlans.Render([grant, Grant("b", null, (Sub, Bob, "Reader"))]);

        html.Should().NotContain("Sentinel-7f3a");
        new AccessTreePage(html).Identities.Should().Contain(Alice);
    }

    [Test]
    public void IdentityKnownAfterApply_NamesItsResource()
    {
        JsonObject[] changes = [Grant("a", null, (Rg, null, "Reader")), Grant("b", null, (Sub, null, "Reader")), Grant("c", null, (Sub, null, "Reader")), Grant("d", null, (Sub, null, "Reader")),
            Resource("azurerm_user_assigned_identity.app", new() { ["name"] = "id-app" }, "create", "{\"id\": true, \"principal_id\": true}"),
            Resource("azurerm_linux_web_app.site", new() { ["name"] = "site" }, "create", "{\"id\": true, \"identity\": true}")];

        var page = new AccessTreePage(InsightPlans.RenderWithReferences(
            changes,
            ("azurerm_role_assignment.a", "principal_id", "azurerm_user_assigned_identity.app.principal_id"),
            ("azurerm_role_assignment.b", "principal_id", "azurerm_user_assigned_identity.app.principal_id"),
            ("azurerm_role_assignment.c", "principal_id", "azurerm_linux_web_app.site.identity[0].principal_id")));

        page.Identities.Should().HaveCount(3).And.Contain(name => name.Contains("azurerm_user_assigned_identity.app", StringComparison.Ordinal)).And.Contain(name => name.Contains("azurerm_linux_web_app.site", StringComparison.Ordinal));
        page.Marked(page.Identities.Single(name => name.Contains("user_assigned", StringComparison.Ordinal))).Should().Equal(SubName, "Resource group rg-app");
        page.Text.Should().Contain("The plan does not show the identity of 1 role assignment.");
    }

    [Test]
    public void MovedAssignment_IsRemovedThere_AndAddedHere()
    {
        var html = InsightPlans.Render([Grant("a", (Rg, Alice, "Reader"), (Sub, Alice, "Reader")), Grant("b", (Vault, Bob, "Reader"), (Vault, Bob, "Reader"))]);
        var page = new AccessTreePage(html);

        page.Find("Resource group rg-app").Grants.Should().Equal($"delete: Destroy {Alice} Reader");
        page.Find(SubName).Grants.Should().Equal($"create: Add {Alice} Reader");
        page.Marked(Alice).Should().Equal(AllScopes, because: "the role moved to the subscription, so all scopes below it are marked");
        InsightPlans.Notes(html).Should().Equal($"⚠️ {Alice} gets 🛡️ Reader at a wider scope: subscription 00000000-0000-0000-0000-000000000001 instead of resource group rg-app.");
    }

    [Test]
    public void ScopesThatOnlyInherit_AreShownAtEveryLevel()
    {
        JsonObject[] resources = [.. Enumerable.Range(1, 6).Select(index => Resource($"azurerm_storage_account.s{index}", new() { ["id"] = $"{Sub}/resourceGroups/other/providers/Microsoft.Storage/storageAccounts/st{index}" }))];
        var page = Page([Grant("a", (Rg, Alice, "Reader"), (Sub, Alice, "Reader")), Grant("b", null, (Rg, Bob, "Reader")), .. resources]);

        string[] expected = [SubName, "Resource group rg-app", "Resource group other", "Storage Account st1", "Storage Account st2", "Storage Account st3", "Storage Account st4"];
        page.Marked(Alice).Select(name => name.Split(" and ")[0]).Should().Equal(expected);
        page.Scopes.Should().HaveCount(expected.Length);
        page.Text.Should().Contain("and 2 more inside, without a role assignment of their own", because: "the tree does not name every resource of a large plan");
    }

    /// <summary>
    /// Two roles can have the same name in the mapping, or in different tenants. The ID tells them apart.
    /// </summary>
    [Test]
    public void RolesWithTheSameNameAndOtherIds_AreDifferentRoles()
    {
        var other = Grant("b", (Sub, Bob, "Reader"), (Sub, Bob, "Reader"));
        var first = With(Grant("a", (Rg, Alice, "Deploy"), (Rg, Alice, "Deploy")), "11111111-0000-0000-0000-000000000001", "11111111-0000-0000-0000-000000000002");
        var same = With(Grant("a", (Rg, Alice, "Deploy"), (Rg, Alice, "Deploy")), "11111111-0000-0000-0000-000000000001", "11111111-0000-0000-0000-000000000001");
        first["change"]!["actions"] = new JsonArray("delete", "create");
        same["change"]!["actions"] = new JsonArray("delete", "create");

        Page(first, other).Find("Resource group rg-app").Grants.Should().Equal($"delete: Destroy {Alice} Deploy", $"create: Add {Alice} Deploy");
        Page(same, other.DeepClone().AsObject()).Find("Resource group rg-app").Grants.Should().ContainSingle();

        var owner = Grant("c", null, (Rg, Alice, "Owner"));
        owner["change"]!["after"]!["role_definition_id"] = OwnerId;
        owner["change"]!["after_unknown"] = new JsonObject();
        var fake = Grant("a", (Rg, Alice, "Owner"), null);
        fake["change"]!["before"]!["role_definition_id"] = "/providers/Microsoft.Authorization/roleDefinitions/11111111-0000-0000-0000-000000000001";
        InsightPlans.Notes(InsightPlans.Render([owner, fake, other.DeepClone().AsObject()])).Should().ContainSingle(because: "the old role only had the same name");

        static JsonObject With(JsonObject grant, string before, string after)
        {
            grant["change"]!["before"]!["role_definition_id"] = "/providers/Microsoft.Authorization/roleDefinitions/" + before;
            grant["change"]!["after"]!["role_definition_id"] = $"{Sub}/providers/Microsoft.Authorization/roleDefinitions/{after.ToUpperInvariant()}";
            return grant;
        }
    }

    [Test]
    [Arguments(Vault, Rg, true)]
    [Arguments(Rg, GroupA, true)]
    [Arguments(Sub, "/", true)]
    [Arguments(Vault, Sub + "/resourceGroups/other", true)]
    [Arguments(Sub, Rg, false)]
    [Arguments(Rg, Rg + "-2", false)]
    [Arguments(Rg, Sub + "/resourceGroups/RG-APP", false)]
    [Arguments(Rg, "unexpected", false)]
    [Arguments(Rg, null, false)]
    public void WiderScope_IsNoted(string from, string? to, bool noted)
    {
        var other = Grant("b", (Sub, Bob, "Reader"), (Sub, Bob, "Reader"));
        InsightPlans.Notes(InsightPlans.Render([Grant("a", (from, Alice, "Reader"), (to, Alice, "Reader")), other])).Should().HaveCount(noted ? 1 : 0);
        InsightPlans.Notes(InsightPlans.Render([Grant("a", (from, Alice, "Reader"), null), Grant("c", null, (to, Alice, "Reader")), other.DeepClone().AsObject()])).Should().HaveCount(noted ? 1 : 0);
        InsightPlans.Notes(InsightPlans.Render([Grant("a", (from, Alice, "Reader"), null), Grant("c", null, (to, Bob, "Contributor")), other.DeepClone().AsObject()])).Should().BeEmpty(because: "another identity gets another role");
        InsightPlans.Notes(InsightPlans.Render([Grant("a", (from, Alice, "Reader"), null), Grant("c", null, (to, Alice, "Reader")), Grant("d", (GroupB, Alice, "Reader"), (GroupB, Alice, "Reader")), Grant("e", ("/", Alice, "Reader"), ("/", Alice, "Reader"))]))
            .Should().BeEmpty(because: "the identity had the role at the whole tenant before");
    }

    [Test]
    [Arguments("Owner", null, true)]
    [Arguments("owner", null, true)]
    [Arguments("User Access Administrator", null, true)]
    [Arguments("Role Based Access Control Administrator", null, true)]
    [Arguments(null, OwnerId, true)]
    [Arguments(null, Sub + OwnerId, true)]
    [Arguments("Contributor", null, false)]
    [Arguments("Storage Blob Data Owner", null, false)]
    [Arguments(null, "/providers/Microsoft.Authorization/roleDefinitions/b24988ac-6180-42a0-ab88-20f7382dd24c", false)]
    [Arguments("Owner", "/providers/Microsoft.Authorization/roleDefinitions/11111111-0000-0000-0000-000000000001", false)]
    [Arguments("Owner", "unexpected", true)]
    [Arguments(null, null, false)]
    public void RoleThatGivesAccessToOthers_IsNoted(string? role, string? id, bool noted)
    {
        var grant = Grant("a", null, (Rg, Alice, role));
        grant["change"]!["after"]!["role_definition_id"] = id;
        grant["change"]!["after_unknown"] = new JsonObject { ["role_definition_id"] = id is null, ["role_definition_name"] = role is null };
        var other = Grant("b", (Sub, Bob, "Reader"), (Sub, Bob, "Reader"));

        var notes = InsightPlans.Notes(InsightPlans.Render([grant, other]));

        notes.Should().HaveCount(noted ? 1 : 0);
        if (noted)
        {
            notes[0].Should().StartWith($"⚠️ {Alice} gets 🛡️ ").And.EndWith(" at resource group rg-app. This role can give access to others.");
        }
    }

    [Test]
    public void RoleThatWasThereBefore_IsNotNoted()
    {
        var other = Grant("b", (Sub, Bob, "Reader"), (Sub, Bob, "Reader"));
        Notes(Grant("a", (Rg, Alice, "Owner"), (Rg, Alice, "Owner"))).Should().BeEmpty();
        Notes(Grant("a", (Rg, Alice, "Owner"), null)).Should().BeEmpty();
        Notes(Grant("a", (Sub, Alice, "Owner"), (Rg, Alice, "Owner"))).Should().BeEmpty(because: "the scope is narrower");
        Notes(Grant("a", (Rg, Alice, "Owner"), null), Grant("c", null, (Rg.ToUpperInvariant(), Alice, "Owner"))).Should().BeEmpty(because: "the assignment only has a new address");
        Notes(Grant("a", (Rg, Alice, "Owner"), null, "azurerm_pim_eligible_role_assignment"), Grant("c", null, (Rg, Alice, "Owner"))).Should().ContainSingle(because: "the role was only eligible before");
        var conditional = Grant("a", (Rg, Alice, "Owner"), null);
        conditional["change"]!["before"]!["condition"] = "@Resource[x] StringEquals 'y'";
        Notes(conditional, Grant("c", null, (Rg, Alice, "Owner"))).Should().ContainSingle(because: "a condition limited the role before");
        Notes(Grant("c", null, (Rg, Alice, "Owner"), "azurerm_pim_eligible_role_assignment")).Should().ContainSingle().Which.Should().Contain(" can activate ");

        List<string> Notes(params JsonObject[] grants) => InsightPlans.Notes(InsightPlans.Render([.. grants, other.DeepClone().AsObject()]));
    }

    [Test]
    public void PrivilegedRoleOfAnUnknownOrSensitiveIdentity_IsNoted()
    {
        var hidden = Grant("a", null, (Rg, "Sentinel-7f3a", "Owner"));
        hidden["change"]!["after_sensitive"] = new JsonObject { ["principal_id"] = true };

        var html = InsightPlans.Render([hidden, Grant("b", null, (Sub, null, "Owner"))]);

        html.Should().NotContain("Sentinel-7f3a");
        InsightPlans.Notes(html).Should().HaveCount(2).And.Contain($"⚠️ {Hidden} gets 🛡️ Owner at resource group rg-app. This role can give access to others.");
    }

    [Test]
    public void AssignmentThatTerraformDoesNotChange_IsNotNoted()
    {
        var odd = Grant("a", (Rg, Alice, "Reader"), (Sub, Alice, "Owner"));
        odd["change"]!["actions"] = new JsonArray("no-op");

        var html = InsightPlans.Render([odd, Grant("b", null, (Sub, Bob, "Reader"))]);

        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.SectionText(html, "verdict").Should().NotContain("review note", because: "the resource has no card for a note");
        InsightPlans.SectionText(html, "access-tree").Should().MatchRegex("Owner .*No change").And.NotContain("Destroy", because: "Terraform does not change it");
    }

    [Test]
    public void ReplacedIdentity_MakesNoClaimAboutAChangeOfTheIdentity()
    {
        var grant = Grant("a", (Rg, Alice, "Reader"), (Rg, null, "Reader"));
        var html = InsightPlans.RenderWithReferences(
            [grant, Grant("b", (Sub, Bob, "Reader"), (Sub, Bob, "Reader")), Resource("azurerm_user_assigned_identity.app", new() { ["name"] = "id-app" }, "create", "{\"principal_id\": true}")],
            ("azurerm_role_assignment.a", "principal_id", "azurerm_user_assigned_identity.app.principal_id"));

        new AccessTreePage(html).Find("Resource group rg-app").Grants.Should().HaveCount(2).And.OnlyContain(line => line.StartsWith("replace: Replace", StringComparison.Ordinal));
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    private static AccessTreePage Page(params JsonObject[] changes) => new(InsightPlans.Render(changes));

    /// <summary>
    /// Builds a role assignment. A value that is <c>null</c> is known only after apply.
    /// </summary>
    internal static JsonObject Grant(string name, (string? Scope, string? Identity, string? Role)? before, (string? Scope, string? Identity, string? Role)? after, string type = "azurerm_role_assignment")
    {
        var action = (before, after) switch
        {
            (null, _) => "create",
            (_, null) => "delete",
            _ => before == after ? "no-op" : "replace",
        };
        var unknown = new JsonObject();
        if (after is { } state)
        {
            AddUnknown("scope", state.Scope);
            AddUnknown("principal_id", state.Identity);
            AddUnknown("role_definition_id", action == "no-op" ? "known" : null);
        }

        return InsightPlans.Change($"{type}.{name}", action, State(before), State(after), unknown.ToJsonString());

        void AddUnknown(string attribute, string? value)
        {
            if (value is null)
            {
                unknown[attribute] = true;
            }
        }

        static string? State((string? Scope, string? Identity, string? Role)? grant)
            => grant is not { } known ? null : new JsonObject { ["scope"] = known.Scope, ["principal_id"] = known.Identity, ["role_definition_name"] = known.Role }.ToJsonString();
    }

    private static JsonObject Resource(string address, JsonObject state, string action = "no-op", string unknown = "{}")
        => InsightPlans.Change(address, action, action == "create" ? null : state.ToJsonString(), state.ToJsonString(), unknown);
}
