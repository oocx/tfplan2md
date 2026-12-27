using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

public class CliParserTests
{
    private const string PlanJson = "plan.json";
    private const string OutputMd = "output.md";
    private const string OutputFlag = "--output";
    private const string CustomSbn = "custom.sbn";
    private const string TemplateFlag = "--template";
    private const string ReportTitleFlag = "--report-title";
    private const string PrincipalsJson = "principals.json";
    private const string PrincipalMappingFlag = "--principal-mapping";

    [Test]
    public void Parse_DriftOptionOmittedOrValidValue_SetsExpectedDisplayMode()
    {
        var omitted = CliParser.Parse([PlanJson]);
        var all = CliParser.Parse(["--drift", "ALL", PlanJson]);
        var relevant = CliParser.Parse(["--drift", "relevant", PlanJson]);
        var none = CliParser.Parse(["--drift", "NoNe", PlanJson]);

        omitted.InputFile.Should().Be(PlanJson);
        omitted.DriftDisplayMode.Should().Be(DriftDisplayMode.All);
        all.InputFile.Should().Be(PlanJson);
        all.DriftDisplayMode.Should().Be(DriftDisplayMode.All);
        relevant.InputFile.Should().Be(PlanJson);
        relevant.DriftDisplayMode.Should().Be(DriftDisplayMode.Relevant);
        none.InputFile.Should().Be(PlanJson);
        none.DriftDisplayMode.Should().Be(DriftDisplayMode.None);
    }

    [Test]
    public void Parse_DriftOptionInvalidOrMissingValue_ThrowsErrorListingAcceptedValues()
    {
        var invalid = () => CliParser.Parse(["--drift", "unexpected", PlanJson]);
        var missing = () => CliParser.Parse(["--drift"]);

        invalid.Should().Throw<CliParseException>().Which.Message.Should().ContainAll("all", "relevant", "none");
        missing.Should().Throw<CliParseException>().Which.Message.Should().ContainAll("all", "relevant", "none");
    }
    [Test]
    public void Parse_DriftIgnoreRepeated_CollectsAllRules()
    {
        var options = CliParser.Parse([
            "--drift-ignore", "azuredevops_git_repository.size",
            "--drift-ignore", "*.etag",
            "--drift-ignore-file", "a.json",
            "--drift-ignore-file", "b.json",
            PlanJson]);

        options.DriftIgnoreRules.Should().Equal("azuredevops_git_repository.size", "*.etag");
        options.DriftIgnoreFiles.Should().Equal("a.json", "b.json");
        options.InputFile.Should().Be(PlanJson);
    }

    [Test]
    public void Parse_InvalidDriftIgnoreRule_ThrowsWithRuleAndExpectedForm()
    {
        var parse = () => CliParser.Parse(["--drift-ignore", "azuredevops_git_repository", PlanJson]);

        parse.Should().Throw<CliParseException>().Which.Message.Should().Be(
            "Invalid --drift-ignore rule 'azuredevops_git_repository': expected <resource type>.<attribute path>, for example azuredevops_git_repository.size");
    }

    [Test]
    public void Parse_DriftIgnoreOptionsWithoutValue_Throw()
    {
        var rule = () => CliParser.Parse(["--drift-ignore"]);
        var file = () => CliParser.Parse(["--drift-ignore-file"]);

        rule.Should().Throw<CliParseException>().WithMessage("--drift-ignore requires a rule argument.");
        file.Should().Throw<CliParseException>().WithMessage("--drift-ignore-file requires a file path argument.");
    }

    [Test]
    public void Parse_NoDriftIgnoreOptions_HasNoRulesOrFiles()
    {
        var options = CliParser.Parse([PlanJson]);

        options.DriftIgnoreRules.Should().BeEmpty();
        options.DriftIgnoreFiles.Should().BeEmpty();
    }

