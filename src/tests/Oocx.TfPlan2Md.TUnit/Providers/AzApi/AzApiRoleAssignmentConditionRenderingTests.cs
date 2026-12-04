using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Tests.Providers.AzureRM;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Providers.AzApi;

/// <summary>
/// Tests the condition section of <c>azapi_resource</c> role assignments and PIM schedule requests (spec S2, S3, P1, W6).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
/// </summary>
public class AzApiRoleAssignmentConditionRenderingTests
{
    /// <summary>Role assignment type with API version.</summary>
    private const string RoleAssignmentType = "Microsoft.Authorization/roleAssignments@2022-04-01";

    /// <summary>Actions of a create.</summary>
    private static readonly string[] CreateActions = ["create"];

    /// <summary>Actions of an update.</summary>
    private static readonly string[] UpdateActions = ["update"];

    /// <summary>
    /// Verifies an azapi role assignment shows the same section as azurerm.
    /// </summary>
    [Test]
    public void Render_AzApiRoleAssignment_SectionMatchesAzureRm()
    {
        var azapi = Section(Render(Create(RoleAssignmentType, Body(Issue695))));
        var azurerm = Section(RenderAzureRm(RoleAssignmentConditionRenderingTests.Plan(RoleAssignmentConditionRenderingTests.Create(RoleAssignmentConditionRenderingTests.Attributes(Issue695)))));

        azapi.Should().StartWith("**Condition (ABAC v2.0):** role assignment delegation");
        azapi.Should().Be(azurerm);
    }

    /// <summary>
    /// Verifies a PIM eligibility schedule request gets the section.
    /// </summary>
    [Test]
    public void Render_AzApiRoleEligibilityScheduleRequest_SectionShown()
    {
        Render(Create("Microsoft.Authorization/roleEligibilityScheduleRequests@2022-04-01-preview", Body(Example6Acr)))
            .Should().Contain("**Condition (ABAC v2.0):** role assignment delegation");
    }

    /// <summary>
    /// Verifies a PIM assignment schedule request gets the section.
    /// </summary>
    [Test]
    public void Render_AzApiRoleAssignmentScheduleRequest_SectionShown()
    {
        Render(Create("Microsoft.Authorization/roleAssignmentScheduleRequests@2022-04-01-preview", Body(Example6Acr)))
            .Should().Contain("**Condition (ABAC v2.0):** role assignment delegation");
    }

