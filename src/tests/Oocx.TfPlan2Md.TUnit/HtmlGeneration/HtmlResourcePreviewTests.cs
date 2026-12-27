using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the resource previews: which values link to one, that all links to a resource share it, that the content of the
/// former popovers stays, and that no secret reaches a preview (R7).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </summary>
public partial class HtmlResourcePreviewTests
{
    /// <summary>A value that must not reach the report.</summary>
    private const string Secret = "SENTINEL-171-SECRET";

    /// <summary>The client ID of the identity in the tests, which tells its own principal ID from an assigned one.</summary>
    private const string ClientId = "0f8fad5b-d9cb-469f-a165-70867728950e";

    /// <summary>The ID of the key vault in the tests.</summary>
    private const string VaultId = "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg-a/providers/Microsoft.KeyVault/vaults/kv-a";

    [Test]
    public void LinksToOneResource_ShareOnePreview()
    {
        var html = InsightPlans.Render([Vault("update"), VaultSecret("a"), VaultSecret("b"), VaultSecret("c")]);

        var preview = PreviewRegex().Matches(html).Should().ContainSingle().Subject;
        Regex.Count(html, $"interestfor=\"{preview.Groups[1].Value}\"").Should().BeGreaterThanOrEqualTo(3);
        preview.Value.Should().Contain("Change</strong> azurerm_key_vault <code>a</code>")
            .And.Contain("sku_name").And.Contain("premium", because: "the preview lists the changed attributes")
            .And.Contain("<table><tbody><tr>", because: "CI validates the reports with html-validate, which asks for the body")
            .And.Contain(VaultId, because: "the full ID of the former popover stays")
            .And.Contain("href=\"#r-azurerm_key_vault-a\">Open resource</a>");
    }

    [Test]
    public void UnchangedResource_GetsAPreview_WithoutALink()
    {
        var html = InsightPlans.Render([Vault("no-op"), VaultSecret("a")]);

        PreviewRegex().Matches(html).Should().ContainSingle().Which.Value
            .Should().Contain("Not changed by this plan.").And.Contain("kv-a").And.NotContain("Open resource", because: "it has no card");
    }

    [Test]
    public void IdOutsideThePlan_KeepsItsFormerPopover()
    {
        var html = InsightPlans.Render([VaultSecret("a")]);

        PreviewRegex().IsMatch(html).Should().BeFalse();
        html.Should().Contain("id=\"rid-").And.Contain(VaultId);
    }

    [Test]
    public void ValueKnownAfterApply_LinksToTheReferencedResource_AndKeepsTheFullReference()
    {
        var html = InsightPlans.RenderWithReferences(
            [
                InsightPlans.Change("azurerm_key_vault.a", "create", null, """{"name":"kv-a","resource_group_name":"rg-a"}""", """{"id":true}"""),
                InsightPlans.Change("azurerm_key_vault_secret.s", "replace", """{"name":"s","key_vault_id":"/old"}""", """{"name":"s"}""", """{"key_vault_id":true}"""),
            ],
            ("azurerm_key_vault_secret.s", "key_vault_id", "azurerm_key_vault.a.id"),
            ("azurerm_key_vault_secret.s", "key_vault_id", "azurerm_key_vault.a"));

        PreviewRegex().Matches(html).Should().ContainSingle().Which.Value
            .Should().Contain("Add</strong> azurerm_key_vault").And.Contain("Known after apply: <code data-copy>azurerm_key_vault.a");
    }

    [Test]
    public void ReferenceToAMissingOrUnclearResource_GetsNoPreview()
    {
        var instances = Enumerable.Range(0, 2).Select(index =>
            InsightPlans.Change($"azurerm_key_vault.a[{index}]", "create", null, """{"name":"kv"}""", """{"id":true}"""));
        var secret = InsightPlans.Change("azurerm_key_vault_secret.s", "replace", """{"key_vault_id":"/old"}""", "{}", """{"key_vault_id":true}""");

        PreviewRegex().IsMatch(InsightPlans.RenderWithReferences([.. instances, secret], ("azurerm_key_vault_secret.s", "key_vault_id", "azurerm_key_vault.a")))
            .Should().BeFalse(because: "the reference names two instances");
        PreviewRegex().IsMatch(InsightPlans.RenderWithReferences([secret.DeepClone().AsObject()], ("azurerm_key_vault_secret.s", "key_vault_id", "var.key_vault_id")))
            .Should().BeFalse(because: "a variable is no resource");
    }

