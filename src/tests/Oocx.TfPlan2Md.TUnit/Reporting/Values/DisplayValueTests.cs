using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting.Values;

/// <summary>
/// Tests for the display parts that value formatters and summary builders return, and for the markdown written from them.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </summary>
public class DisplayValueTests
{
    private static readonly HashSet<string> NoCollisions = [];

    [Test]
    public void Resolve_SeparatorsStandOnlyBetweenFacts()
    {
        var value = new DisplayValue([DisplayPart.Separator, DisplayPart.Code("a"), DisplayPart.Separator, DisplayPart.Plain(" "), DisplayPart.Separator, DisplayPart.Plain("b"), DisplayPart.Separator]);

        value.Resolve(NoCollisions)!.Parts.Should().Equal(DisplayPart.Code("a"), DisplayPart.Plain(" | b"));
    }

    [Test]
    public void Resolve_NothingToShow_ReturnsNull()
        => new DisplayValue([DisplayPart.Separator, DisplayPart.Plain("  "), DisplayPart.Code(string.Empty)]).Resolve(NoCollisions).Should().BeNull();

    [Test]
    public void Resolve_CollidingName_ShowsIdRightAfterTheName()
    {
        var part = Name("Tenant Contoso root", "Contoso", "mg-1") with { AfterName = " root".Length };

        var resolved = new DisplayValue([part]).Resolve(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "contoso" })!;

        resolved.Parts.Single().Text.Should().Be("Tenant Contoso (mg-1) root");
        resolved.Identities.Should().Equal(new DisplayIdentity("Contoso", "mg-1", "mapping: users"));
    }

    [Test]
    public void CollidingNames_CompareIdsWithoutCaseAndSkipAmbiguousValues()
    {
        var ambiguous = new DisplayIdentityReference([new DisplayIdentity("Kim", "3", "a"), new DisplayIdentity("Kim", "4", "b")], null, null);

        DisplayIdentityReference.CollidingNames([Reference("Kim", "AA"), Reference("kim", "aa"), ambiguous]).Should().BeEmpty();
        DisplayIdentityReference.CollidingNames([Reference("Kim", "1"), Reference("KIM", "2")]).Should().ContainSingle();
    }

    [Test]
    public void Join_LeavesOutMissingValues()
    {
        DisplayValue.Join(" in ", null, DisplayValue.Code("rg"))!.Parts.Should().Equal(DisplayPart.Code("rg"));
        DisplayValue.Join(" in ", DisplayValue.Code("a"), new DisplayValue([]), DisplayValue.Code("rg"))!.Parts
            .Should().Equal(DisplayPart.Code("a"), DisplayPart.Plain(" in "), DisplayPart.Code("rg"));
        DisplayValue.Join(" in ", null, null).Should().BeNull();
    }

    [Test]
    public void Markdown_EscapesPlanTextButNotVerbatimParts()
    {
        var value = new DisplayValue([DisplayPart.Code("a|b"), DisplayPart.Plain(" <c> "), DisplayPart.Code("d|e") with { IsVerbatimInMarkdown = true }]);

        DisplayValueMarkdown.TableCell(value, null).Should().Be("`a\\|b` &lt;c&gt; `d|e`".Replace("&lt;c&gt;", Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers.EscapeMarkdownTableCell("<c>"), StringComparison.Ordinal));
        DisplayValueMarkdown.Summary(DisplayValue.Code("<x>"), null).Should().Be("<code>&lt;x&gt;</code>");
    }

    [Test]
    public void Markdown_NameWithBacktick_BecomesCodeElement()
        => DisplayValueMarkdown.TableCell(new DisplayValue([Name("👤 R`D", "R`D", "1")]), null).Should().Be("<code>👤 R&#96;D</code>");

    [Test]
    public void Markdown_PutsMarkerAfterTheName()
    {
        var markers = new IdentityMarkerTable();
        var part = Name("Tenant Contoso root", "Contoso", "mg-1") with { AfterName = " root".Length };

        var text = DisplayValueMarkdown.TableCell(new DisplayValue([part]), markers);

        IdentityCollisions.Resolve(text, markers, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Contoso" })
            .Should().Be("`Tenant Contoso (mg-1) root`");
    }

    private static DisplayPart Name(string text, string name, string id) => DisplayPart.ForName(text, Reference(name, id));

    private static DisplayIdentityReference Reference(string name, string id) => new([new DisplayIdentity(name, id, "mapping: users")], id, name);
}
