using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Tests how <c>--format</c>, <c>--output</c> and <c>--html-output</c> become output jobs, and that rejected
/// combinations fail while parsing, before any input is read.
/// Related feature: docs/features/171-html-output/specification.md (§2.3, R7 and Q1).
/// </summary>
public class OutputJobTests
{
    private const string Plan = "plan.json";

    [Test]
    public void Parse_NoOutputOptions_WritesMarkdownToStdout()
    {
        CliParser.Parse([Plan]).OutputJobs.Should().Equal(new OutputJob(OutputFormat.Markdown, null));
    }

    [Test]
    public void Parse_FormatMarkdown_IsTheDefault()
    {
        CliParser.Parse([Plan, "--format", "Markdown", "-o", "c.md"]).OutputJobs
            .Should().Equal(new OutputJob(OutputFormat.Markdown, "c.md"));
    }

    [Test]
    public void Parse_FormatHtml_WritesHtmlToTheOutputFileOrStdout()
    {
        CliParser.Parse([Plan, "--format", "html", "-o", "r.html"]).OutputJobs
            .Should().Equal(new OutputJob(OutputFormat.Html, "r.html"));
        CliParser.Parse([Plan, "--format", "HTML"]).OutputJobs
            .Should().Equal(new OutputJob(OutputFormat.Html, null));
    }

    [Test]
    public void Parse_HtmlOutput_AddsAnHtmlJobAfterTheMarkdownJob()
    {
        CliParser.Parse([Plan, "-o", "c.md", "--html-output", "r.html"]).OutputJobs
            .Should().Equal(new OutputJob(OutputFormat.Markdown, "c.md"), new OutputJob(OutputFormat.Html, "r.html"));
        CliParser.Parse([Plan, "--html-output", "r.html"]).OutputJobs
            .Should().Equal(new OutputJob(OutputFormat.Markdown, null), new OutputJob(OutputFormat.Html, "r.html"));
    }

    [Test]
    public void Parse_HtmlOutputWithMarkdownOnlyOptions_AppliesThemToMarkdown()
    {
        var options = CliParser.Parse([Plan, "-o", "c.md", "--html-output", "r.html", "--render-target", "github", "--template", "summary"]);

        options.OutputJobs.Should().HaveCount(2);
        options.TemplatePath.Should().Be("summary");
    }

    [Test]
    public void Parse_ShowSensitiveWithMarkdownOnly_IsAllowed()
    {
        CliParser.Parse([Plan, "--show-sensitive", "-o", "c.md"]).ShowSensitive.Should().BeTrue();
    }

    [Test]
    [Arguments("--format", "--format requires a value")]
    [Arguments("--html-output", "--html-output requires a file path")]
    public void Parse_OptionWithoutValue_Throws(string option, string message)
    {
        var parse = () => CliParser.Parse([Plan, option]);

        parse.Should().Throw<CliParseException>().WithMessage($"{message}*");
    }

    [Test]
    [Arguments("-o", "--output requires a file path")]
    [Arguments("--html-output", "--html-output requires a file path")]
    public void Parse_EmptyPath_Throws(string option, string message)
    {
        var parse = () => CliParser.Parse([Plan, option, ""]);

        parse.Should().Throw<CliParseException>().WithMessage($"{message}*");
    }

    [Test]
    public void Parse_PathWithNulCharacter_ThrowsParseError()
    {
        var parse = () => CliParser.Parse([Plan, "-o", "a\0.md"]);

        parse.Should().Throw<CliParseException>().WithMessage("'a\0.md' is not a valid file path.");
    }

    [Test]
    public void Parse_HtmlOutputTwice_Throws()
    {
        var parse = () => CliParser.Parse([Plan, "--html-output", "a.html", "--html-output", "b.html"]);

        parse.Should().Throw<CliParseException>().WithMessage("--html-output can be given only once*");
    }

    [Test]
    public void Parse_UnknownFormat_ThrowsListingTheFormats()
    {
        var parse = () => CliParser.Parse([Plan, "--format", "pdf"]);

        parse.Should().Throw<CliParseException>().WithMessage("--format must be 'markdown' or 'html'.");
    }

    [Test]
    [Arguments(new[] { "--format", "html", "-o", "a.html", "--html-output", "b.html" }, "--html-output cannot be combined with --format html*")]
    [Arguments(new[] { "--format", "html", "--render-target", "github" }, "--render-target applies to markdown output only*")]
    [Arguments(new[] { "--format", "html", "--template", "summary" }, "--template applies to markdown output only*")]
    [Arguments(new[] { "--format", "html", "--show-sensitive" }, "--show-sensitive cannot be combined with HTML output*")]
    [Arguments(new[] { "--html-output", "r.html", "--show-sensitive" }, "--show-sensitive cannot be combined with HTML output*")]
    [Arguments(new[] { "-o", "same.out", "--html-output", "./same.out" }, "The markdown and HTML outputs cannot be the same file*")]
    [Arguments(new[] { "-o", "plan.json" }, "The output file 'plan.json' is the input file*")]
    [Arguments(new[] { "--html-output", "./plan.json" }, "The output file './plan.json' is the input file*")]
    [Arguments(new[] { "--format", "html", "-o", "plan.json" }, "The output file 'plan.json' is the input file*")]
    public void Parse_RejectedCombination_Throws(string[] arguments, string message)
    {
        var parse = () => CliParser.Parse([Plan, .. arguments]);

        parse.Should().Throw<CliParseException>().WithMessage(message);
    }
}
