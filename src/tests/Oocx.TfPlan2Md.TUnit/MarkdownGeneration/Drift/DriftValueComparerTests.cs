using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests the lenient JSON comparison between an inline element and its managed child.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5, Value comparison).
/// </summary>
public class DriftValueComparerTests
{
    private static bool AreEqual(string left, string right)
    {
        using var a = JsonDocument.Parse(left);
        using var b = JsonDocument.Parse(right);
        return DriftValueComparer.AreEqual(a.RootElement, b.RootElement);
    }

    [Test]
    [Arguments("null", "\"\"")]
    [Arguments("[]", "null")]
    [Arguments("{}", "[]")]
    [Arguments("\"\"", "{}")]
    public void AreEqual_EmptyEquivalents_ReturnTrue(string left, string right)
    {
        AreEqual(left, right).Should().BeTrue();
    }

    [Test]
    public void AreEqual_AbsentAndNull_ReturnTrue()
    {
        using var document = JsonDocument.Parse("null");
        DriftValueComparer.AreEqual(null, document.RootElement).Should().BeTrue();
    }

    [Test]
    public void AreEqual_EmptyAndValue_ReturnFalse()
    {
        AreEqual("\"\"", "\"x\"").Should().BeFalse();
    }

    [Test]
    public void AreEqual_PrimitiveArraysDifferentOrder_ReturnTrue()
    {
        AreEqual("[\"b\",\"a\",1]", "[1,\"a\",\"b\"]").Should().BeTrue();
    }

    [Test]
    public void AreEqual_PrimitiveArraysDifferentCounts_ReturnFalse()
    {
        AreEqual("[\"a\",\"a\"]", "[\"a\",\"b\"]").Should().BeFalse();
    }

    [Test]
    public void AreEqual_ObjectArraysDifferentOrder_ReturnFalse()
    {
        AreEqual("[{\"a\":1},{\"a\":2}]", "[{\"a\":2},{\"a\":1}]").Should().BeFalse();
    }

    [Test]
    public void AreEqual_NumbersSameValue_ReturnTrue()
    {
        AreEqual("100", "100.0").Should().BeTrue();
    }

    [Test]
    public void AreEqual_StringAndNumber_ReturnFalse()
    {
        AreEqual("\"100\"", "100").Should().BeFalse();
    }

    [Test]
    public void AreEqual_ObjectsWithEmptyOnlyOnOneSide_ReturnTrue()
    {
        AreEqual("{\"a\":1,\"b\":null}", "{\"a\":1}").Should().BeTrue();
    }

    [Test]
    public void AreEqual_StringsDifferentCase_ReturnFalse()
    {
        AreEqual("\"Allow\"", "\"allow\"").Should().BeFalse();
    }
}