    [Test]
    public void Parse_NoArgs_ReturnsDefaultOptions()
    {
        // Act
        var options = CliParser.Parse(Array.Empty<string>());

        // Assert (grouped by BeNull and BeFalse)

        options.InputFile.Should().BeNull();
        options.OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, null));
        options.TemplatePath.Should().BeNull();
        options.ReportTitle.Should().BeNull();
        options.PrincipalMappingFile.Should().BeNull();
        options.CodeAnalysisResultsPatterns.Should().BeEmpty();
        options.CodeAnalysisMinimumLevel.Should().BeNull();
        options.FailOnStaticCodeAnalysisErrorsLevel.Should().BeNull();

        options.ShowSensitive.Should().BeFalse();
        options.ShowUnchangedValues.Should().BeFalse();
        options.SummaryNameAttributes.Should().BeEmpty();
        options.HideUnchangedOutputs.Should().BeFalse();
        options.ShowHelp.Should().BeFalse();
        options.ShowVersion.Should().BeFalse();
        options.HideMetadata.Should().BeFalse();
        options.IgnoreAzureIdCaseChanges.Should().BeTrue();
    }

    [Test]
    public void Parse_SummaryNameAttributes_TrimsEntriesAndPreservesOrder()
    {
        var options = CliParser.Parse([
            "--summary-name-attributes",
            " body.title , body.properties.title ",
            PlanJson]);

        options.SummaryNameAttributes.Should().BeEquivalentTo(
            ["body.title", "body.properties.title"],
            assertionOptions => assertionOptions.WithStrictOrdering());
        options.InputFile.Should().Be(PlanJson);
    }

    [Test]
    public void Parse_SummaryNameAttributes_MissingOrEmptyEntries_ThrowsOptionSpecificError()
    {
        var invalidArguments = new[]
        {
            new[] { "--summary-name-attributes" },
            new[] { "--summary-name-attributes", string.Empty },
            new[] { "--summary-name-attributes", "   " },
            new[] { "--summary-name-attributes", ",name" },
            new[] { "--summary-name-attributes", "name," },
            new[] { "--summary-name-attributes", "name,,display_name" }
        };

        foreach (var arguments in invalidArguments)
        {
            var act = () => CliParser.Parse(arguments);

            act.Should().Throw<CliParseException>()
                .Which.Message.Should().Contain("--summary-name-attributes");
        }
    }

    [Test]
    public void Parse_SummaryNameAttributes_NonexistentPathsAreAccepted()
    {
        var options = CliParser.Parse(["--summary-name-attributes", "missing.path,name", PlanJson]);

        options.SummaryNameAttributes.Should().BeEquivalentTo(
            ["missing.path", "name"],
            assertionOptions => assertionOptions.WithStrictOrdering());
    }

    /// <summary>
    /// Verifies that <c>--no-resolve-guids</c> turns identity resolution off and that resolution is on by default.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md.
    /// </summary>
    [Test]
    public void Parse_NoResolveGuids_SetsOption()
    {
        CliParser.Parse([PlanJson]).NoResolveGuids.Should().BeFalse();
        CliParser.Parse(["--no-resolve-guids", PlanJson]).NoResolveGuids.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that <c>--unresolved-guids</c> takes the output file path.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md.
    /// </summary>
    [Test]
    public void Parse_UnresolvedGuidsWithFile_SetsPath()
    {
        CliParser.Parse([PlanJson]).UnresolvedGuidsFile.Should().BeNull();
        CliParser.Parse(["--unresolved-guids", "unresolved.json", PlanJson]).UnresolvedGuidsFile.Should().Be("unresolved.json");
    }

    /// <summary>
    /// Verifies that <c>--unresolved-guids</c> without a value is rejected.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md.
    /// </summary>
    [Test]
    public void Parse_UnresolvedGuidsWithoutValue_Throws()
    {
        var parse = () => CliParser.Parse(["--unresolved-guids"]);

        parse.Should().Throw<CliParseException>().Which.Message.Should().Contain("--unresolved-guids");
    }

    [Test]
    public void Parse_HideUnchangedOutputsFlag_SetsOption()
    {
        var options = CliParser.Parse(["--hide-unchanged-outputs"]);

        options.HideUnchangedOutputs.Should().BeTrue();
    }

    /// <summary>
    /// TC-08: --ignore-azure-id-case-changes flag sets IgnoreAzureIdCaseChanges to true.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </summary>
    [Test]
    public void Parse_IgnoreAzureIdCaseChangesFlag_SetsIgnoreAzureIdCaseChangesTrue()
    {
        // Arrange
        var args = new[] { "--ignore-azure-id-case-changes" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.IgnoreAzureIdCaseChanges.Should().BeTrue();
    }

    [Test]
    public void Parse_InputFileArg_SetsInputFile()
    {
        // Arrange
        var args = new[] { PlanJson };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.InputFile.Should().Be("plan.json");
    }

    [Test]
    public void Parse_OutputFlag_SetsOutputFile()
    {
        // Arrange
        var args = new[] { OutputFlag, OutputMd };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, "output.md"));
    }

    [Test]
    public void Parse_ShortOutputFlag_SetsOutputFile()
    {
        // Arrange
        var args = new[] { "-o", OutputMd };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, "output.md"));
    }

    [Test]
    public void Parse_TemplateFlag_SetsTemplatePath()
    {
        // Arrange
        var args = new[] { TemplateFlag, CustomSbn };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.TemplatePath.Should().Be("custom.sbn");
    }

    [Test]
    public void Parse_ShortTemplateFlag_SetsTemplatePath()
    {
        // Arrange
        var args = new[] { "-t", CustomSbn };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.TemplatePath.Should().Be("custom.sbn");
    }

    [Test]
    public void Parse_ReportTitleFlag_SetsReportTitle()
    {
        // Arrange
        var args = new[] { ReportTitleFlag, "Custom Title" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ReportTitle.Should().Be("Custom Title");
    }

    [Test]
    public void Parse_ReportTitleEmpty_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { ReportTitleFlag, string.Empty };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("cannot be empty");
    }

    [Test]
    public void Parse_ReportTitleWithNewlines_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { ReportTitleFlag, "Line 1\nLine 2" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("cannot contain newlines");
    }

    [Test]
    public void Parse_ReportTitleWithoutValue_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { ReportTitleFlag };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("requires a value");
    }

    [Test]
    public void Parse_ShowSensitiveFlag_SetsShowSensitive()
    {
        // Arrange
        var args = new[] { "--show-sensitive" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowSensitive.Should().BeTrue();
    }

    [Test]
    public void Parse_ShowUnchangedValuesFlag_SetsShowUnchangedValues()
    {
        // Arrange
        var args = new[] { "--show-unchanged-values" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowUnchangedValues.Should().BeTrue();
    }

    [Test]
    public void Parse_HideMetadataFlag_SetsHideMetadata()
    {
        // Arrange
        var args = new[] { "--hide-metadata" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.HideMetadata.Should().BeTrue();
    }

    [Test]
    public void Parse_HelpFlag_SetsShowHelp()
    {
        // Arrange
        var args = new[] { "--help" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowHelp.Should().BeTrue();
    }

    [Test]
    public void Parse_ShortHelpFlag_SetsShowHelp()
    {
        // Arrange
        var args = new[] { "-h" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowHelp.Should().BeTrue();
    }

    [Test]
    public void Parse_VersionFlag_SetsShowVersion()
    {
        // Arrange
        var args = new[] { "--version" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowVersion.Should().BeTrue();
    }

    [Test]
    public void Parse_ShortVersionFlag_SetsShowVersion()
    {
        // Arrange
        var args = new[] { "-v" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.ShowVersion.Should().BeTrue();
    }

    [Test]
    public void Parse_AllOptions_ParsesCorrectly()
    {
        // Arrange
        var args = new[]
        {
            "plan.json",
            "--output", "output.md",
            "--template", "custom.sbn",
            "--show-sensitive",
            "--show-unchanged-values"
        };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.InputFile.Should().Be("plan.json");
        options.OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, "output.md"));
        options.TemplatePath.Should().Be("custom.sbn");
        options.ShowSensitive.Should().BeTrue();
        options.ShowUnchangedValues.Should().BeTrue();
    }

    [Test]
    public void Parse_UnknownOption_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "--unknown-option" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>();
    }

    [Test]
    public void Parse_OutputWithoutValue_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "--output" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>();
    }

    [Test]
    public void Parse_TemplateWithoutValue_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "--template" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>();
    }

    [Test]
    public void Parse_PrincipalMappingFlag_SetsPrincipalMappingFile()
    {
        // Arrange
        var args = new[] { PrincipalMappingFlag, PrincipalsJson };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.PrincipalMappingFile.Should().Be("principals.json");
    }

    [Test]
    public void Parse_PrincipalMappingShortFlag_SetsPrincipalMappingFile()
    {
        // Arrange
        var args = new[] { "-p", "principals.json" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.PrincipalMappingFile.Should().Be("principals.json");
    }

    [Test]
    public void Parse_PrincipalsAlias_SetsPrincipalMappingFile()
    {
        // Arrange
        var args = new[] { "--principals", "principals.json" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.PrincipalMappingFile.Should().Be("principals.json");
    }

    [Test]
    public void Parse_RenderTargetGitHub_SetsOption()
    {
        // Arrange
        var args = new[] { "plan.json", "--render-target", "github" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.RenderTarget.Should().Be(RenderTarget.GitHub);
    }

    [Test]
    public void Parse_RenderTargetBitbucket_SetsOption()
    {
        // Arrange
        var args = new[] { "plan.json", "--render-target", "bitbucket" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.RenderTarget.Should().Be(RenderTarget.Bitbucket);
    }

    [Test]
    public void Parse_RenderTargetDefault_IsAzureDevOps()
    {
        // Arrange
        var args = Array.Empty<string>();

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.RenderTarget.Should().Be(RenderTarget.AzureDevOps);
    }

    [Test]
    public void Parse_RenderTarget_IsCaseInsensitive()
    {
        // Arrange
        var args = new[] { "--render-target", "AZUREDEVOPS" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.RenderTarget.Should().Be(RenderTarget.AzureDevOps);
    }

    [Test]
    public void Parse_LargeValueFormat_ThrowsError()
    {
        // Arrange
        var args = new[] { "plan.json", "--large-value-format", "simple-diff" };

        // Act & Assert
        var act = () => CliParser.Parse(args);
        act.Should().Throw<CliParseException>()
            .WithMessage("*--large-value-format*deprecated*--render-target*");
    }

    /// <summary>
    /// TC-01: --debug flag in various positions is parsed correctly.
    /// </summary>
    [Test]
    public void Parse_DebugFlagBeforeInput_SetsDebugTrue()
    {
        // Arrange
        var args = new[] { "--debug", "plan.json" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.Debug.Should().BeTrue();
        options.InputFile.Should().Be("plan.json");
    }

    /// <summary>
    /// TC-01: --debug flag after input is parsed correctly.
    /// </summary>
    [Test]
    public void Parse_DebugFlagAfterInput_SetsDebugTrue()
    {
        // Arrange
        var args = new[] { "plan.json", "--debug" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.Debug.Should().BeTrue();
        options.InputFile.Should().Be("plan.json");
    }

    /// <summary>
    /// TC-01: Default (no --debug flag) sets Debug to false.
    /// </summary>
    [Test]
    public void Parse_NoDebugFlag_SetsDebugFalse()
    {
        // Arrange
        var args = new[] { "plan.json" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.Debug.Should().BeFalse();
    }

    /// <summary>
    /// Test --debug with multiple other flags.
    /// </summary>
    [Test]
    public void Parse_DebugWithMultipleFlags_ParsesAll()
    {
        // Arrange
        var args = new[]
        {
            "plan.json",
            "--debug",
            "--output", "output.md",
            "--show-sensitive"
        };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.Debug.Should().BeTrue();
        options.InputFile.Should().Be("plan.json");
        options.OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, "output.md"));
        options.ShowSensitive.Should().BeTrue();
    }

    /// <summary>
    /// Bug 3: Multiple positional arguments should throw CliParseException.
    /// </summary>
    [Test]
    public void Parse_MultiplePositionalArguments_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "file1.json", "file2.json" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("Unexpected argument");
    }

    [Test]
    public void Parse_NoArgs_DetailsDefaultsToAuto()
    {
        // Act
        var options = CliParser.Parse(Array.Empty<string>());

        // Assert
        options.DetailsDisplayMode.Should().Be(DetailsDisplayMode.Auto);
    }

    [Test]
    public void Parse_DetailsOpen_SetsDetailsDisplayModeOpen()
    {
        // Arrange
        var args = new[] { "--details", "open" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.DetailsDisplayMode.Should().Be(DetailsDisplayMode.Open);
    }

    [Test]
    public void Parse_DetailsClosed_SetsDetailsDisplayModeClosed()
    {
        // Arrange
        var args = new[] { "--details", "closed" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.DetailsDisplayMode.Should().Be(DetailsDisplayMode.Closed);
    }

    [Test]
    public void Parse_DetailsAuto_SetsDetailsDisplayModeAuto()
    {
        // Arrange
        var args = new[] { "--details", "auto" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.DetailsDisplayMode.Should().Be(DetailsDisplayMode.Auto);
    }

    [Test]
    public void Parse_DetailsCaseInsensitive_ParsesCorrectly()
    {
        // Arrange
        var args = new[] { "--details", "OPEN" };

        // Act
        var options = CliParser.Parse(args);

        // Assert
        options.DetailsDisplayMode.Should().Be(DetailsDisplayMode.Open);
    }

    [Test]
    public void Parse_DetailsMissingValue_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "--details" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("--details requires a value");
    }

    [Test]
    public void Parse_DetailsInvalidValue_ThrowsCliParseException()
    {
        // Arrange
        var args = new[] { "--details", "invalid" };

        // Act
        var act = () => CliParser.Parse(args);

        // Assert
        act.Should().Throw<CliParseException>().Which.Message.Should().Contain("--details must be");
    }
}
