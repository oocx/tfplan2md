using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
using Oocx.TfPlan2Md.Reporting.Masking;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Compares the regular expressions that are compiled at build time with the run-time ones the application used up to
/// 1.54.1. The old patterns and options are kept here as the reference. The published application runs without
/// cultures, so the reference always uses <see cref="RegexOptions.CultureInvariant"/>.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Fixed patterns in code).
/// </summary>
public class GeneratedRegexReferenceTests
{
    internal const RegexOptions Explicit = RegexOptions.ExplicitCapture;
    internal const RegexOptions Html = RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;
    private const string Application = "Oocx.TfPlan2Md.";

    /// <summary>The texts that all comparisons use.</summary>
    private static readonly Lazy<IReadOnlyList<string>> Corpus = new(CreateCorpus);

    /// <summary>Every converted pattern finds the same matches and groups as before.</summary>
    [Test]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "BlankLineInTableRegex", @"(?<=^[ \t]*\|[^\n]*)\n\s*\n(?=[ \t]*\|)", RegexOptions.Multiline)]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "IndentedTableRowRegex", @"\n[ \t]+(\|)", RegexOptions.None)]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "MultipleBlankLinesRegex", @"\n([ \t]*\n){2,}", Explicit)]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "BlankLineBeforeHeadingRegex", @"([^\n])\n(#{1,6}\s)", RegexOptions.None)]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "BlankLineAfterHeadingRegex", @"(#{1,6}\s.+)\n(?!\n)", RegexOptions.None)]
    [Arguments("MarkdownGeneration.Rendering.MarkdownNormalizer", "UnescapedPipeRegex", @"(?<!\\)\|", RegexOptions.None)]
    [Arguments("Reporting.Masking.SensitiveValueTokens", "TokenRegex", SensitiveToken, RegexOptions.IgnoreCase)]
    [Arguments("MarkdownGeneration.MarkdownHelpers", "Ipv4CidrRegex", @"^([0-9]{1,3}\.){3}[0-9]{1,3}/[0-9]{1,2}$", Explicit)]
    [Arguments("Providers.AzApi.AzApiResourceIdCaseChangeFilter", "AzApiProviderPattern", "(^azapi$|.*/azapi$)", RegexOptions.None)]
    [Arguments("Providers.AzureRM.AzureResourceIdCaseChangeFilter", "AzureRmProviderPattern", "(^azurerm$|.*/azurerm$)", RegexOptions.None)]
    [Arguments("Providers.AzureAD.Models.AzureAdGroupSummaryRebuilder", "MemberCountsRegex", @"<code>[\d\s]*👤[^<]*</code>", RegexOptions.None)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "DetailsBlockRegex", @"(?:<br\s*/?>\s*)?<details[^>]*>\s*<summary>(?<summary>.*?)</summary>\s*(?:<br\s*/?>)?", Html | RegexOptions.Singleline)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "ClosingDetailsRegex", "</details>", Html)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "SpanTagRegex", "</?span[^>]*>", Html)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "PreCodeRegex", "<pre[^>]*><code[^>]*>(?<content>.*?)</code></pre>", Html | RegexOptions.Singleline)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "CodeRegex", "<code[^>]*>(?<content>.*?)</code>", Html | RegexOptions.Singleline)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "BoldRegex", "<b>(?<content>.*?)</b>", Html | RegexOptions.Singleline)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "BreakRegex", @"<br\s*/?>", Html)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "ResidualTagRegex", "</?(details|summary|pre|code|b)[^>]*>", Html)]
    [Arguments("RenderTargets.Bitbucket.BitbucketMarkdownPostProcessor", "ExcessBlankLinesRegex", @"\n{3,}", Explicit)]
    public void Matches_TextCorpus_EqualsReferenceRegex(string type, string method, string pattern, RegexOptions options)
    {
        var subject = GetGeneratedRegex(type, method);
        var reference = CreateReference(pattern, options);
        var matches = 0;
        foreach (var text in Corpus.Value)
        {
            var expected = Describe(reference, text);
            matches += expected.Count;
            Describe(subject, text).Should().Equal(expected, "of the matches in {0}", text.Length < 200 ? Regex.Escape(text) : "a snapshot");
        }

        matches.Should().BePositive("the corpus has to contain matches");
        subject.GetType().Should().NotBe<Regex>("the generator falls back to a run-time expression for unsupported patterns");
    }

    /// <summary>The whole clean-up gives the result that the replacement strings gave.</summary>
    [Test]
    public void Build_TextCorpus_EqualsReferenceRegexes()
    {
        foreach (var text in Corpus.Value)
        {
            MarkdownNormalizer.Normalize(text).Should().Be(NormalizeWithReference(text));
            MarkdownNormalizer.EscapeTableCell(text).Should().Be(Replace(text, @"(?<!\\)\|", RegexOptions.None, @"\|"));
        }
    }

    /// <summary>The whole Bitbucket conversion gives the result that the replacement strings gave.</summary>
    [Test]
    public void Process_HtmlCorpus_EqualsReferenceRegexes()
    {
        foreach (var text in Corpus.Value)
        {
            BitbucketMarkdownPostProcessor.Process(text).Should().Be(BitbucketReference.Process(text));
        }
    }

    [Test]
    public void Resolve_TextCorpus_EqualsReferenceRegex()
    {
        foreach (var text in Corpus.Value)
        {
            SensitiveValueTokens.Resolve(text).Should().Be(Replace(text, SensitiveToken, RegexOptions.IgnoreCase, "(sensitive)"));
        }
    }

    [Test]
    public void Strip_TextCorpus_EqualsReferenceRegex()
    {
        const string marker = @"(?:\uE010|&#xE010;|&#57360;|\\{1,2}uE010)(?<index>[0-9]+)(?:\uE011|&#xE011;|&#57361;|\\{1,2}uE011)";
        const string anchorLine = @"(?:\uE012|&#xE012;|&#57362;|\\{1,2}uE012)\n?";
        foreach (var text in Corpus.Value)
        {
            var withoutAnchors = Replace(text, anchorLine, RegexOptions.IgnoreCase, string.Empty);
            IdentityMarkers.RemoveAnchors(text).Should().Be(withoutAnchors);
            IdentityMarkers.Strip(text).Should().Be(Replace(Replace(text, marker, RegexOptions.IgnoreCase | Explicit, string.Empty), anchorLine, RegexOptions.IgnoreCase, string.Empty));
        }
    }

    /// <summary>The pattern of a masked value token.</summary>
    internal const string SensitiveToken = @"(?:\uE000|&#xE000;|&#57344;|\\{1,2}uE000)[0-9]+(?:\uE001|&#xE001;|&#57345;|\\{1,2}uE001)";

    /// <summary>The clean-up of 1.54.1.</summary>
    private static string NormalizeWithReference(string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        text = Replace(text, @"(?<=^[ \t]*\|[^\n]*)\n\s*\n(?=[ \t]*\|)", RegexOptions.Multiline, "\n");
        text = Replace(text, @"\n[ \t]+(\|)", RegexOptions.None, "\n$1");
        text = Replace(text, @"\n([ \t]*\n){2,}", Explicit, "\n\n");
        text = Replace(text, @"([^\n])\n(#{1,6}\s)", RegexOptions.None, "$1\n\n$2");
        text = Replace(text, @"(#{1,6}\s.+)\n(?!\n)", RegexOptions.None, "$1\n\n");
        return text.TrimEnd() + "\n";
    }

    private static string Replace(string text, string pattern, RegexOptions options, string replacement)
        => CreateReference(pattern, options).Replace(text, replacement);

    private static Regex CreateReference(string pattern, RegexOptions options)
        => new(pattern, options | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(10));

    /// <summary>Lists position and text of every group of every match.</summary>
    private static List<string> Describe(Regex regex, string text)
        => [.. regex.Matches(text).Select(match => string.Join('|', match.Groups.Values.Select(group => $"{group.Name}@{group.Index}:{group.Value}")))];

    /// <summary>Gets a regular expression that the application keeps private.</summary>
    private static Regex GetGeneratedRegex(string type, string method)
