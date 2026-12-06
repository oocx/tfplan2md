using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests combining drift ignore rules from several sources (I12).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 4).
/// </summary>
public class DriftIgnoreRuleSetTests
{
    private static DriftIgnoreRule Rule(string text)
    {
        DriftIgnoreRule.TryParse(text, out var rule).Should().BeTrue();
        return rule!;
    }

    [Test]
    public void Create_DuplicateRule_KeepsFirstPosition()
    {
        var set = DriftIgnoreRuleSet.Create([Rule("*.etag"), Rule("a.size"), Rule("*.etag"), Rule("b.tags")]);

        set.Rules.Select(rule => rule.Text).Should().Equal("*.etag", "a.size", "b.tags");
    }

    [Test]
    public void Empty_HasNoRules()
    {
        DriftIgnoreRuleSet.Empty.Rules.Should().BeEmpty();
    }
}
