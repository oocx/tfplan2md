using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests indexing the refreshed <c>prior_state</c> (C16 and malformed state edge cases).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 2).
/// </summary>
public class PriorStateIndexTests
{
    private const string Route = "{\"address\":\"azurerm_route.a\",\"mode\":\"managed\",\"type\":\"azurerm_route\",\"name\":\"a\",\"values\":{\"name\":\"a\"}}";

    private static PriorStateIndex Index(string priorStateJson)
    {
        using var document = JsonDocument.Parse(priorStateJson);
        return PriorStateIndex.Build(document.RootElement.Clone());
    }

    [Test]
    public void ResourcesOfType_RootModuleResource_IsIndexed()
    {
        var index = Index("{\"values\":{\"root_module\":{\"resources\":[" + Route + "]}}}");

        var resource = index.ResourcesOfType("azurerm_route").Should().ContainSingle().Subject;
        resource.Address.Should().Be("azurerm_route.a");
        resource.Values.GetProperty("name").GetString().Should().Be("a");
        index.ResourcesOfType("azurerm_subnet").Should().BeEmpty();
    }

    [Test]
    public void ResourcesOfType_ChildModuleResource_IsIndexed()
    {
        var nested = Route.Replace("azurerm_route.a", "module.net.module.inner.azurerm_route.b", StringComparison.Ordinal);
        var index = Index("{\"values\":{\"root_module\":{\"resources\":[" + Route + "],\"child_modules\":[{\"address\":\"module.net\",\"child_modules\":[{\"resources\":[" + nested + "]}]}]}}}");

        index.ResourcesOfType("azurerm_route").Select(resource => resource.Address).Should().Equal(
            "azurerm_route.a",
            "module.net.module.inner.azurerm_route.b");
    }

    [Test]
    public void ResourcesOfType_DataSource_IsNotIndexed()
    {
        var index = Index("{\"values\":{\"root_module\":{\"resources\":[" + Route.Replace("\"managed\"", "\"data\"", StringComparison.Ordinal) + "]}}}");

        index.ResourcesOfType("azurerm_route").Should().BeEmpty();
    }

    [Test]
    [Arguments("\"text\"")]
    [Arguments("{}")]
    [Arguments("{\"values\":3}")]
    [Arguments("{\"values\":{\"root_module\":[]}}")]
    [Arguments("{\"values\":{\"root_module\":{\"resources\":{}}}}")]
    [Arguments("{\"values\":{\"root_module\":{\"resources\":[1,null,{\"mode\":\"managed\",\"address\":\"x.y\",\"type\":\"x\"}]}}}")]
    [Arguments("{\"values\":{\"root_module\":{\"resources\":[{\"mode\":\"managed\",\"address\":3,\"type\":\"x\",\"values\":{}}]}}}")]
    [Arguments("{\"values\":{\"root_module\":{\"child_modules\":[3,{\"resources\":\"x\"}]}}}")]
    public void ResourcesOfType_MalformedPriorState_ReturnsEmptyWithoutThrowing(string priorStateJson)
    {
        var index = Index(priorStateJson);

        index.ResourcesOfType("x").Should().BeEmpty();
        index.ResourcesOfType("azurerm_route").Should().BeEmpty();
    }

    [Test]
    public void Build_NoPriorState_IsEmpty()
    {
        PriorStateIndex.Build(null).ResourcesOfType("azurerm_route").Should().BeEmpty();
    }

    [Test]
    public void Parse_MalformedPriorState_ParsesPlan()
    {
        var plan = new TerraformPlanParser().Parse("{\"format_version\":\"1.2\",\"terraform_version\":\"1.14.0\",\"resource_changes\":[],\"prior_state\":{\"values\":[1,\"x\"]}}");

        plan.PriorState.Should().NotBeNull();
        PriorStateIndex.Build(plan.PriorState).ResourcesOfType("x").Should().BeEmpty();
    }
}