    [Test]
    public void ReferenceToOneInstance_LinksItsName()
    {
        var instances = Enumerable.Range(0, 2).Select(index => InsightPlans.Change(
            $"azurerm_resource_group.a[{index}]", "create", null, $$"""{"name":"rg-{{index}}"}"""));
        var vault = InsightPlans.Change("azurerm_key_vault.a", "create", null, """{"name":"kv","resource_group_name":"rg-1"}""");

        var html = InsightPlans.RenderWithReferences(
            [.. instances, vault],
            ("azurerm_key_vault.a", "resource_group_name", "azurerm_resource_group.a[1].name"),
            ("azurerm_key_vault.a", "resource_group_name", "azurerm_resource_group.a[1]"),
            ("azurerm_key_vault.a", "resource_group_name", "azurerm_resource_group.a"));

        PreviewOf(html, "azurerm_resource_group.a[1]").Should().Contain("rg-1");
    }

    [Test]
    public void ResourceWithoutFacts_HasNoEmptyLine()
    {
        var html = InsightPlans.RenderWithReferences(
            [
                InsightPlans.Change("terraform_data.a", "create", null, "{}", """{"id":true}"""),
                InsightPlans.Change("azurerm_key_vault_secret.s", "replace", """{"key_vault_id":"/old"}""", "{}", """{"key_vault_id":true}"""),
            ],
            ("azurerm_key_vault_secret.s", "key_vault_id", "terraform_data.a"));

        PreviewOf(html, "terraform_data.a").Should().NotContain("<p></p>");
    }

    [Test]
    public void PrincipalPreview_ListsItsRoleAssignments()
    {
        var html = InsightPlans.RenderShop();

        PreviewOf(html, "azurerm_user_assigned_identity.api").Should().Contain("Role assignments in this plan")
            .And.Contain("Key Vault Secrets User").And.Contain("Storage Blob Data Contributor").And.Contain("kv-shop-prod");
        PreviewOf(html, "azuread_group.operators").Should().Contain("Members in this plan");
    }

    [Test]
    public void MaskedValues_NeverReachAPreview()
    {
        const string PrincipalId = "5513b352-dfe9-5541-91a3-a38db7b6dcb6";
        var identity = $$"""{"id":"/id","name":"id-a","client_id":"{{ClientId}}","principal_id":"{{PrincipalId}}"}""";
        var assignment = $$"""{"principal_id":"{{PrincipalId}}","role_definition_name":"{{Secret}}","scope":"/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/{{Secret}}"}""";
        var html = InsightPlans.Render([
            Vault("update", Secret, """{"sku_name":true,"name":true}"""),
            VaultSecret("a"),
            InsightPlans.Change("azurerm_user_assigned_identity.a", "no-op", identity, identity),
            InsightPlans.Change("azurerm_role_assignment.a", "create", null, assignment, "{}", "{}", """{"role_definition_name":true,"scope":true}"""),
        ]);

        PreviewRegex().Count(html).Should().Be(2, because: "both targets have a preview, with the secrets masked");
        html.Should().NotContain(Secret);
    }

