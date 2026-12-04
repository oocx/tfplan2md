using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// Tests for the Terraform key form used to identify elements of name-matched lists.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 1).
/// </summary>
public class TerraformKeyPathTests
{
    [Test]
    public void FormatKey_PlainName_ReturnsQuotedKey()
    {
        TerraformKeyPath.FormatKey("app-private-http").Should().Be("[\"app-private-http\"]");
    }

    [Test]
    public void FormatKey_QuoteAndBackslash_EscapesBoth()
    {
        TerraformKeyPath.FormatKey("a\"b\\c").Should().Be("[\"a\\\"b\\\\c\"]");
    }

    [Test]
    public void FormatKey_ControlCharacters_EscapesThem()
    {
        TerraformKeyPath.FormatKey("a\nb\rc\td\u0001").Should().Be("[\"a\\nb\\rc\\td\\u0001\"]");
    }

    [Test]
    public void FormatKey_TemplateSequences_EscapesThem()
    {
        TerraformKeyPath.FormatKey("${x}%{y}").Should().Be("[\"$${x}%%{y}\"]");
    }

    [Test]
    public void FormatKey_DotsAndBrackets_KeptLiterally()
    {
        TerraformKeyPath.FormatKey("a.b[0]").Should().Be("[\"a.b[0]\"]");
    }
}