    /// <summary>
    /// Verifies the condition and its version are not in the body table.
    /// </summary>
    [Test]
    public void Render_AzApiBody_ConditionAndVersionNotInBodyTable()
    {
        var markdown = Render(Create(RoleAssignmentType, Body(Issue695)));

        markdown.Should().NotContain("| condition |");
        markdown.Should().NotContain("conditionVersion");
        markdown.Should().Contain("| principalId |");
        markdown.IndexOf("**Condition", StringComparison.Ordinal).Should().BeGreaterThan(markdown.IndexOf("#### Body", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies another type keeps properties.condition in the body.
    /// </summary>
    [Test]
    public void Render_AzApiOtherType_PropertiesConditionStaysInBody()
    {
        var markdown = Render(Create("Microsoft.Storage/storageAccounts@2023-01-01", Body(ClientIpCondition)));

        markdown.Should().NotContain("**Condition");
        markdown.Should().Contain("| condition |");
    }

    /// <summary>
    /// Verifies a body given as a JSON string is read.
    /// </summary>
    [Test]
    public void Render_AzApiStringBody_ConditionExtracted()
    {
        var markdown = Render(Create(RoleAssignmentType, JsonSerializer.Serialize(Body(Example1ConstrainRoles))));

        markdown.Should().Contain("**Condition (ABAC v2.0):** role assignment delegation");
        markdown.Should().NotContain("| condition |");
    }

    /// <summary>
    /// Verifies an update that changes only the condition has no empty Body Changes block.
    /// </summary>
    [Test]
    public void Render_AzApiUpdateOnlyConditionChanged_NoEmptyBodyChangesBlock()
    {
        var markdown = Render(Update(RoleAssignmentType, Body(Example7WriteOnly), Body(Example1ConstrainRoles)));

        markdown.Should().NotContain("Body Changes");
        markdown.Should().NotContain("No body changes detected");
        markdown.Should().Contain("**Condition (ABAC v2.0):** changed");
        markdown.Should().Contain("Remove roles: now restricted");
    }

    /// <summary>
    /// Verifies the type is matched case-insensitively and with any API version.
    /// </summary>
    [Test]
    public void Render_AzApiTypeCaseInsensitiveWithApiVersion_Matched()
    {
        Render(Create("microsoft.authorization/ROLEASSIGNMENTS@2020-04-01-preview", Body(Example1ConstrainRoles)))
            .Should().Contain("**Condition (ABAC v2.0):** role assignment delegation");
    }

    /// <summary>
    /// Verifies a sensitive body condition is masked.
    /// </summary>
    [Test]
    public void Render_AzApiSensitiveBodyCondition_Masked()
    {
        var sensitive = new Dictionary<string, object?> { ["body"] = new Dictionary<string, object?> { ["properties"] = new Dictionary<string, object?> { ["condition"] = true } } };

        var markdown = Render(Create(RoleAssignmentType, Body(Example7WriteOnly), sensitive));

        markdown.Should().Contain("**Condition (ABAC v2.0):** (sensitive)");
        markdown.Should().NotContain("ActionMatches");
    }

    /// <summary>
    /// Verifies auto mode opens an azapi resource whose condition shows a warning.
    /// </summary>
    [Test]
    public void Render_AzApiAutoMode_ConditionWithWarnings_DetailsOpen()
    {
        Render(Create(RoleAssignmentType, Body(Example7WriteOnly))).Should().Contain("<details open style=");
    }

    /// <summary>
    /// Verifies auto mode keeps an azapi resource without condition warnings closed.
    /// </summary>
    [Test]
    public void Render_AzApiAutoMode_ConditionWithoutWarnings_DetailsClosed()
    {
        Render(Create(RoleAssignmentType, Body(Example1ConstrainRoles))).Should().NotContain("<details open");
    }

    /// <summary>
    /// Builds a role assignment body.
    /// </summary>
    /// <param name="condition">The condition text.</param>
    /// <returns>The body.</returns>
    private static Dictionary<string, object?> Body(string condition) => new()
    {
        ["properties"] = new Dictionary<string, object?>
        {
            ["roleDefinitionId"] = "/providers/Microsoft.Authorization/roleDefinitions/f58310d9-a9f6-439a-9e8d-f62e7b41a168",
            ["principalId"] = "11111111-1111-1111-1111-111111111111",
            ["principalType"] = "ServicePrincipal",
            ["condition"] = condition,
            ["conditionVersion"] = "2.0",
        },
    };

    /// <summary>
    /// Builds a create plan for one azapi resource.
    /// </summary>
    /// <param name="type">The azapi type.</param>
    /// <param name="body">The body object or JSON string.</param>
    /// <param name="afterSensitive">Optional after_sensitive tree.</param>
    /// <returns>The plan JSON.</returns>
    private static string Create(string type, object body, object? afterSensitive = null)
        => Plan(new Dictionary<string, object?>
        {
            ["actions"] = CreateActions,
            ["before"] = null,
            ["after"] = State(type, body),
            ["after_unknown"] = new Dictionary<string, object?>(),
            ["after_sensitive"] = afterSensitive ?? new Dictionary<string, object?>(),
        });

    /// <summary>
    /// Builds an update plan for one azapi resource.
    /// </summary>
    /// <param name="type">The azapi type.</param>
    /// <param name="before">The before body.</param>
    /// <param name="after">The after body.</param>
    /// <returns>The plan JSON.</returns>
    private static string Update(string type, object before, object after)
        => Plan(new Dictionary<string, object?>
        {
            ["actions"] = UpdateActions,
            ["before"] = State(type, before),
            ["after"] = State(type, after),
            ["after_unknown"] = new Dictionary<string, object?>(),
        });

    /// <summary>
    /// Builds the azapi state.
    /// </summary>
    /// <param name="type">The azapi type.</param>
    /// <param name="body">The body.</param>
    /// <returns>The state.</returns>
    private static Dictionary<string, object?> State(string type, object body) => new()
    {
        ["type"] = type,
        ["name"] = "delegate",
        ["parent_id"] = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-example",
        ["body"] = body,
    };

    /// <summary>
    /// Wraps a change in a plan.
    /// </summary>
    /// <param name="change">The change object.</param>
    /// <returns>The plan JSON.</returns>
    private static string Plan(Dictionary<string, object?> change) => JsonSerializer.Serialize(new Dictionary<string, object?>
    {
        ["format_version"] = "1.2",
        ["terraform_version"] = "1.14.0",
        ["resource_changes"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["address"] = "azapi_resource.delegate",
                ["mode"] = "managed",
                ["type"] = "azapi_resource",
                ["name"] = "delegate",
                ["provider_name"] = "registry.terraform.io/azure/azapi",
                ["change"] = change,
            },
        },
    });

    /// <summary>
    /// Renders a plan with the AzApi provider.
    /// </summary>
    /// <param name="json">The plan JSON.</param>
    /// <returns>The markdown.</returns>
    private static string Render(string json) => RenderWith(json, new AzApiModule());

    /// <summary>
    /// Renders a plan with the AzureRM provider.
    /// </summary>
    /// <param name="json">The plan JSON.</param>
    /// <returns>The markdown.</returns>
    private static string RenderAzureRm(string json)
        => RenderWith(json, new AzureRMModule(largeValueFormat: LargeValueFormat.InlineDiff, principalMapper: new NullPrincipalMapper()));

    /// <summary>
    /// Renders a plan with one provider module.
    /// </summary>
    /// <param name="json">The plan JSON.</param>
    /// <param name="module">The provider module.</param>
    /// <returns>The markdown.</returns>
    private static string RenderWith(string json, IProvider module)
    {
        var plan = new TerraformPlanParser().Parse(json);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(module);
        var model = new ReportModelBuilder(services: new ReportModelBuilderServices(ProviderRegistry: providerRegistry)).Build(plan);
        return new MarkdownRenderer(providerRegistry: providerRegistry).Render(model);
    }

    /// <summary>
    /// Cuts the condition section out of a rendered report.
    /// </summary>
    /// <param name="markdown">The markdown.</param>
    /// <returns>The section from its heading to the end of the raw view.</returns>
    private static string Section(string markdown)
    {
        var start = markdown.IndexOf("**Condition", StringComparison.Ordinal);
        var end = markdown.IndexOf("</details>", start, StringComparison.Ordinal);
        return markdown[start..end];
    }
}
