using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureDevOps;

/// <summary>
/// Unit tests for <see cref="AzureDevOpsModule"/> formatter registration and <see cref="AzureDevOpsDescriptorRowExtractor"/>.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
public class AzureDevOpsModuleTests
{
    /// <summary>
    /// Verifies that <see cref="AzureDevOpsModule.RegisterValueFormatters"/> resolves nested <c>vssgp.*</c>
    /// group descriptors in <c>members</c> and <c>administrators</c> attributes (and indexed forms) without recording
    /// false-failure diagnostic entries when user lookup declines a group descriptor.
    /// </summary>
    [Test]
    public void RegisterValueFormatters_GroupDescriptorInMembersAndAdministrators_ResolvesVssgp()
    {
        const string longGroupDescriptor = "vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTQwMDAwMDAwMDAtMC0wLTEyMzQ1Njc4OTA";
        const string longUserDescriptor = "aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTY2NjY2NjY2NjY2Ng";

        var diagnostics = new DiagnosticContext();
        var userMapper = new AzdoUserMapper(
            new Dictionary<string, string> { [longUserDescriptor] = "Alice User" }.ToFrozenDictionary(),
            diagnostics);
        var groupMapper = new AzdoGroupMapper(
            new Dictionary<string, string> { [longGroupDescriptor] = "Platform Admins" }.ToFrozenDictionary(),
            diagnostics);

        var module = new AzureDevOpsModule(azdoUserMapper: userMapper, azdoGroupMapper: groupMapper);
        var registry = new ValueFormatterRegistry();
        module.RegisterValueFormatters(registry);

        foreach (var attr in new[] { "group", "descriptor", "member", "members", "members[0]", "administrator", "administrators", "administrators[1]" })
        {
            var resolvedGroup = registry.TryFormatTable(new ServiceResolutionContext("azuredevops", null, attr, longGroupDescriptor));
            resolvedGroup.Should().Be($"`👥\u00A0Platform Admins ({longGroupDescriptor})`", $"attribute '{attr}' should resolve vssgp.* group descriptor");
        }

        var resolvedUser = registry.TryFormatTable(new ServiceResolutionContext("azuredevops", null, "members[0]", longUserDescriptor));
        resolvedUser.Should().Be($"`👤\u00A0Alice User ({longUserDescriptor})`");
        diagnostics.FailedResolutions.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that <see cref="ValueFormatterRegistry.TryFormatDisplayValue"/> returns only the icon and display
    /// name for mapped Azure DevOps descriptors, and <c>null</c> for unmapped descriptors.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2, UAT rework).
    /// </summary>
    [Test]
    public void TryFormatDisplayValue_MappedAndUnmappedDescriptors_ReturnsDisplayValueOnlyWhenMapped()
    {
        const string groupDescriptor = "vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTQwMDAwMDAwMDAtMC0wLTEyMzQ1Njc4OTA";
        const string userDescriptor = "aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTY2NjY2NjY2NjY2Ng";
        const string unmappedDescriptor = "aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTk5OTk5OTk5OTk5OQ";

        var module = new AzureDevOpsModule(
            azdoUserMapper: new AzdoUserMapper(new Dictionary<string, string> { [userDescriptor] = "Alice User" }.ToFrozenDictionary(), null),
            azdoGroupMapper: new AzdoGroupMapper(new Dictionary<string, string> { [groupDescriptor] = "Platform Admins" }.ToFrozenDictionary(), null));
        var registry = new ValueFormatterRegistry();
        module.RegisterValueFormatters(registry);

        registry.TryFormatDisplayValue(new ServiceResolutionContext("azuredevops", null, "group", groupDescriptor))
            .Should().Be("👥 Platform Admins");
        registry.TryFormatDisplayValue(new ServiceResolutionContext("azuredevops", null, "members[0]", userDescriptor))
            .Should().Be("👤 Alice User");
        registry.TryFormatDisplayValue(new ServiceResolutionContext("azuredevops", null, "members[1]", unmappedDescriptor))
            .Should().BeNull();
    }

    /// <summary>
    /// Verifies <see cref="AzureDevOpsDescriptorRowExtractor.ExtractRow"/> keeps comma-separated array elements as
    /// individual code spans and <see cref="AzureDevOpsDescriptorRowExtractor.ExtractDiffRow"/> renders before/after diffs.
    /// </summary>
    [Test]
    public void DescriptorRowExtractor_ArrayElementsAndDiffRow_PreservesIndividualCodeSpansAndDiffs()
    {
        const string userDesc = "aad.user-descriptor";
        const string groupDesc = "vssgp.group-descriptor";

        var module = new AzureDevOpsModule(
            azdoUserMapper: new AzdoUserMapper(new Dictionary<string, string> { [userDesc] = "Alice" }.ToFrozenDictionary(), null),
            azdoGroupMapper: new AzdoGroupMapper(new Dictionary<string, string> { [groupDesc] = "Team" }.ToFrozenDictionary(), null));
        var registry = new ValueFormatterRegistry();
        module.RegisterValueFormatters(registry);

        var extractor = new AzureDevOpsDescriptorRowExtractor("member", "member", ["member", "descriptor"]);

        using var arrayDoc = JsonDocument.Parse($$"""{"member":["{{userDesc}}","{{groupDesc}}"]}""");
        var row = extractor.ExtractRow(arrayDoc.RootElement, "azuredevops", registry, null);
        row["member"].Should().Be($"`👤\u00A0Alice ({userDesc})`, `👥\u00A0Team ({groupDesc})`");

        using var beforeDoc = JsonDocument.Parse($$"""{"member":"{{userDesc}}"}""");
        using var afterDoc = JsonDocument.Parse($$"""{"member":"{{groupDesc}}"}""");
        var diffRow = extractor.ExtractDiffRow(beforeDoc.RootElement, afterDoc.RootElement, "azuredevops", registry, null, LargeValueFormat.SimpleDiff);
        diffRow["member"].Should().Contain($"- 👤\u00A0Alice ({userDesc})");
        diffRow["member"].Should().Contain($"+ 👥\u00A0Team ({groupDesc})");
    }

    /// <summary>
    /// Verifies that extra uncolumned child attributes (such as <c>mode: "overwrite"</c> on
    /// <c>azuredevops_group_membership</c>) are surfaced alongside extracted descriptor values
    /// while skipping the excluded parent-reference attribute.
    /// </summary>
    [Test]
    public void DescriptorRowExtractor_UncolumnedChildAttribute_PreservesModeAndSkipsParentReference()
    {
        const string userDesc = "aad.user-descriptor";

        var module = new AzureDevOpsModule(
            azdoUserMapper: new AzdoUserMapper(new Dictionary<string, string> { [userDesc] = "Alice" }.ToFrozenDictionary(), null));
        var registry = new ValueFormatterRegistry();
        module.RegisterValueFormatters(registry);

        var extractor = new AzureDevOpsDescriptorRowExtractor("member", "member", ["members", "member", "descriptor"], ["group"]);

        using var doc = JsonDocument.Parse($$"""{"group":"vssgp.parent","members":["{{userDesc}}"],"mode":"overwrite"}""");
        var row = extractor.ExtractRow(doc.RootElement, "azuredevops", registry, null);

        row["member"].Should().Contain($"👤\u00A0Alice ({userDesc})");
        row["member"].Should().Contain("mode");
        row["member"].Should().Contain("overwrite");
        row["member"].Should().NotContain("vssgp.parent");
    }
}
