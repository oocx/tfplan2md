using AwesomeAssertions;
using Oocx.TfPlan2Md.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

public class ReportModelBuilderCodeAnalysisTests
{
    private readonly TerraformPlanParser _parser = new();

    [Test]
    public void Build_WithFindingsOnlyResource_AddsResourceToChanges()
    {
        // Arrange
        var plan = _parser.Parse(File.ReadAllText("TestData/minimal-plan.json"));
        var finding = CreateFinding("aws_s3_bucket.example", securitySeverity: 9.1);
        var codeAnalysisInput = new CodeAnalysisInput
        {
            Model = new CodeAnalysisModel
            {
                Tools = [],
                Findings = [finding]
            },
            Warnings = [],
            MinimumLevel = null,
            FailOnLevel = null
        };

        var builder = new ReportModelBuilder(services: new ReportModelBuilderServices(CodeAnalysisInput: codeAnalysisInput));

        // Act
        var model = builder.Build(plan);

        // Assert
        model.Changes.Should().Contain(change => change.Address == "aws_s3_bucket.example");
        var injected = model.Changes.First(change => change.Address == "aws_s3_bucket.example");
        injected.CodeAnalysisFindings.Should().HaveCount(1);
    }

    [Test]
    public void Build_EffectiveMinimumLevel_IncludesFailOnFindings()
    {
        // Arrange
        var plan = _parser.Parse(File.ReadAllText("TestData/minimal-plan.json"));
        var highFinding = CreateFinding("null_resource.test", securitySeverity: 7.4);
        var lowFinding = CreateFinding("null_resource.test", securitySeverity: 1.2);

        var codeAnalysisInput = new CodeAnalysisInput
        {
            Model = new CodeAnalysisModel
            {
                Tools = [],
                Findings = [highFinding, lowFinding]
            },
            Warnings = [],
            MinimumLevel = CodeAnalysisSeverity.High,
            FailOnLevel = CodeAnalysisSeverity.Low
        };

        var builder = new ReportModelBuilder(services: new ReportModelBuilderServices(CodeAnalysisInput: codeAnalysisInput));

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(change => change.Address == "null_resource.test");
        resource.CodeAnalysisFindings.Should().HaveCount(2);
    }

    [Test]
    public void Build_CurrentAndDeposedWithSarif_PrefersCurrentAndLabelsDeposed()
    {
        var plan = _parser.Parse(BuildLiveAndDeposedPlanJson(liveFirst: true));
        var builder = BuildWithFinding("aws_instance.web");

        var model = builder.Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Changes.Should().HaveCount(2);
        var live = model.Changes.Single(change => change.Action == TerraformActions.NoOp);
        var deposed = model.Changes.Single(change => change.Action == TerraformActions.Delete);
        live.CodeAnalysisFindings.Should().ContainSingle();
        deposed.CodeAnalysisFindings.Should().BeEmpty();

        live.SummaryHtml.Should().NotContain("deposed");
        deposed.SummaryHtml.Should().Contain("(deposed <code>1a2b3c4d</code>)");
        SiblingHeadingInvariantTests.FindDuplicateSiblingHeadings(markdown).Should().BeEmpty();
    }

    [Test]
    public void Build_DeposedBeforeCurrentWithSarif_PrefersCurrentAndLabelsDeposed()
    {
        var plan = _parser.Parse(BuildLiveAndDeposedPlanJson(liveFirst: false));
        var builder = BuildWithFinding("aws_instance.web");

        var model = builder.Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Changes.Should().HaveCount(2);
        var live = model.Changes.Single(change => change.Action == TerraformActions.NoOp);
        var deposed = model.Changes.Single(change => change.Action == TerraformActions.Delete);
        live.CodeAnalysisFindings.Should().ContainSingle();
        deposed.CodeAnalysisFindings.Should().BeEmpty();

        deposed.SummaryHtml.Should().Contain("(deposed <code>1a2b3c4d</code>)");
        SiblingHeadingInvariantTests.FindDuplicateSiblingHeadings(markdown).Should().BeEmpty();
    }

