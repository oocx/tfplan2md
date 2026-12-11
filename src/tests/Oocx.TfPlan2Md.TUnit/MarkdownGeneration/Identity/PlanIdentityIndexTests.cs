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
}
