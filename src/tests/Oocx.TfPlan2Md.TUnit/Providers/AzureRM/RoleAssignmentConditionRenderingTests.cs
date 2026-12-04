using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Tests the condition section of <c>azurerm_role_assignment</c> through the full pipeline (spec S1, P1, P5, P7, W6).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
/// </summary>
public class RoleAssignmentConditionRenderingTests
{
    /// <summary>
    /// Verifies the #695 plan shows the delegation summary table.
    /// </summary>
    [Test]
    public void Render_Issue695Plan_ShowsDelegationSummaryTable()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/issue-695-condition-plan.json"));

        markdown.Should().Contain("**Condition (ABAC v2.0):** role assignment delegation\n\n| Action | Allowed roles | Allowed principal types | Allowed principals |");
        markdown.Should().Contain("| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |");
    }

    /// <summary>
    /// Verifies neither condition nor condition_version is a table row.
    /// </summary>
    [Test]
    public void Render_Issue695Plan_ConditionAndVersionNotInAttributeTable()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/issue-695-condition-plan.json"));

        markdown.Should().NotContain("| condition |");
        markdown.Should().NotContain("| condition_version |");
        markdown.Should().Contain("| scope |");
    }

    /// <summary>
    /// Verifies the condition text appears exactly once, inside the raw view.
    /// </summary>
    [Test]
    public void Render_Issue695Plan_ConditionTextOnlyInsideRawView()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/issue-695-condition-plan.json"));

        var marker = "ForAnyOfAnyValues:StringEqualsIgnoreCase";
        CountOccurrences(markdown, marker).Should().Be(2);
        markdown.IndexOf(marker, StringComparison.Ordinal).Should().BeGreaterThan(markdown.IndexOf("<summary>Raw condition</summary>", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies an update that changes only the condition omits the attribute table.
    /// </summary>
    [Test]
    public void Render_UpdateOnlyConditionChanged_AttributeTableOmitted()
    {
        var markdown = RenderPlan(Plan(Update(Attributes(Example7WriteOnly), Attributes(Example1ConstrainRoles))));

        markdown.Should().NotContain("| Attribute |");
        markdown.Should().Contain("**Condition (ABAC v2.0):** changed");
    }

    /// <summary>
    /// Verifies an update that changes only the condition does not fall back to the default renderer.
    /// </summary>
    [Test]
    public void Render_UpdateOnlyConditionChanged_DoesNotFallBackToDefaultRenderer()
    {
        var markdown = RenderPlan(Plan(Update(Attributes(Example7WriteOnly), Attributes(Example1ConstrainRoles))));

        markdown.Should().Contain("Remove roles: now restricted");
        markdown.Should().NotContain("| condition |");
        markdown.Should().NotContain("Large values");
    }

    /// <summary>
    /// Verifies auto mode opens a resource whose condition shows a warning.
    /// </summary>
    [Test]
    public void Render_AutoMode_ConditionWithWarnings_DetailsOpen()
    {
        RenderPlan(Plan(Create(Attributes(Example7WriteOnly)))).Should().Contain("<details open style=");
    }

    /// <summary>
    /// Verifies auto mode keeps a resource without condition warnings closed.
    /// </summary>
    [Test]
    public void Render_AutoMode_ConditionWithoutWarnings_DetailsClosed()
    {
        RenderPlan(Plan(Create(Attributes(Example1ConstrainRoles)))).Should().NotContain("<details open");
    }

    /// <summary>
    /// Verifies closed mode keeps a resource closed despite warnings.
    /// </summary>
    [Test]
    public void Render_ClosedMode_ConditionWithWarnings_DetailsClosed()
    {
        RenderPlan(Plan(Create(Attributes(Example7WriteOnly))), new ReportModelBuilderOptions(DetailsDisplayMode: DetailsDisplayMode.Closed))
            .Should().NotContain("<details open");
    }

    /// <summary>
    /// Verifies a version without a condition stays in the attribute table (P5).
    /// </summary>
    [Test]
    public void Render_NullConditionWithVersion_VersionStaysInTable()
    {
        var markdown = RenderPlan(Plan(Create(Attributes(null))));

        markdown.Should().Contain("| condition_version | `2.0` |");
        markdown.Should().NotContain("**Condition");
    }

    /// <summary>
    /// Verifies a role assignment without a condition renders without a section.
    /// </summary>
    [Test]
    public void Render_RoleAssignmentWithoutCondition_OutputUnchanged()
    {
        var attributes = Attributes(null);
        attributes.Remove("condition_version");

        var markdown = RenderPlan(Plan(Create(attributes)));

        markdown.Should().NotContain("Condition");
        markdown.Should().Contain("| scope |");
    }

    /// <summary>
    /// Verifies a sensitive condition shows only the masked heading.
    /// </summary>
    [Test]
    public void Render_SensitiveCondition_MaskedHeadingOnly()
    {
        var markdown = RenderPlan(Plan(Create(Attributes(Example7WriteOnly), afterSensitive: new Dictionary<string, object?> { ["condition"] = true })));

        markdown.Should().Contain("**Condition (ABAC v2.0):** (sensitive)");
        markdown.Should().NotContain("ActionMatches");
        markdown.Should().NotContain("Backup");
        markdown.Should().NotContain("<details open");
    }

    /// <summary>
    /// Verifies a condition known after apply shows only that heading.
    /// </summary>
    [Test]
    public void Render_UnknownCondition_KnownAfterApplyHeading()
    {
        var markdown = RenderPlan(Plan(Create(Attributes(null), afterUnknown: new Dictionary<string, object?> { ["condition"] = true })));

        markdown.Should().Contain("**Condition (ABAC v2.0):** (known after apply)");
    }

    /// <summary>
    /// Verifies condition warnings do not change the code analysis summary (W4).
    /// </summary>
    [Test]
    public void Render_ConditionWarnings_CodeAnalysisSummaryUnchanged()
    {
        var markdown = RenderPlan(Plan(Create(Attributes(Example7WriteOnly))));

        markdown.Should().Contain("**Medium:**");
        markdown.Should().NotContain("Code Analysis");
    }

    /// <summary>
    /// Builds a create change.
    /// </summary>
    /// <param name="after">The after attributes.</param>
    /// <param name="afterSensitive">Optional after_sensitive tree.</param>
    /// <param name="afterUnknown">Optional after_unknown tree.</param>
    /// <returns>The change object.</returns>
    internal static Dictionary<string, object?> Create(Dictionary<string, object?> after, object? afterSensitive = null, object? afterUnknown = null)
        => new()
        {
            ["actions"] = new[] { "create" },
            ["before"] = null,
            ["after"] = after,
            ["after_unknown"] = afterUnknown ?? new Dictionary<string, object?>(),
            ["after_sensitive"] = afterSensitive ?? new Dictionary<string, object?>(),
        };

    /// <summary>
    /// Builds an update change.
    /// </summary>
    /// <param name="before">The before attributes.</param>
    /// <param name="after">The after attributes.</param>
    /// <returns>The change object.</returns>
    internal static Dictionary<string, object?> Update(Dictionary<string, object?> before, Dictionary<string, object?> after)
        => new()
        {
            ["actions"] = new[] { "update" },
            ["before"] = before,
            ["after"] = after,
            ["after_unknown"] = new Dictionary<string, object?>(),
        };

    /// <summary>
    /// Builds role assignment attributes with a condition.
    /// </summary>
    /// <param name="condition">The condition text, or <c>null</c>.</param>
    /// <returns>The attributes.</returns>
    internal static Dictionary<string, object?> Attributes(string? condition) => new()
    {
        ["scope"] = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-example",
        ["role_definition_name"] = "Role Based Access Control Administrator",
        ["principal_id"] = "11111111-1111-1111-1111-111111111111",
        ["principal_type"] = "ServicePrincipal",
        ["condition"] = condition,
        ["condition_version"] = "2.0",
    };

    /// <summary>
    /// Builds a plan with one role assignment.
    /// </summary>
    /// <param name="change">The change object.</param>
    /// <returns>The plan JSON.</returns>
    internal static string Plan(Dictionary<string, object?> change) => JsonSerializer.Serialize(new Dictionary<string, object?>
    {
        ["format_version"] = "1.2",
        ["terraform_version"] = "1.14.0",
        ["resource_changes"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["address"] = "azurerm_role_assignment.delegate",
                ["mode"] = "managed",
                ["type"] = "azurerm_role_assignment",
                ["name"] = "delegate",
                ["provider_name"] = "registry.terraform.io/hashicorp/azurerm",
                ["change"] = change,
            },
        },
    });

    /// <summary>
    /// Renders a plan with the AzureRM provider.
    /// </summary>
    /// <param name="json">The plan JSON.</param>
    /// <param name="options">Optional builder options.</param>
    /// <returns>The markdown.</returns>
    private static string RenderPlan(string json, ReportModelBuilderOptions? options = null)
    {
        var plan = new TerraformPlanParser().Parse(json);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(largeValueFormat: LargeValueFormat.InlineDiff, principalMapper: new NullPrincipalMapper()));
        var model = new ReportModelBuilder(options, new ReportModelBuilderServices(ProviderRegistry: providerRegistry)).Build(plan);
        return new MarkdownRenderer(providerRegistry: providerRegistry).Render(model);
    }

    /// <summary>
    /// Counts non-overlapping occurrences of a marker.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="marker">The marker.</param>
    /// <returns>The count.</returns>
    private static int CountOccurrences(string text, string marker)
        => (text.Length - text.Replace(marker, string.Empty, StringComparison.Ordinal).Length) / marker.Length;
}