    [Test]
    public void Build_MultipleDeposedObjectsOnlyWithSarif_LabelsEachDeposedKeyAndAvoidsDuplicateHeadings()
    {
        const string planJson = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "aws_instance.web",
                  "mode": "managed",
                  "type": "aws_instance",
                  "name": "web",
                  "deposed": "1a2b3c4d",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["delete"],
                    "before": { "id": "i-old-1", "user_data": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" },
                    "after": null,
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                },
                {
                  "address": "aws_instance.web",
                  "mode": "managed",
                  "type": "aws_instance",
                  "name": "web",
                  "deposed": "9f8e7d6c",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["delete"],
                    "before": { "id": "i-old-2", "user_data": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" },
                    "after": null,
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """;

        var plan = _parser.Parse(planJson);
        var builder = BuildWithFinding("aws_instance.web");

        var model = builder.Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Changes.Should().HaveCount(2);
        model.Changes.Sum(change => change.CodeAnalysisFindings.Count).Should().Be(1);
        markdown.Should().Contain("(deposed <code>1a2b3c4d</code>)")
            .And.Contain("(deposed <code>9f8e7d6c</code>)")
            .And.Contain("(deposed 1a2b3c4d)")
            .And.Contain("(deposed 9f8e7d6c)");
        SiblingHeadingInvariantTests.FindDuplicateSiblingHeadings(markdown).Should().BeEmpty();
    }

    [Test]
    public void Render_LiveAndDeposedWithLargeValues_AvoidsDuplicateSiblingHeadings()
    {
        var plan = _parser.Parse(BuildLiveAndDeposedPlanJson(liveFirst: true, includeLargeValues: true));
        var model = new ReportModelBuilder().Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Changes.Should().HaveCount(2);
        markdown.Should().Contain("(deposed <code>1a2b3c4d</code>)")
            .And.Contain("(deposed 1a2b3c4d)");
        SiblingHeadingInvariantTests.FindDuplicateSiblingHeadings(markdown).Should().BeEmpty();
    }

    private static ReportModelBuilder BuildWithFinding(string address)
    {
        var finding = CreateFinding(address, securitySeverity: 9.1);
        var codeAnalysisInput = new CodeAnalysisInput
        {
            Model = new CodeAnalysisModel
            {
                Tools = [],
                Findings = [finding]
            },
            Warnings = [],
            MinimumLevel = null,
            FailOnLevel = null
        };

        return new ReportModelBuilder(services: new ReportModelBuilderServices(CodeAnalysisInput: codeAnalysisInput));
    }

    private static string BuildLiveAndDeposedPlanJson(bool liveFirst, bool includeLargeValues = false)
    {
        var largeAttr = includeLargeValues
            ? ", \"user_data\": \"zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz\""
            : string.Empty;
        var liveActions = includeLargeValues ? "[\"create\"]" : "[\"no-op\"]";
        var liveBefore = includeLargeValues ? "null" : $$"""{ "id": "i-live"{{largeAttr}} }""";
        var liveEntry = $$"""
            {
              "address": "aws_instance.web",
              "module_address": null,
              "mode": "managed",
              "type": "aws_instance",
              "name": "web",
              "provider_name": "registry.terraform.io/hashicorp/aws",
              "change": {
                "actions": {{liveActions}},
                "before": {{liveBefore}},
                "after": { "id": "i-live"{{largeAttr}} },
                "after_unknown": {},
                "before_sensitive": false,
                "after_sensitive": false
              }
            }
            """;
        var deposedEntry = $$"""
            {
              "address": "aws_instance.web",
              "module_address": null,
              "mode": "managed",
              "type": "aws_instance",
              "name": "web",
              "deposed": "1a2b3c4d",
              "provider_name": "registry.terraform.io/hashicorp/aws",
              "change": {
                "actions": ["delete"],
                "before": { "id": "i-old-deposed"{{largeAttr}} },
                "after": null,
                "after_unknown": {},
                "before_sensitive": false,
                "after_sensitive": false
              }
            }
            """;
        var ordered = liveFirst ? $"{liveEntry},\n{deposedEntry}" : $"{deposedEntry},\n{liveEntry}";
        return $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {{ordered}}
              ]
            }
            """;
    }

    private static CodeAnalysisFinding CreateFinding(string address, double? securitySeverity = null)
    {
        return new CodeAnalysisFinding
        {
            Message = "Finding message",
            SecuritySeverity = securitySeverity,
            Locations =
            [
                new CodeAnalysisLocation { FullyQualifiedName = address }
            ]
        };
    }
}
