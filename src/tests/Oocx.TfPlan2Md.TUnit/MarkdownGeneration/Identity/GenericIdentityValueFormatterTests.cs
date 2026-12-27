using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;
using Oocx.TfPlan2Md.Tests.TestSupport;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity.IdentityTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the lowest-specificity identity formatter.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 2).
/// </summary>
public class GenericIdentityValueFormatterTests
{
    private static readonly IdentityCandidate Jane = new("Jane Doe", IdentityIcons.User, "mapping: users", IdentityCategory.Users);

    private static IdentityServices Services(bool enabled)
        => IdentityServices.Create(enabled, [new ListSource((JaneId, Jane))], [], new TestPathHints());

    [Test]
    public void TryFormat_NoServices_LegacyBehaviour()
    {
        var formatter = new GenericIdentityValueFormatter();

        formatter.TryFormat(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId)).Should().BeNull();
    }

    [Test]
    public void TryFormat_Disabled_ReturnsNull()
    {
        var formatter = new GenericIdentityValueFormatter();

        formatter.TryFormat(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId) { Identity = Services(false) }).Should().BeNull();
    }

    [Test]
    public void TryFormat_ResolvedGuid_ReturnsNameOnlyCodeSpanWithMarker()
    {
        var services = Services(true);
        var formatter = new GenericIdentityValueFormatter();

        var result = formatter.TryFormat(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId) { Identity = services }).ToCell(services);

        IdentityMarkers.Strip(result).Should().Be("`👤\u00A0Jane Doe`");
        IdentityMarkers.ContainsAny(result).Should().BeTrue();
    }

    [Test]
    public void TryFormat_Suspended_ReturnsNull()
    {
        var services = Services(true);
        using var suspended = services.Suspend();

        new GenericIdentityValueFormatter().TryFormat(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId) { Identity = services }).Should().BeNull();
    }

    [Test]
    public void TryFormatDisplayValue_ResolvedGuid_ReturnsPlainLabel()
    {
        var services = Services(true);

        var result = new GenericIdentityValueFormatter().TryFormatDisplayValue(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId) { Identity = services });

        IdentityMarkers.Strip(result).Should().Be("👤\u00A0Jane Doe");
    }

    [Test]
    public void Registry_AttributeFormatterRegistered_KeepsPriority()
    {
        var services = Services(true);
        var registry = new ValueFormatterRegistry { Identity = services };
        registry.Register(new MatchPattern("msgraph", null, "body.owner", null), new FixedFormatter());
        registry.Register(new MatchPattern(null, null, null, null), new GenericIdentityValueFormatter());

        registry.TryFormatTable(new ServiceResolutionContext("msgraph", null, "body.owner", JaneId)).Should().Be("fixed");
        IdentityMarkers.Strip(registry.TryFormatTable(new ServiceResolutionContext("msgraph", null, "body.other", JaneId))).Should().Be("`👤\u00A0Jane Doe`");
    }

    private sealed class FixedFormatter : IValueFormatter
    {
        public DisplayValue? TryFormat(ServiceResolutionContext context) => DisplayValues.Of("fixed");
    }
}
