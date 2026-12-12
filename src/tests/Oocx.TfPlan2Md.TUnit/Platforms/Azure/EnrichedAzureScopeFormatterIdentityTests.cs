using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure;

/// <summary>
/// Tests that mapped subscription, management group and tenant names cannot end the code span of a scope cell, and that
/// ordinary names and <c>--no-resolve-guids</c> keep their text.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Sensitivity: names are untrusted).
/// </summary>
public class EnrichedAzureScopeFormatterIdentityTests
{
    private const string SubscriptionId = "12345678-1234-4234-8234-123456789012";
    private const string TenantId = "33333333-3333-4333-8333-333333333333";
    private const string UnsafeName = "R&D `night`";
    private const string EncodedName = "R&amp;D &#96;night&#96;";
    private const string ManagementGroupScope = "/providers/Microsoft.Management/managementGroups/mg-1";

    [Test]
    public void FormatScope_SubscriptionNameWithBacktickAndAmpersand_EncodedAsCodeElement()
    {
        Format(UnsafeName, $"/subscriptions/{SubscriptionId}/resourceGroups/rg1")
            .Should().Be($"`📁\u00A0rg1` in subscription <code>🔑\u00A0{EncodedName}</code>");
    }

    [Test]
    public void FormatScope_ManagementGroupNameWithBacktickAndAmpersand_EncodedAsCodeElement()
    {
        Format(UnsafeName, ManagementGroupScope).Should().Be($"<code>🗂️\u00A0{EncodedName}</code>");
    }

    [Test]
    public void FormatScope_TenantRootNameWithBacktickAndAmpersand_EncodedAsCodeElement()
    {
        Format(UnsafeName, $"/providers/Microsoft.Management/managementGroups/{TenantId}")
            .Should().Be($"<code>🗂️\u00A0Tenant {EncodedName} ({TenantId}) root</code>");
    }

    [Test]
    public void FormatScope_OrdinaryNames_KeepMarkdownCodeSpans()
    {
        Format("Production", $"/subscriptions/{SubscriptionId}").Should().Be("subscription `🔑\u00A0Production`");
        Format("Core", ManagementGroupScope).Should().Be("`🗂️\u00A0Core`");
    }

    [Test]
    public void FormatScope_ResolutionDisabled_KeepsFormerText()
    {
        Format("R&D", $"/subscriptions/{SubscriptionId}", enabled: false).Should().Be($"subscription `🔑\u00A0R&D ({SubscriptionId})`");
    }

    /// <summary>
    /// Verifies the scope cell of the role assignment table, which has its own layout.
    /// </summary>
    [Test]
    public void FormatAzureScopeForTable_NamesWithBacktickAndAmpersand_EncodedAsCodeElement()
    {
        var formatter = Create(UnsafeName, enabled: true);
        var managementGroup = AzureScopeParser.Parse(ManagementGroupScope);

        IdentityMarkers.Strip(MarkdownHelpers.FormatAzureScopeForTable(
            AzureScopeParser.Parse($"/subscriptions/{SubscriptionId}"),
            formatter.GetSubscriptionTableLabel(SubscriptionId))).Should().Be($"subscription <code>🔑\u00A0{EncodedName}</code>");
        IdentityMarkers.Strip(MarkdownHelpers.FormatAzureScopeForTable(
            managementGroup,
            null,
            formatter.GetManagementGroupLabel(managementGroup.Name) + formatter.GetManagementGroupMarker(managementGroup.Name)))
            .Should().Be($"<code>🗂️\u00A0{EncodedName} (Management Group)</code>");
    }

    /// <summary>
    /// Formats a scope in which every mapped entity has the given name, without the legend markers.
    /// </summary>
    private static string Format(string name, string scope, bool enabled = true)
        => IdentityMarkers.Strip(Create(name, enabled).FormatScope(scope))!;

    private static EnrichedAzureScopeFormatter Create(string name, bool enabled)
    {
        var entityMapper = new AzureEntityMapper(
            [new MappingEntry(SubscriptionId, name)],
            [new MappingEntry("mg-1", name)],
            [new MappingEntry(TenantId, name)]);
        return new EnrichedAzureScopeFormatter(entityMapper)
        {
            Identity = AzureIdentityServicesFactory.Create(AzureMappingFileResult.Empty, enabled),
        };
    }
}
