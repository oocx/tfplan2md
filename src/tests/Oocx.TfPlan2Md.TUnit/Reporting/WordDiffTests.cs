using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting.Diff;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting;

/// <summary>
/// Tests the word-level comparison of a removed line with its added partner, and how the diff view writes it.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 word-level highlight).
/// </summary>
public class WordDiffTests
{
    [Test]
    public void Tokenize_SplitsWordsSpacesAndSymbols_AndKeepsEveryCharacter()
    {
        WordDiff.Tokenize("line2: log  old_value").Should().Equal("line2", ":", " ", "log", "  ", "old_value");
    }

    [Test]
    public void Tokenize_KeepsSurrogatePairsCombiningMarksAndEmojiSequencesWhole()
    {
        WordDiff.Tokenize("status 😀 cafe\u0301 👩\u200D💻!").Should().Equal("status", " ", "😀", " ", "cafe\u0301", " ", "👩\u200D💻", "!");
    }

    [Test]
    public void Compare_MarksTheWordsEachSideDoesNotShare()
    {
        var comparison = WordDiff.Compare("line2: log old activity", "line2: log critical activity")!;

        Unshared(comparison.Removed).Should().Equal("old");
        Unshared(comparison.Added).Should().Equal("critical");
    }

    [Test]
    public void Compare_IsNull_WhenTheLinesShareNoWord()
    {
        WordDiff.Compare("alpha beta", "gamma delta").Should().BeNull();
    }

    [Test]
    public void Compare_IsNull_WhenTheTokenMatrixIsTooLarge()
    {
        // 300 punctuation characters are 300 tokens on each side: a 90,000-cell matrix, over the cap.
        var line = new string(',', 300);

        WordDiff.Compare(line, line + ".").Should().BeNull();
    }

    [Test]
    public void DiffLines_KeepSupplementaryCharactersOnBothSides()
    {
        var html = new HtmlWriter();
        DiffLinesView.Write(html, [new DiffLine(LineChange.Removed, "status 😀"), new DiffLine(LineChange.Added, "status 😁")]);

        html.Finish().Should().Be("<span data-hunk><del>status <mark>😀</mark>\n</del><ins>status <mark>😁</mark>\n</ins></span>");
    }

    private static IEnumerable<string> Unshared(TokenLine line)
        => line.Tokens.Where((_, index) => !line.Shared[index]);
}
