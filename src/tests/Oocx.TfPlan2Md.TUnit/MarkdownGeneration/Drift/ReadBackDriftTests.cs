using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests grouping likely provider read-back drift (R1–R6, I6 read-back part).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 6).
/// </summary>
public class ReadBackDriftTests
{
    private const string Nbsp = "\u00A0";

    private static Resource Container(string name, string before, string after, string? afterSensitive = null)
        => Res(["update"], before, after, $"azurerm_storage_container.{name}", "azurerm_storage_container", afterSensitive: afterSensitive);

    private static Resource UrlContainer(string name) => Container(name, "{\"url\":null}", $"{{\"url\":\"https://st/{name}\"}}");

    [Test]
    public void Build_NullToValueOnTwoContainers_FormsOneGroupWithBothAfterValues()
    {
        var model = BuildModel(PlanJson([], [UrlContainer("logs"), UrlContainer("data")]));

        var group = model.ReadBackDrift.Should().ContainSingle().Subject;
        group.ResourceType.Should().Be("azurerm_storage_container");
        group.AttributePath.Should().Be("url");
        group.Entries.Select(entry => (entry.Address, entry.After)).Should().Equal(
            ("azurerm_storage_container.data", "https://st/data"),
            ("azurerm_storage_container.logs", "https://st/logs"));
        model.Drift.Should().BeEmpty();
    }

    [Test]
    public void Render_ReadBackGroup_SummaryUsesPluralAndLabel()
    {
        var markdown = Render(PlanJson([], [UrlContainer("logs"), UrlContainer("data")]));

        markdown.Should().Contain(
            $"<details><summary>📖{Nbsp}2 azurerm_storage_container resources — <code>url</code>: no value → set, likely provider read-back</summary>\n\n" +
            "- <code>azurerm_storage_container.data</code>: <code>https://st/data</code>\n" +
            "- <code>azurerm_storage_container.logs</code>: <code>https://st/logs</code>\n\n" +
            "</details>");
    }

    [Test]
    public void Render_ReadBackToEmptyString_HasNoTrailingSpace()
    {
        var markdown = Render(PlanJson([], [Container("data", "{\"url\":null}", "{\"url\":\"\"}")]));

        markdown.Should().Contain("- <code>azurerm_storage_container.data</code>:\n");
        markdown.Should().NotContain("<code>azurerm_storage_container.data</code>: \n");
    }

    [Test]
    public void Render_ReadBackSingleResource_UsesSingular()
    {
        var markdown = Render(PlanJson([], [UrlContainer("logs")]));

        markdown.Should().Contain($"📖{Nbsp}1 azurerm_storage_container resource — <code>url</code>");
    }

    [Test]
    public void Build_AttributeOfAddedElement_IsNotReadBack()
    {
        var table = Res(["update"],
            "{\"route\":[{\"name\":\"a\",\"next_hop_type\":\"Internet\"}]}",
            "{\"route\":[{\"name\":\"a\",\"next_hop_type\":\"Internet\"},{\"name\":\"b\",\"next_hop_type\":\"Internet\"}]}",
            "azurerm_route_table.hub", "azurerm_route_table");

        var model = BuildModel(PlanJson([], [table]));

        model.ReadBackDrift.Should().BeEmpty();
        model.Drift.Should().NotBeEmpty();
    }

    [Test]
    public void Build_NewMapKey_IsNotReadBack()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"metadata\":{}}", "{\"metadata\":{\"env\":\"prod\"}}")]));

        model.ReadBackDrift.Should().BeEmpty();
        model.Drift.Should().ContainSingle().Which.AttributePath.Should().Be("metadata.env");
    }

    [Test]
    public void Build_NullMapToValue_IsNotReadBack()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"metadata\":null}", "{\"metadata\":{\"env\":\"prod\"}}")]));

        model.ReadBackDrift.Should().BeEmpty();
    }

    [Test]
    public void Build_NullListToValue_IsNotReadBack()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"hosts\":null}", "{\"hosts\":" + L("a") + "}")]));

        model.ReadBackDrift.Should().BeEmpty();
        model.CollectionDrift.Should().ContainSingle();
    }

    [Test]
    public void Build_ValueToDifferentValue_IsNotReadBack()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"url\":\"a\"}", "{\"url\":\"b\"}")]));

        model.ReadBackDrift.Should().BeEmpty();
        model.Drift.Should().ContainSingle();
    }

    [Test]
    public void Build_SensitiveNullToValue_MasksAfterInReadBackGroup()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"value\":null}", "{\"value\":\"SECRET\"}", afterSensitive: "{\"value\":true}")]));

        model.ReadBackDrift.Should().ContainSingle().Which.Entries.Should().ContainSingle().Which.After.Should().Be("(sensitive)");
        Render(PlanJson([], [Container("data", "{\"value\":null}", "{\"value\":\"SECRET\"}", afterSensitive: "{\"value\":true}")]))
            .Should().NotContain("SECRET");
    }

    [Test]
    public void Build_ReadBackAndOtherAttributeOnSameResource_OtherKeepsScalarGroup()
    {
        var model = BuildModel(PlanJson([], [Container("data", "{\"url\":null,\"access\":\"private\"}", "{\"url\":\"u\",\"access\":\"blob\"}")]));

        model.ReadBackDrift.Should().ContainSingle();
        var group = model.Drift.Should().ContainSingle().Subject;
        (group.AttributePath, group.Before, group.After).Should().Be(("access", "private", "blob"));
    }

    [Test]
    public void Build_IgnoredNullToValue_IsNotReadBack()
    {
        var model = BuildModel(PlanJson([], [UrlContainer("data")]), DriftIgnoreFilterTests.WithRules("azurerm_storage_container.url"));

        model.ReadBackDrift.Should().BeEmpty();
        model.IgnoredDrift.Should().NotBeNull();
    }

    [Test]
    public void Render_ReadBackAfterScalarDrift_AndBeforeIgnoredNote()
    {
        var other = Res(["update"], "{\"a\":1}", "{\"a\":2}", "zz_type.one", "zz_type");
        var repo = Res(["update"], "{\"size\":1}", "{\"size\":2}", "azuredevops_git_repository.api", "azuredevops_git_repository");

        var markdown = Render(PlanJson([], [UrlContainer("data"), other, repo]), DriftIgnoreFilterTests.WithRules("azuredevops_git_repository.size"));

        var scalar = markdown.IndexOf("zz_type resources", StringComparison.Ordinal);
        var readBack = markdown.IndexOf("📖", StringComparison.Ordinal);
        var ignored = markdown.IndexOf("🔕", StringComparison.Ordinal);
        scalar.Should().BeGreaterThan(-1);
        readBack.Should().BeGreaterThan(scalar);
        ignored.Should().BeGreaterThan(readBack);
    }
}
