using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Regression tests for <see cref="MarkdownHelpers.FormatChildValue"/> mixed inline code-span handling.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
public class CodeFormattingTests
{
    /// <summary>
    /// Verifies mixed wildcard emoji tokens and backtick-formatted CIDRs keep valid, balanced code spans
    /// without wrapping the entire cell in corrupt outer backticks.
    /// </summary>
    [Test]
    public void FormatChildValue_MixedWildcardAndFormattedCidrs_ProducesValidCodeSpans()
    {
        var leadingWildcard = "✳️, `🌐\u00A010.1.0.0/24`, `🌐\u00A010.2.0.0/24`";
        var trailingWildcard = "`🌐\u00A010.1.0.0/24`, ✳️";
        var commaSeparatedDescriptors = "`👤\u00A0Alice`, `👥\u00A0Team`";

        var leadingResult = MarkdownHelpers.FormatChildValue(leadingWildcard);
        var trailingResult = MarkdownHelpers.FormatChildValue(trailingWildcard);
        var descriptorsResult = MarkdownHelpers.FormatChildValue(commaSeparatedDescriptors);

        leadingResult.Should().Be(leadingWildcard);
        leadingResult.Should().NotStartWith("`✳️,");
        CountUnescapedBackticks(leadingResult).Should().Be(4);

        trailingResult.Should().Be(trailingWildcard);
        trailingResult.Should().NotEndWith("✳️`");
        CountUnescapedBackticks(trailingResult).Should().Be(2);

        descriptorsResult.Should().Be(commaSeparatedDescriptors);
        CountUnescapedBackticks(descriptorsResult).Should().Be(4);
    }

    /// <summary>
    /// Counts unescaped backtick characters in a markdown string.
    /// </summary>
    /// <param name="text">The markdown text to inspect.</param>
    /// <returns>Count of backticks not escaped by a preceding backslash.</returns>
    private static int CountUnescapedBackticks(string text)
    {
        var count = 0;
        var backslashCount = 0;

        foreach (var ch in text)
        {
            if (ch == '\\')
            {
                backslashCount++;
                continue;
            }

            if (ch == '`' && backslashCount % 2 == 0)
            {
                count++;
            }

            backslashCount = 0;
        }

        return count;
    }
}
