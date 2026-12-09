using System.IO;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Invariant: no report has two sibling headings with the same text (markdownlint MD024 with
/// <c>siblings_only</c>, as configured in <c>.markdownlint.json</c>).
/// </summary>
/// <remarks>
/// Resources are <c>&lt;details&gt;</c> blocks, not headings, so every heading a resource writes is a sibling of
/// the same-level headings of all other resources in its module. The Docker-category lint test catches this only
/// where Docker runs; this test checks the same rule on every test plan without Docker.
/// Related issue: https://github.com/oocx/tfplan2md/issues/706.
/// </remarks>
public class SiblingHeadingInvariantTests
{
    /// <summary>
    /// INVARIANT: within one parent heading, no two headings of the same level have the same text.
    /// Plans render through the production CLI pipeline, so provider sections are included.
    /// </summary>
    [Test]
    public void Invariant_NoDuplicateSiblingHeadings_AllPlans()
    {
        var violations = new List<string>();

        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (_, markdown, _) = AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, mappingPath);
            violations.AddRange(FindDuplicateSiblingHeadings(markdown)
                .Select(duplicate => $"  {planName}:{duplicate}"));
        }

        violations.Should().BeEmpty(
            "MD024 (siblings_only) violation - duplicate sibling headings:\n" + string.Join("\n", violations));
    }

    /// <summary>
    /// Two sibling resources in one module that share a large attribute and a provider section, and
    /// <c>count</c>/<c>for_each</c> instances and resource types that share a name, get distinct headings.
    /// </summary>
    [Test]
    public void Render_SiblingResourcesWithSameSections_HeadingsCarryModuleRelativeAddress()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText("TestData/sibling-resource-headings-plan.json"));
        var (_, markdown, _) = AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, mappingPath: null);

        FindDuplicateSiblingHeadings(markdown).Should().BeEmpty();
        markdown.Should().Contain("#### Security Rules — `azurerm_network_security_group.app_nsg[0]`");
        markdown.Should().Contain("#### Security Rules — `azurerm_network_security_group.app_nsg[1]`");
        markdown.Should().Contain("#### Members — `azuredevops_group.platform`");
        markdown.Should().Contain("#### Members — `azuredevops_team.platform`");
        markdown.Should().Contain("#### Body — `azapi_resource.complex_app[\"blue\"]`");
        markdown.Should().Contain("#### Body — `azapi_resource.complex_app[\"green\"]`");
        markdown.Should().Contain("##### **corsRules:** — `azapi_resource.storage_account[\"a\"]`");
        markdown.Should().Contain("##### **corsRules:** — `azapi_resource.storage_account[\"b\"]`");
        markdown.Should().Contain("###### `siteConfig.appSettings` Array — `azapi_resource.complex_app[\"blue\"]`");
        markdown.Should().Contain("###### `siteConfig.appSettings` Array — `azapi_resource.complex_app[\"green\"]`");
    }

    /// <summary>
    /// Headings of resources in a module carry the module-relative address: the module prefix is
    /// already in the module's H3 heading, so it is stripped from the per-resource headings below it.
    /// </summary>
    [Test]
    public void Render_SiblingResourcesInModule_HeadingsStripModulePrefix()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText("TestData/sibling-resource-headings-plan.json"));
        var (_, markdown, _) = AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, mappingPath: null);

        var moduleSection = markdown[markdown.IndexOf("Module: `module.network`", StringComparison.Ordinal)..];
        moduleSection.Should().Contain("#### Security Rules — `azurerm_network_security_group.app_nsg[0]`");
        moduleSection.Should().Contain("#### Security Rules — `azurerm_network_security_group.app_nsg[1]`");
        moduleSection.Should().NotContain("— `module.network.");
    }

    /// <summary>
    /// Returns every heading whose text repeats an earlier heading of the same level under the same parent,
    /// as <c>line: text</c>. Headings inside fenced code blocks are ignored, as markdownlint does.
    /// </summary>
    /// <param name="markdown">The rendered report.</param>
    /// <returns>The duplicate headings.</returns>
    internal static IReadOnlyList<string> FindDuplicateSiblingHeadings(string markdown)
    {
        var duplicates = new List<string>();
        var siblingsByLevel = new Dictionary<int, HashSet<string>>();
        var inFence = false;
        var lines = markdown.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) || line.TrimStart().StartsWith("~~~", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            var level = line.TakeWhile(c => c == '#').Count();
            if (inFence || level is < 1 or > 6 || line.Length <= level || line[level] != ' ')
            {
                continue;
            }

            // A heading starts a new scope for every deeper level.
            foreach (var deeper in siblingsByLevel.Keys.Where(key => key > level).ToList())
            {
                siblingsByLevel.Remove(deeper);
            }

            var text = line[(level + 1)..].Trim();
            if (!siblingsByLevel.TryGetValue(level, out var siblings))
            {
                siblings = [];
                siblingsByLevel[level] = siblings;
            }

            if (!siblings.Add(text))
            {
                duplicates.Add($"{i + 1}: {line}");
            }
        }

        return duplicates;
    }
}
