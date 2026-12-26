using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

public class HelpTextProviderTests
{
    [Test]
    public void GetHelpText_IncludesPrincipalMappingOption()
    {
        var help = HelpTextProvider.GetHelpText();
        help.Should().Contain("-p, --principal-mapping <file>");
        help.Should().Contain("Map principal IDs to names using a JSON file.");
    }

    [Test]
    public void GetHelpText_IncludesReportTitleOption()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("--report-title <title>")
            .And.Contain("Override the report title");
    }

    [Test]
    public void GetHelpText_DescribesGenericNameOverrideAndOptInOutputFiltering()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("--summary-name-attributes <path1,path2,...>")
            .And.Contain("Replace the generic resource name candidate order")
            .And.Contain("--hide-unchanged-outputs")
            .And.Contain("Opt in to hide outputs");
    }

    [Test]
    public void GetHelpText_ListsDriftIgnoreOptions()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("--drift-ignore <rule>")
            .And.Contain("<resource type>.<attribute path>")
            .And.Contain("azuredevops_git_repository.size")
            .And.Contain("--drift-ignore-file <file>")
            .And.Contain("Read drift ignore rules from a JSON file");
    }

    [Test]
    public void GetHelpText_ListsHtmlOutputOptions()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("--format <markdown|html>")
            .And.Contain("--html-output <file>")
            .And.Contain("tfplan2md plan.json --output plan.md --html-output plan.html");
    }

    [Test]
    public void GetHelpText_AlignsOptionDescriptions()
    {
        var help = HelpTextProvider.GetHelpText();
        var optionLines = help.Split('\n')
            .Where(l => l.StartsWith("  -", StringComparison.Ordinal))
            .ToList();

        optionLines.Should().NotBeEmpty();
        const int expectedDescriptionIndex = 52; // 2 spaces indent + OptionPadding (50)

        foreach (var line in optionLines)
        {
            line.Should().NotContain("\t");
            line.Length.Should().BeGreaterThan(expectedDescriptionIndex);
            line[expectedDescriptionIndex].Should().NotBe(' ');
            line[expectedDescriptionIndex - 1].Should().Be(' ');
        }
    }

    [Test]
    public void GetHelpText_IncludesBuiltInTemplatesSection()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("Built-in templates:")
            .And.Contain("default")
            .And.Contain("summary");
    }

    [Test]
    public void GetHelpText_IncludesRenderTargetOption()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("--render-target <github|azuredevops|bitbucket>")
            .And.Contain("Target platform for rendering");
    }

    [Test]
    public void GetHelpText_IncludesBitbucketRenderTarget()
    {
        var help = HelpTextProvider.GetHelpText();

        help.Should().Contain("bitbucket");
    }

    /// <summary>
    /// TC-02: Help text includes --debug flag documentation.
    /// </summary>
    [Test]
    public void GetHelpText_IncludesDebugFlag()
    {
        // Arrange & Act
        var help = HelpTextProvider.GetHelpText();

        // Assert
        help.Should().Contain("--debug")
            .And.Contain("diagnostic information");
    }

    /// <summary>
    /// TC-10: Help text includes the --ignore-azure-id-case-changes option with a description that mentions casing.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </summary>
    [Test]
    public void GetHelpText_IncludesIgnoreAzureIdCaseChangesOption()
    {
        // Arrange & Act
        var help = HelpTextProvider.GetHelpText();

        // Assert
        help.Should().Contain("--ignore-azure-id-case-changes",
            "the flag should appear in the help text");
        help.Should().Contain("casing",
            "the description should reference casing");
    }
}