    [Test]
    [Arguments("""{"principal_id":true}""", "{}")]
    [Arguments("""{"principal_id":true}""", """{"principal_id":true}""")]
    public void HiddenPrincipalId_IsNotLinkedToItsResource(string sensitive, string unknown)
    {
        const string PrincipalId = "5513b352-dfe9-5541-91a3-a38db7b6dcb6";
        var identity = $$"""{"id":"/id","name":"id-a","client_id":"{{ClientId}}","principal_id":"{{PrincipalId}}"}""";
        var html = InsightPlans.RenderWithReferences(
            [
                InsightPlans.Change("azurerm_user_assigned_identity.a", "no-op", identity, identity, "{}", """{"principal_id":true}""", """{"principal_id":true}"""),
                InsightPlans.Change("azurerm_role_assignment.a", "create", null, $$"""{"principal_id":"{{PrincipalId}}","role_definition_name":"Reader"}""", unknown, "{}", sensitive),
            ],
            ("azurerm_role_assignment.a", "principal_id", "azurerm_user_assigned_identity.a.principal_id"));

        html.Should().NotContain(PrincipalId).And.NotContain("Role assignments in this plan", because: "the link would reveal whose ID is hidden");
    }

    [Test]
    public void ListWithAHiddenTarget_SaysThatItIsIncomplete()
    {
        const string PrincipalId = "5513b352-dfe9-5541-91a3-a38db7b6dcb6";
        var identity = $$"""{"id":"/id","name":"id-a","client_id":"{{ClientId}}","principal_id":"{{PrincipalId}}"}""";
        var assignment = $$"""{"principal_id":"{{PrincipalId}}","role_definition_name":"Reader"}""";

        var html = InsightPlans.Render([
            InsightPlans.Change("azurerm_user_assigned_identity.a", "no-op", identity, identity),
            InsightPlans.Change("azurerm_role_assignment.shown", "create", null, assignment),
            InsightPlans.Change("azurerm_role_assignment.hidden", "create", null, assignment.Replace("Reader", "Owner", StringComparison.Ordinal), "{}", "{}", """{"principal_id":true}"""),
        ]);

        PreviewOf(html, "azurerm_user_assigned_identity.a").Should().Contain("Reader").And.NotContain("Owner")
            .And.Contain("Not listed: those whose target is sensitive or not known yet.");
    }

    [Test]
    public void Findings_AreCounted()
        => PreviewOf(InsightPlans.RenderShop(), "module.data.azurerm_key_vault.main").Should().Contain("1 finding");

    [Test]
    public void ViewOff_KeepsTheFormerPopovers()
    {
        var html = InsightPlans.RenderShop("--no-html-resource-previews");

        PreviewRegex().IsMatch(html).Should().BeFalse();
        html.Should().Contain("id=\"rid-").And.Contain("id=\"kaa-");
    }

    /// <summary>
    /// Builds a key vault whose SKU changes, or that does not change.
    /// </summary>
    private static System.Text.Json.Nodes.JsonObject Vault(string action, string sku = "premium", string sensitive = "{}")
        => InsightPlans.Change(
            "azurerm_key_vault.a",
            action,
            $$"""{"id":"{{VaultId}}","name":"kv-a","resource_group_name":"rg-a","sku_name":"standard"}""",
            $$"""{"id":"{{VaultId}}","name":"kv-a","resource_group_name":"rg-a","sku_name":"{{(action == "no-op" ? "standard" : sku)}}"}""",
            "{}",
            sensitive,
            sensitive);

    /// <summary>
    /// Builds a secret in the key vault.
    /// </summary>
    private static System.Text.Json.Nodes.JsonObject VaultSecret(string name)
        => InsightPlans.Change("azurerm_key_vault_secret." + name, "create", null, $$"""{"name":"{{name}}","key_vault_id":"{{VaultId}}"}""");

    /// <summary>
    /// Returns the preview of a resource, with plain spaces.
    /// </summary>
    private static string PreviewOf(string html, string address)
        => PreviewRegex().Matches(html).Select(match => match.Value.Replace('\u00A0', ' ')).Single(preview => preview.Contains($"aria-label=\"Preview of {address}\"", StringComparison.Ordinal));

    [GeneratedRegex("<div class=\"value-popover preview\" popover id=\"(rp-[0-9]+)\".*?</div>", RegexOptions.Singleline, 1000)]
    private static partial Regex PreviewRegex();
}
