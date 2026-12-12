using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity.IdentityTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the plan resource index of identity resolution.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 3).
/// </summary>
public class PlanIdentityIndexTests
{
    private const string AppObjectId = "2b3c4d5e-6f70-4a8b-9c0d-1e2f3a4b5c6d";
    private const string ClientId = "3c4d5e6f-7081-4b9c-8d0e-1f2a3b4c5d6e";
    private const string SpObjectId = "4d5e6f70-8192-4cad-9e0f-2a3b4c5d6e7f";
    private const string UserId = "5e6f7081-92a3-4dbe-8f10-3b4c5d6e7f80";

    private const string Plan = $$"""
    {
      "format_version": "1.2",
      "terraform_version": "1.9.0",
      "resource_changes": [
        {
          "address": "azuread_application.payroll", "mode": "managed", "type": "azuread_application", "name": "payroll",
          "provider_name": "registry.terraform.io/hashicorp/azuread",
          "change": { "actions": ["create"], "before": null,
                      "after": { "display_name": "Payroll", "object_id": "{{AppObjectId}}", "client_id": "{{ClientId}}" }, "after_unknown": {} }
        },
        {
          "address": "azuread_service_principal.payroll", "mode": "managed", "type": "azuread_service_principal", "name": "payroll",
          "provider_name": "registry.terraform.io/hashicorp/azuread",
          "change": { "actions": ["create"], "before": null,
                      "after": { "object_id": "{{SpObjectId}}", "client_id": "{{ClientId}}" }, "after_unknown": {} }
        }
      ],
      "prior_state": {
        "format_version": "1.0",
        "values": {
          "root_module": {
            "child_modules": [
              {
                "address": "module.identity",
                "resources": [
                  {
                    "address": "module.identity.data.azuread_user.jane", "mode": "data", "type": "azuread_user", "name": "jane",
                    "values": { "display_name": "Jane Doe", "object_id": "{{UserId}}", "id": "{{UserId}}" }
                  }
                ]
              }
            ]
          }
        }
      }
    }
    """;

    [Test]
    public void Load_PriorStateAndResourceChanges_IndexesIdObjectIdClientId()
    {
        var index = BuildIndex(Plan);

        index.Find(AppObjectId).Should().ContainSingle(entry => entry.Attribute == "object_id" && entry.Name == "Payroll");
        index.Find(ClientId).Select(entry => entry.Address).Should().BeEquivalentTo("azuread_application.payroll", "azuread_service_principal.payroll");
        index.Find(UserId.ToUpperInvariant()).Select(entry => entry.Attribute).Should().BeEquivalentTo("object_id", "id");
    }

    [Test]
    public void Load_DataSource_IsIndexed()
    {
        var entry = BuildIndex(Plan).Find(UserId)[0];

        entry.Address.Should().Be("module.identity.data.azuread_user.jane");
        entry.Name.Should().Be("Jane Doe");
        entry.Icon.Should().Be(IdentityIcons.User);
    }

    [Test]
    public void Load_ResourceWithoutDisplayIdentity_NamedByAddress()
    {
        var entry = BuildIndex(Plan).Find(SpObjectId).Single();

        entry.Name.Should().Be("azuread_service_principal.payroll");
    }

    [Test]
    public void Resolve_ServicePrincipalClientIdMatchingApplication_ResolvesApplication()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(Plan));

        var result = resolver.Resolve(new IdentityQuery(ClientId, "client_id", "azuread_service_principal"));

        result.Status.Should().Be(IdentityResolutionStatus.Resolved);
        result.Identity!.Source.Should().Be("plan: azuread_application.payroll");
    }

    /// <summary>
    /// Verifies that a masked display identity never becomes a name: the ID resolves to the address only.
    /// </summary>
    [Test]
    public void Load_SensitiveDisplayIdentity_ContributesNoName()
    {
        var index = BuildIndex(SensitivePlan("""{ "display_name": true }"""));

        index.Find(UserId).Should().NotBeEmpty().And.OnlyContain(entry => entry.Name == "azuread_group.secret");
        index.TryGetDisplayIdentity("azuread_group.secret", out _).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that masked identifiers are not indexed, while a visible one of the same resource is.
    /// </summary>
    [Test]
    public void Load_SensitiveIdentifiers_NotIndexed()
    {
        var index = BuildIndex(SensitivePlan("""{ "id": true, "object_id": true }"""));

        index.Find(UserId).Should().BeEmpty();
        index.Find(ClientId).Should().ContainSingle(entry => entry.Attribute == "client_id" && entry.Name == "Secret Team");
    }

    /// <summary>
    /// Verifies that masked values in the prior state follow the same rules.
    /// </summary>
    [Test]
    public void Load_SensitivePriorState_ContributesNoNameOrIdentifier()
    {
        var plan = Plan.Replace(
            "\"values\": { \"display_name\": \"Jane Doe\"",
            "\"sensitive_values\": { \"display_name\": true, \"object_id\": true }, \"values\": { \"display_name\": \"Jane Doe\"",
            System.StringComparison.Ordinal);

        BuildIndex(plan).Find(UserId).Should().ContainSingle(entry => entry.Attribute == "id" && entry.Name == "module.identity.data.azuread_user.jane");
    }

    /// <summary>
    /// Creates a plan with one group whose after state has the given sensitive attributes.
    /// </summary>
    private static string SensitivePlan(string afterSensitive) => $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.9.0",
          "resource_changes": [
            {
              "address": "azuread_group.secret", "mode": "managed", "type": "azuread_group", "name": "secret",
              "provider_name": "registry.terraform.io/hashicorp/azuread",
              "change": { "actions": ["create"], "before": null,
                          "after": { "display_name": "Secret Team", "id": "{{UserId}}", "object_id": "{{UserId}}", "client_id": "{{ClientId}}" },
                          "after_unknown": {}, "after_sensitive": {{afterSensitive}} }
            }
          ]
        }
        """;
}
