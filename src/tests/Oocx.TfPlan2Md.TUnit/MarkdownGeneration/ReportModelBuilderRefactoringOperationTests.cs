using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Regression tests for refactoring operations after the report-pipeline extraction.
/// Related feature: docs/features/110-refactoring-opportunities/specification.md.
/// </summary>
public class ReportModelBuilderRefactoringOperationTests
{
    private const string ManagedMode = "managed";
    private const string ProviderName = "provider";

    private readonly TerraformPlanParser _parser = new();

    [Test]
    public void Build_NoRefactoring_RefactoringOperationsIsEmpty()
    {
        var plan = _parser.Parse(File.ReadAllText("TestData/minimal-plan.json"));

        var model = new ReportModelBuilder().Build(plan);

        model.RefactoringOperations.Should().BeEmpty();
    }

    [Test]
    public void Build_NoOpImport_IncludesChangeAndMarksAsReady()
    {
        var plan = _parser.Parse(File.ReadAllText("TestData/no-op-import.json"));

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.NoOp);
        change.ImportId.Should().NotBeNull();
        change.IsImportAlreadyApplied.Should().BeFalse();

        var operation = model.RefactoringOperations.Should().ContainSingle().Subject;
        operation.Operation.Should().Be("Import");
        operation.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_RefactoringOperations_SortsImportsBeforeMovesAndWarningsFirst()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            new List<ResourceChange>
            {
                new(
                    "type.move.ready",
                    null,
                    ManagedMode,
                    "type",
                    "move-ready",
                    ProviderName,
                    new Change([TerraformActions.Create]),
                    PreviousAddress: "module.old.type.move-ready"),
                new(
                    "type.import.ready",
                    null,
                    ManagedMode,
                    "type",
                    "import-ready",
                    ProviderName,
                    new Change([TerraformActions.Create]) { Importing = new Importing { Id = "id-ready" } }),
                new(
                    "type.import.noop",
                    null,
                    ManagedMode,
                    "type",
                    "import-noop",
                    ProviderName,
                    new Change([TerraformActions.NoOp]) { Importing = new Importing { Id = "id-noop" } }),
                new(
                    "type.move.noop",
                    null,
                    ManagedMode,
                    "type",
                    "move-noop",
                    ProviderName,
                    new Change([TerraformActions.NoOp]),
                    PreviousAddress: "module.old.type.move-noop")
            });

        var model = new ReportModelBuilder().Build(plan);

        model.RefactoringOperations
            .Select(operation => $"{operation.Operation}:{operation.Status}:{operation.Address}")
            .Should()
            .Equal(
                "Import:Ready:type.import.noop",
                "Import:Ready:type.import.ready",
                "Move:Ready:type.move.noop",
                "Move:Ready:type.move.ready");
    }

    [Test]
    public void Build_ReadImport_IncludesChangeAndMarksAsReady()
    {
        var plan = _parser.Parse(File.ReadAllText("TestData/read-import.json"));

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.Read);
        change.ImportId.Should().NotBeNull();
        change.IsImportAlreadyApplied.Should().BeFalse();

        var operation = model.RefactoringOperations.Should().ContainSingle().Subject;
        operation.Operation.Should().Be("Import");
        operation.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_ImportWithReadAction_ActionIsRead()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            [
                new(
                    "azurerm_storage_account.test",
                    null,
                    ManagedMode,
                    "azurerm_storage_account",
                    "test",
                    ProviderName,
                    new Change([TerraformActions.Read]) { Importing = new Importing { Id = "test-id" } })
            ]);

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.Read);
        change.IsImportAlreadyApplied.Should().BeFalse();
    }

    [Test]
    public void Build_ImportWithCreateAction_MarksAsReady()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            [
                new(
                    "azurerm_storage_account.test",
                    null,
                    ManagedMode,
                    "azurerm_storage_account",
                    "test",
                    ProviderName,
                    new Change([TerraformActions.Create]) { Importing = new Importing { Id = "test-id" } })
            ]);

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.Create);
        change.IsImportAlreadyApplied.Should().BeFalse();
        model.RefactoringOperations.Should().ContainSingle().Which.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_ImportWithUpdateAction_MarksAsReady()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            [
                new(
                    "azurerm_storage_account.test",
                    null,
                    ManagedMode,
                    "azurerm_storage_account",
                    "test",
                    ProviderName,
                    new Change([TerraformActions.Update]) { Importing = new Importing { Id = "test-id" } })
            ]);

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.Update);
        change.IsImportAlreadyApplied.Should().BeFalse();
        model.RefactoringOperations.Should().ContainSingle().Which.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_ImportWithNoOpAction_MarksAsReady()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            [
                new(
                    "azurerm_storage_account.test",
                    null,
                    ManagedMode,
                    "azurerm_storage_account",
                    "test",
                    ProviderName,
                    new Change([TerraformActions.NoOp]) { Importing = new Importing { Id = "test-id" } })
            ]);

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.NoOp);
        change.IsImportAlreadyApplied.Should().BeFalse();
        model.RefactoringOperations.Should().ContainSingle().Which.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_MoveWithReadAction_MarksAsReady()
    {
        var plan = new TerraformPlan(
            "1.0",
            "1.0",
            [
                new(
                    "azurerm_storage_account.test",
                    null,
                    ManagedMode,
                    "azurerm_storage_account",
                    "test",
                    ProviderName,
                    new Change([TerraformActions.Read]),
                    PreviousAddress: "azurerm_storage_account.old")
            ]);

        var model = new ReportModelBuilder().Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.Read);
        change.IsMoveAlreadyApplied.Should().BeFalse();

        var operation = model.RefactoringOperations.Should().ContainSingle().Subject;
        operation.Operation.Should().Be("Move");
        operation.Status.Should().Be("Ready");
    }

    [Test]
    public void Build_MoveWithNoOpAction_MarksAsReadyAndKeepsTotalZero()
    {
        const string planJson = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azurerm_virtual_network.migrated",
                  "previous_address": "module.legacy.azurerm_virtual_network.main",
                  "mode": "managed",
                  "type": "azurerm_virtual_network",
                  "name": "migrated",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": {
                    "actions": ["no-op"],
                    "before": { "name": "vnet-legacy" },
                    "after": { "name": "vnet-legacy" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """;

        var plan = _parser.Parse(planJson);
        var model = new ReportModelBuilder().Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.NoOp);
        change.IsMoveAlreadyApplied.Should().BeFalse();

        model.Summary.Moves.Count.Should().Be(1);
        model.Summary.Total.Should().Be(0);
        model.HasActionableChanges.Should().BeFalse();

        var operation = model.RefactoringOperations.Should().ContainSingle().Subject;
        operation.Operation.Should().Be("Move");
        operation.Status.Should().Be("Ready");

        markdown.Should().Contain("## Refactoring Summary")
            .And.Contain("🔀\u00A0*Moved from* <code>module.legacy.azurerm_virtual_network.main</code>")
            .And.Contain("✅\u00A0Ready")
            .And.NotContain("already moved")
            .And.NotContain("Already moved");
    }

    [Test]
    public void Build_NoOpIdentityImport_IncludesChangeRendersIdentityAndKeepsTotalZero()
    {
        const string planJson = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "aws_s3_bucket.by_identity",
                  "mode": "managed",
                  "type": "aws_s3_bucket",
                  "name": "by_identity",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["no-op"],
                    "before": { "bucket": "my-bucket" },
                    "after": { "bucket": "my-bucket" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false,
                    "importing": {
                      "identity": {
                        "bucket": "my-bucket",
                        "account_id": "123456789012"
                      }
                    }
                  }
                }
              ]
            }
            """;

        var plan = _parser.Parse(planJson);
        var model = new ReportModelBuilder().Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Summary.Imports.Count.Should().Be(1);
        model.Summary.Total.Should().Be(0);
        model.HasActionableChanges.Should().BeFalse();

        var change = model.Changes.Should().ContainSingle().Subject;
        change.Action.Should().Be(TerraformActions.NoOp);
        change.IsImportAlreadyApplied.Should().BeFalse();

        var operation = model.RefactoringOperations.Should().ContainSingle().Subject;
        operation.Operation.Should().Be("Import");
        operation.Status.Should().Be("Ready");

        markdown.Should().Contain("📥\u00A0Import")
            .And.Contain("📥\u00A0*Imported*")
            .And.Contain("## Refactoring Summary")
            .And.Contain("Identity: bucket=`my-bucket`, account_id=`123456789012`")
            .And.Contain("✅\u00A0Ready");
    }

    [Test]
    [Arguments("no-op")]
    [Arguments("create")]
    public void Build_ImportUnknown_IncludesChangeAndRendersKnownAfterApply(string action)
    {
        var planJson = $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "aws_s3_bucket.computed_import",
                  "mode": "managed",
                  "type": "aws_s3_bucket",
                  "name": "computed_import",
                  "provider_name": "registry.terraform.io/hashicorp/aws",
                  "change": {
                    "actions": ["{{action}}"],
                    "before": null,
                    "after": { "bucket": "planned-bucket" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false,
                    "importing": {
                      "unknown": true
                    }
                  }
                }
              ]
            }
            """;

        var plan = _parser.Parse(planJson);
        var model = new ReportModelBuilder().Build(plan);
        var markdown = new MarkdownRenderer().Render(model);

        model.Summary.Imports.Count.Should().Be(1);
        model.Changes.Should().ContainSingle();
        model.RefactoringOperations.Should().ContainSingle().Which.Status.Should().Be("Ready");

        markdown.Should().Contain("📥\u00A0*Imported*")
            .And.Contain("## Refactoring Summary")
            .And.Contain("(known after apply)")
            .And.Contain("✅\u00A0Ready");
    }
}
