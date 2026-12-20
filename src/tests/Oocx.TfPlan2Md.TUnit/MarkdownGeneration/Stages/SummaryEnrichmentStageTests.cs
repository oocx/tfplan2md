using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Stages;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Stages;

/// <summary>
/// Tests for the explicit summary-enrichment stage.
/// Related feature: docs/features/110-refactoring-opportunities/specification.md.
/// </summary>
public class SummaryEnrichmentStageTests
{
    /// <summary>
    /// Verifies the stage produces the expected per-action summary counts and totals.
    /// </summary>
    [Test]
    public void SummaryEnrichmentStage_Build_ProducesExpectedSummary()
    {
        var stage = new SummaryEnrichmentStage();
        var changes = new List<ResourceChangeModel>
        {
            CreateChange("type_a", "create"),
            CreateChange("type_b", "update"),
            CreateChange("type_c", "unknown"),
            CreateChange("type_d", "delete"),
            CreateChange("type_e", "forget"),
            CreateChange("type_f", "replace"),
            CreateChange("type_g", "no-op")
        };

        var summary = stage.Build(changes);

        summary.ToAdd.Count.Should().Be(1);
        summary.ToChange.Count.Should().Be(2);
        summary.ToDestroy.Count.Should().Be(1);
        summary.ToForget.Count.Should().Be(1);
        summary.ToReplace.Count.Should().Be(1);
        summary.NoOp.Count.Should().Be(1);
        summary.Total.Should().Be(6);
    }

    /// <summary>
    /// Verifies that identity/unknown imports without <c>ImportId</c> count in <c>Imports</c> while no-op moves/imports
    /// do not inflate <c>Total</c> (Issue 169 F5 &amp; F6).
    /// </summary>
    [Test]
    public void SummaryEnrichmentStage_Build_CountsIdentityAndUnknownImportsWithoutInflatingTotal()
    {
        var stage = new SummaryEnrichmentStage();
        var identityImport = new ResourceChangeModel
        {
            Address = "aws_s3_bucket.by_identity",
            ModuleAddress = string.Empty,
            Type = "aws_s3_bucket",
            Name = "by_identity",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = " ",
            AttributeChanges = [],
            IsImported = true,
            ImportIdentityDetails = "Identity: bucket=`my-bucket`"
        };
        var unknownImport = new ResourceChangeModel
        {
            Address = "aws_s3_bucket.unknown",
            ModuleAddress = string.Empty,
            Type = "aws_s3_bucket",
            Name = "unknown",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = " ",
            AttributeChanges = [],
            IsImported = true,
            IsImportUnknown = true
        };
        var pendingMove = new ResourceChangeModel
        {
            Address = "aws_s3_bucket.moved",
            ModuleAddress = string.Empty,
            Type = "aws_s3_bucket",
            Name = "moved",
            ProviderName = "provider",
            Action = "no-op",
            ActionSymbol = " ",
            AttributeChanges = [],
            MovedFromAddress = "aws_s3_bucket.old"
        };

        var summary = stage.Build([identityImport, unknownImport, pendingMove]);

        summary.Imports.Count.Should().Be(2);
        summary.Moves.Count.Should().Be(1);
        summary.NoOp.Count.Should().Be(3);
        summary.Total.Should().Be(0);
    }

    /// <summary>
    /// Creates a minimal resource change model for summary-stage testing.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="action">The Terraform action.</param>
    /// <returns>The test resource change model.</returns>
    private static ResourceChangeModel CreateChange(string type, string action)
    {
        return new ResourceChangeModel
        {
            Address = $"{type}.example",
            ModuleAddress = string.Empty,
            Type = type,
            Name = "example",
            ProviderName = "provider",
            Action = action,
            ActionSymbol = " ",
            AttributeChanges = []
        };
    }
}
