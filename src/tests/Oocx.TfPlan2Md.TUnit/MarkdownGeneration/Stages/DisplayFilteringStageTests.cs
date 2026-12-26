using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Stages;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.MarkdownGeneration.Stages;

/// <summary>
/// Tests for <see cref="DisplayFilteringStage"/>.
/// </summary>
public class DisplayFilteringStageTests
{
    private const string TestType = "test_type";
    private const string TestProvider = "provider";

    /// <summary>
    /// Creates a minimal resource change model for testing.
    /// </summary>
    private static ResourceChangeModel CreateResourceModel(
        string address,
        string action,
        string? moduleAddress = "",
        List<AttributeChangeModel>? attributeChanges = null,
        string? importId = null,
        string? movedFromAddress = null,
        bool hasWholeResourceUnknownAfterApply = false,
        bool allChangesSuppressedByFilter = false)
    {
        return new ResourceChangeModel
        {
            Address = address,
            Type = TestType,
            Name = address,
            ProviderName = TestProvider,
            Action = action,
            ActionSymbol = ActionIcons.Add,
            ModuleAddress = moduleAddress ?? string.Empty,
            AttributeChanges = attributeChanges ?? [],
            ImportId = importId,
            MovedFromAddress = movedFromAddress,
            HasWholeResourceUnknownAfterApply = hasWholeResourceUnknownAfterApply,
            AllChangesSuppressedByFilter = allChangesSuppressedByFilter
        };
    }

    /// <summary>
    /// TC-01: Verify that no-op resources are filtered out by default.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_FiltersNoOpResources()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: false);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "create"),
            CreateResourceModel("r2", "no-op"),
            CreateResourceModel("r3", "update")
        };

        // Act
        var result = stage.Build(changes);

        // Assert
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(2);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.DisplayChanges[1].Address).IsEqualTo("r3");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// TC-02: Verify that Azure ID case-only update resources are filtered when flag is enabled.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_FiltersAzureIdCaseOnlyUpdatesWhenEnabled()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [], allChangesSuppressedByFilter: true), // All attribute changes were suppressed
            CreateResourceModel("r2", "update", attributeChanges: [new AttributeChangeModel { Name = "name" }]) // Has real changes
        };

        // Act
        var result = stage.Build(changes);

        // Assert - r1 should be filtered because all changed attributes were suppressed
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r2");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(1);
    }

    /// <summary>
    /// Verifies that an unfiltered empty update (no suppressed changes) stays visible even when the casing filter is on (Issue 169 F4).
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_PreservesUnfilteredEmptyUpdate()
    {
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [], allChangesSuppressedByFilter: false)
        };

        var result = stage.Build(changes);

        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// Verifies that a casing-only update retaining unchanged presentation rows is still filtered when
    /// <see cref="ResourceChangeModel.AllChangesSuppressedByFilter"/> is true (Issue 169 F4).
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_FiltersSuppressedUpdateEvenWithUnchangedRows()
    {
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel(
                "r1",
                "update",
                attributeChanges: [new AttributeChangeModel { Name = "name", IsUnchanged = true }],
                allChangesSuppressedByFilter: true)
        };

        var result = stage.Build(changes);

        await Assert.That(result.DisplayChanges.Count).IsEqualTo(0);
        await Assert.That(result.FilteredResourceCount).IsEqualTo(1);
    }

    /// <summary>
    /// TC-03: Verify that Azure ID case-only filtering is bypassed when flag is disabled.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_DoesNotFilterWhenAzureIdCaseChangesDisabled()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: false);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [])
        };

        // Act
        var result = stage.Build(changes);

        // Assert - r1 should NOT be filtered when flag is disabled
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// TC-04: Verify that module addresses are normalized (null becomes empty string).
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_NormalizesModuleAddresses()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: false);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "create", moduleAddress: null),
            CreateResourceModel("r2", "create", moduleAddress: "module.child")
        };

        // Act
        var result = stage.Build(changes);

        // Assert
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(2);
        await Assert.That(result.DisplayChanges[0].ModuleAddress).IsEqualTo(string.Empty);
        await Assert.That(result.DisplayChanges[1].ModuleAddress).IsEqualTo("module.child");
    }

    /// <summary>
    /// TC-05: Verify that update resources with import IDs are preserved even when all attributes suppressed.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_PreservesUpdatesWithImportIds()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [], importId: "/subscriptions/abc123/resourceGroups/my-rg")
        };

        // Act
        var result = stage.Build(changes);

        // Assert - r1 should be preserved because it has an ImportId
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// TC-06: Verify that update resources with moved-from addresses are preserved.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_PreservesUpdatesWithMovedFromAddresses()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [], movedFromAddress: "old.address")
        };

        // Act
        var result = stage.Build(changes);

        // Assert - r1 should be preserved because it has a MovedFromAddress
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// TC-07: Verify that update resources with HasWholeResourceUnknownAfterApply are preserved.
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_PreservesUpdatesWithUnknownAfterApply()
    {
        // Arrange
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var changes = new List<ResourceChangeModel>
        {
            CreateResourceModel("r1", "update", attributeChanges: [], hasWholeResourceUnknownAfterApply: true)
        };

        // Act
        var result = stage.Build(changes);

        // Assert - r1 should be preserved because it has HasWholeResourceUnknownAfterApply
        await Assert.That(result.DisplayChanges.Count).IsEqualTo(1);
        await Assert.That(result.DisplayChanges[0].Address).IsEqualTo("r1");
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }

    /// <summary>
    /// Verify that no-op and casing-suppressed update resources imported via identity/unknown (without ImportId) are preserved (Issue 169 F5).
    /// </summary>
    [Test]
    public async Task DisplayFilteringStage_Build_PreservesIdentityAndUnknownImportsWithoutImportId()
    {
        var stage = new DisplayFilteringStage(ignoreAzureIdCaseChanges: true);
        var noOpIdentity = new ResourceChangeModel
        {
            Address = "r_noop_identity",
            Type = TestType,
            Name = "r_noop_identity",
            ProviderName = TestProvider,
            Action = "no-op",
            ActionSymbol = ActionIcons.NoOp,
            ModuleAddress = string.Empty,
            AttributeChanges = [],
            IsImported = true,
            ImportIdentityDetails = "Identity: bucket=`my-bucket`"
        };
        var suppressedUnknown = new ResourceChangeModel
        {
            Address = "r_suppressed_unknown",
            Type = TestType,
            Name = "r_suppressed_unknown",
            ProviderName = TestProvider,
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            ModuleAddress = string.Empty,
            AttributeChanges = [],
            AllChangesSuppressedByFilter = true,
            IsImported = true,
            IsImportUnknown = true
        };

        var result = stage.Build([noOpIdentity, suppressedUnknown]);

        await Assert.That(result.DisplayChanges.Count).IsEqualTo(2);
        await Assert.That(result.FilteredResourceCount).IsEqualTo(0);
    }
}
