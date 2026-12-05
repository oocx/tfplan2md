using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Providers.AzureAD.Models;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureAD;

/// <summary>
/// Unit tests for <see cref="AzureAdGroupMemberRowExtractor"/> verifying before/after diffs in
/// <see cref="AzureAdGroupMemberRowExtractor.ExtractDiffRow"/>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureAdGroupMemberRowExtractorTests
{
    /// <summary>
    /// Verifies that changing a group member object ID renders a before/after diff rather than returning
    /// only the after state.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void ExtractDiffRow_ChangedMember_RendersBeforeAfterDiff()
    {
        var extractor = new AzureAdGroupMemberRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "group_object_id": "group-1",
              "member_object_id": "user-before-id"
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "group_object_id": "group-1",
              "member_object_id": "user-after-id"
            }
            """);

        var diffRow = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azuread",
            null,
            null,
            LargeValueFormat.SimpleDiff);

        diffRow["member"].Should().Contain("- user-before-id");
        diffRow["member"].Should().Contain("+ user-after-id");
    }
}
