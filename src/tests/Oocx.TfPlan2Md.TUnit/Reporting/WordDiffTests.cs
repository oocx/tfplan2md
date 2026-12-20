using AwesomeAssertions;
using Oocx.TfPlan2Md.Reporting.Diff;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting;

/// <summary>
/// Tests the word-level comparison of a removed line with its added partner.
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
    public void CommonTokens_MarksTheWordsThePartnerShares()
    {
        var (tokens, shared) = WordDiff.CommonTokens("line2: log old activity", "line2: log critical activity")!.Value;

        tokens.Where((_, index) => !shared[index]).Should().Equal("old");
    }

    [Test]
    public void CommonTokens_IsNull_WhenTheLinesShareNoWord()
    {
        WordDiff.CommonTokens("alpha beta", "gamma delta").Should().BeNull();
    }

    [Test]
    public void CommonTokens_IsNull_ForVeryLongLines()
    {
        var line = new string('a', WordDiff.MaxLineLength + 1);

        WordDiff.CommonTokens(line, line).Should().BeNull();
    }
}
