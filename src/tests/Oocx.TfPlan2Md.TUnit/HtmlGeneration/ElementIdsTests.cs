using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests that element ids are readable, safe in fragments and selectors, and unique within a report.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4).
/// </summary>
public class ElementIdsTests
{
    [Test]
    public void Create_Address_ReplacesUnsafeCharacters()
        => new ElementIds().Create("r", "module.app[\"web\"].azurerm_app.main[0]")
            .Should().Be("r-module-app--web---azurerm_app-main-0-");

    [Test]
    public void Create_SameKeyTwice_AddsSuffix()
    {
        var ids = new ElementIds();

        ids.Create("r", "a.b").Should().Be("r-a-b");
        ids.Create("r", "a/b").Should().Be("r-a-b-2");
        ids.Create("r", "a b").Should().Be("r-a-b-3");
    }

    [Test]
    public void Create_KeyThatLooksLikeASuffix_StaysUnique()
    {
        var ids = new ElementIds();

        var created = new[] { ids.Create("r", "a"), ids.Create("r", "a"), ids.Create("r", "a-2") };

        created.Should().OnlyHaveUniqueItems().And.Equal("r-a", "r-a-2", "r-a-2-2");
    }

    [Test]
    public void Slug_EmptyKey_IsNotEmpty()
        => ElementIds.Slug(string.Empty).Should().Be("-");
}