#pragma warning disable S3011 // The patterns are implementation details, and only this test needs them.
        => (Regex)typeof(MarkdownNormalizer).Assembly.GetType(Application + type, throwOnError: true)!
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;
#pragma warning restore S3011

    /// <summary>Creates the texts: every markdown snapshot, crafted edge cases, and random combinations of fragments.</summary>
    private static List<string> CreateCorpus()
    {
        string[] fragments =
        [
            "\n", "\n", "\n\n\n", " ", "\t", "\r\n", "|", @"\|", "| a | b |", "  | c |", "x", "# T", "## T", "####### T", "#", "# ",
            "<details>", "<DETAILS open>", "</details>", "</Deta\u0130ls>", "<summary>", "</summary>", "<br>", "<br/>", "<BR />", "<span style=\"a\">", "</span>",
            "<pre>", "<code>", "</code>", "</pre>", "<pre><code class=\"x\">", "</code></pre>", "<b>", "</b>", "<bold>", "&lt;b&gt;", "&lt;br&gt;", "&nbsp;", "`", "``",
            "\uE0001\uE001", "&#xe000;2&#XE001;", "&#57344;3&#57345;", @"\uE0004\uE001", @"\\ue0005\\ue001", "\uE000", "\uE0107\uE011", @"\uE0108\uE011", "&#xE010;9&#xE011;", "\uE012\n", "&#57362;", @"\uE012",
            "10.0.0.0/8", "1.2.3.4", "azapi", "azurerm", "registry.terraform.io/azure/azapi", "x/azurerm", "<code>1 👤\u00A02 👥\u00A00 💻</code>", "<code>👤", "\u212A", "\u017F",
        ];
        List<string> corpus = [string.Empty, .. fragments, .. fragments.Select(fragment => fragment + "\n")];
        corpus.AddRange(Directory.EnumerateFiles(Path.Combine("TestData", "Snapshots"), "*.md", SearchOption.AllDirectories).Select(File.ReadAllText));

        var random = new Random(170);
        for (var count = 0; count < 4000; count++)
        {
            var text = new StringBuilder();
            for (var length = random.Next(2, 14); length > 0; length--)
            {
                text.Append(fragments[random.Next(fragments.Length)]);
            }

            corpus.Add(text.ToString());
        }

        return corpus;
    }
}
