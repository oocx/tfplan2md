using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

public class ResourceSummaryHtmlBuilderRefactoringTests
{
    private const string NonBreakingSpace = "\u00A0";

    [Test]
    public void BuildSummaryHtml_Import_IncludesImportedAnnotation()
    {
        // Arrange
        var model = new ResourceChangeModel
        {
            Address = "azurerm_resource_group.existing",
            ModuleAddress = string.Empty,
            Type = "azurerm_resource_group",
            Name = "existing",
            ProviderName = "provider",
            Action = "create",
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            ImportId = "rg-existing"
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().Contain($"📥{NonBreakingSpace}*Imported*");
    }

    [Test]
    public void BuildSummaryHtml_Move_IncludesMovedFromAnnotation()
    {
        // Arrange
        var movedFrom = "module.old.azurerm_virtual_network.hub";
        var model = new ResourceChangeModel
        {
            Address = "azurerm_virtual_network.hub",
            ModuleAddress = string.Empty,
            Type = "azurerm_virtual_network",
            Name = "hub",
            ProviderName = "provider",
            Action = "create",
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            MovedFromAddress = movedFrom
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().Contain($"🔀{NonBreakingSpace}*Moved from* <code>{movedFrom}</code>");
    }

    [Test]
    public void BuildSummaryHtml_AlreadyImported_AddsWarningSuffix()
    {
        // Arrange
        var model = new ResourceChangeModel
        {
            Address = "azurerm_storage_account.legacy",
            ModuleAddress = string.Empty,
            Type = "azurerm_storage_account",
            Name = "legacy",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = ActionIcons.NoOp,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            ImportId = "legacy-import",
            IsImportAlreadyApplied = true
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().Contain($"(⚠️{NonBreakingSpace}*already imported*)");
    }

    [Test]
    public void BuildSummaryHtml_PendingImport_DoesNotAddAlreadyImportedSuffix()
    {
        var model = new ResourceChangeModel
        {
            Address = "azurerm_storage_account.legacy",
            ModuleAddress = string.Empty,
            Type = "azurerm_storage_account",
            Name = "legacy",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = ActionIcons.NoOp,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            ImportId = "legacy-import"
        };

        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        summary.Should().Contain($"📥{NonBreakingSpace}*Imported*")
            .And.NotContain($"⚠️{NonBreakingSpace}*already imported*");
    }

    [Test]
    public void BuildSummaryHtml_RefactoringIcons_UseNonBreakingSpaces()
    {
        // Arrange
        var model = new ResourceChangeModel
        {
            Address = "azurerm_virtual_network.hub",
            ModuleAddress = string.Empty,
            Type = "azurerm_virtual_network",
            Name = "hub",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = ActionIcons.NoOp,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            ImportId = "import-id",
            MovedFromAddress = "module.old.azurerm_virtual_network.hub",
            IsImportAlreadyApplied = true,
            IsMoveAlreadyApplied = true
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().Contain($"📥{NonBreakingSpace}*Imported*")
            .And.Contain($"🔀{NonBreakingSpace}*Moved from*")
            .And.Contain($"⚠️{NonBreakingSpace}*already imported*")
            .And.Contain($"⚠️{NonBreakingSpace}*already moved*");
    }

    [Test]
    public void BuildSummaryHtml_UpdateWithoutContextAttributes_OmitsEmptySeparatorSegment()
    {
        // Arrange
        var model = new ResourceChangeModel
        {
            Address = "azuredevops_group_membership.rotate_approvers",
            ModuleAddress = string.Empty,
            Type = "azuredevops_group_membership",
            Name = "rotate_approvers",
            ProviderName = "provider",
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            ChangedAttributesSummary = "1 🔧 members"
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().EndWith("</b> — 1 🔧 members")
            .And.NotContain("— |");
    }

    [Test]
    public void BuildSummaryHtml_MovedUpdateWithoutContextAttributes_SeparatesChangesFromRefactoringContext()
    {
        // Arrange
        var model = new ResourceChangeModel
        {
            Address = "azurerm_storage_account.data",
            ModuleAddress = string.Empty,
            Type = "azurerm_storage_account",
            Name = "data",
            ProviderName = "provider",
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            MovedFromAddress = "azurerm_storage_account.old",
            ChangedAttributesSummary = "1 🔧 tags.note"
        };

        // Act
        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        // Assert
        summary.Should().EndWith("</code> | 1 🔧 tags.note");
    }

    [Test]
    public void BuildSummaryHtml_IdentityImportWithoutImportId_IncludesImportedAnnotation()
    {
        var model = new ResourceChangeModel
        {
            Address = "aws_s3_bucket.by_identity",
            ModuleAddress = string.Empty,
            Type = "aws_s3_bucket",
            Name = "by_identity",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = ActionIcons.NoOp,
            AttributeChanges = [],
            AfterJson = new Dictionary<string, object?>(),
            IsImported = true,
            ImportIdentityDetails = "Identity: bucket=`my-bucket`"
        };

        var summary = ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);

        summary.Should().Contain($"📥{NonBreakingSpace}*Imported*");
    }
}
