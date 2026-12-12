using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Secret-leak regression tests for summary line context and tag badges (D4): name, resource group, location,
/// subscription and tags marked sensitive must not appear in the <c>&lt;summary&gt;</c> line or the tag badges, for
/// generic and provider-mapped resource types.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public class SummarySensitivityTests
{
    /// <summary>Provider name of the AzureRM provider.</summary>
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";

    /// <summary>
    /// Verifies that the summary line of an unmapped resource does not show a sensitive name, resource group, location
    /// or subscription.
    /// </summary>
    [Test]
    public void BuildSummaryHtml_LocationAndResourceGroupSensitive_DoesNotRenderValues()
    {
        const string after = """{"name": "LEAK_NAME", "location": "LEAK_LOC", "resource_group_name": "LEAK_RG", "subscription_id": "LEAK_SUB"}""";
        const string marks = """{"name": true, "location": true, "resource_group_name": true, "subscription_id": true}""";

        var block = ResourceBlock(Render(Plan("foo_thing", "registry.terraform.io/acme/foo", ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
    }

    /// <summary>
    /// Verifies that the summary line of a mapped type (storage account) hides a sensitive name, resource group and
    /// location, while a non-sensitive account tier still appears.
    /// </summary>
    [Test]
    public void BuildSummaryHtml_MappedTypeSensitiveName_DoesNotRenderValues()
    {
        const string after = """{"name": "leakstorage", "resource_group_name": "LEAK_RG", "location": "LEAK_LOC", "account_tier": "Standard", "account_replication_type": "LRS"}""";
        const string marks = """{"name": true, "resource_group_name": true, "location": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_storage_account", AzureRm, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("leakstorage");
        block.Should().NotContain("LEAK");
        SummaryLine(block).Should().NotContain("LEAK");
    }

    /// <summary>
    /// Verifies that sensitive tags appear in no tag badge, on create and on delete.
    /// </summary>
    [Test]
    public void BuildTagsBadges_TagsSensitive_DoesNotRenderTagValues()
    {
        const string state = """{"name": "rg-visible", "location": "westeurope", "tags": {"owner": "LEAK_TAG", "costcenter": "LEAK_CC"}}""";

        var create = ResourceBlock(Render(Plan("azurerm_resource_group", AzureRm, ["create"], null, state, "false", """{"tags": true}""")), "ex");
        var delete = ResourceBlock(Render(Plan("azurerm_resource_group", AzureRm, ["delete"], state, null, """{"tags": true}""", "false")), "ex");

        foreach (var block in new[] { create, delete })
        {
            block.Should().NotContain("LEAK");
            block.Should().Contain("rg-visible");
        }
    }

    /// <summary>
    /// Verifies that provider summary builders (Azure AD user, API Management subresource) hide sensitive context values.
    /// </summary>
    [Test]
    public void BuildSummaryHtml_ProviderSummarySensitive_DoesNotRenderValues()
    {
        var user = ResourceBlock(
            Render(Plan(
                "azuread_user",
                "registry.terraform.io/hashicorp/azuread",
                ["create"],
                null,
                """{"display_name": "LEAK_DISPLAY", "user_principal_name": "leak.upn@example.com", "mail": "visible@example.com"}""",
                "false",
                """{"display_name": true, "user_principal_name": true}""")),
            "ex");
        var apim = ResourceBlock(
            Render(Plan(
                "azurerm_api_management_api",
                AzureRm,
                ["create"],
                null,
                """{"name": "LEAK_API", "api_management_name": "LEAK_APIM", "resource_group_name": "rg-visible"}""",
                "false",
                """{"name": true, "api_management_name": true}""")),
            "ex");

        user.Should().NotContain("LEAK");
        user.Should().NotContain("leak.upn");
        apim.Should().NotContain("LEAK");
        apim.Should().Contain("rg-visible");
    }

    /// <summary>
    /// Verifies that identity-based import details mask values matching whole-resource or attribute sensitivity marks
    /// unless <c>--show-sensitive</c> is enabled, while preserving unmarked identity fields (Issue 169 F5).
    /// </summary>
    [Test]
    public void RenderRefactoring_IdentityImportSensitive_MasksSensitiveValuesAndPreservesNonSensitive()
    {
        const string wholeSensitivePlan = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "aws_s3_bucket.secret_whole",
                  "mode": "managed",
                  "type": "aws_s3_bucket",
                  "name": "secret_whole",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["no-op"],
                    "before": { "bucket": "SECRET_BUCKET" },
                    "after": { "bucket": "SECRET_BUCKET" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": true,
                    "importing": {
                      "identity": {
                        "bucket": "SECRET_BUCKET",
                        "account_id": "SECRET_ACCOUNT"
                      }
                    }
                  }
                }
              ]
            }
            """;

        const string partialSensitivePlan = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "aws_s3_bucket.secret_field",
                  "mode": "managed",
                  "type": "aws_s3_bucket",
                  "name": "secret_field",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["no-op"],
                    "before": { "bucket": "SECRET_BUCKET" },
                    "after": { "bucket": "SECRET_BUCKET" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": { "bucket": true },
                    "importing": {
                      "identity": {
                        "bucket": "SECRET_BUCKET",
                        "account_id": "visible-1234"
                      }
                    }
                  }
                }
              ]
            }
            """;

        var maskedWhole = Render(wholeSensitivePlan);
        maskedWhole.Should().Contain("## Refactoring Summary")
            .And.Contain("Identity: (sensitive)")
            .And.NotContain("SECRET_BUCKET")
            .And.NotContain("SECRET_ACCOUNT");

        var revealedWhole = Render(wholeSensitivePlan, "--show-sensitive");
        revealedWhole.Should().Contain("Identity: bucket=`SECRET_BUCKET`, account_id=`SECRET_ACCOUNT`");

        var maskedPartial = Render(partialSensitivePlan);
        maskedPartial.Should().Contain("## Refactoring Summary")
            .And.Contain("Identity: bucket=(sensitive), account_id=`visible-1234`")
            .And.NotContain("SECRET_BUCKET");
    }
}
