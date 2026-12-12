using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureRM;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Integration tests for the <c>--ignore-azure-id-case-changes</c> feature in <see cref="ReportModelBuilder"/>.
/// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
/// </summary>
/// <remarks>
/// These tests use <c>azurerm-case-only-ids-plan.json</c> which contains:
/// - <c>azurerm_role_assignment.casing_only</c>: two attributes that differ only in Azure ID casing.
/// - <c>azurerm_role_assignment.mixed_changes</c>: one Azure ID casing change + one genuine change.
/// - <c>azurerm_key_vault.null_before</c>: null before value.
/// - <c>azurerm_key_vault.null_after</c>: null after value.
/// - <c>azurerm_key_vault.numeric_change</c>: numeric attribute change.
/// - <c>azurerm_key_vault.unchanged</c>: ordinal-equal value.
/// - <c>azurerm_role_assignment.display_name_casing</c>: non-Azure-ID casing change.
/// - <c>random_string.non_azurerm</c>: Azure-ID-shaped value in a non-azurerm provider.
/// </remarks>
[Category("Unit")]
public class ReportModelBuilderIgnoreAzureIdCaseChangesTests
{
    private readonly TerraformPlanParser _parser = new();
    private readonly string _planJson = File.ReadAllText("TestData/azurerm-case-only-ids-plan.json");

    /// <summary>
    /// Creates a <see cref="ReportModelBuilder"/> with the AzureRM filter registry wired up.
    /// </summary>
    /// <param name="ignoreCaseChanges">Whether to enable the case-insensitive filter.</param>
    /// <param name="showUnchangedValues">Whether to include unchanged values.</param>
    private static ReportModelBuilder CreateBuilder(
        bool ignoreCaseChanges = false,
        bool showUnchangedValues = false)
    {
        var filterRegistry = new AttributeChangeFilterRegistry();
        var azureRmModule = new AzureRMModule(
            largeValueFormat: LargeValueFormat.InlineDiff,
            principalMapper: new NullPrincipalMapper());
        azureRmModule.RegisterAttributeChangeFilters(filterRegistry);

        return new ReportModelBuilder(
            options: new ReportModelBuilderOptions(IgnoreAzureIdCaseChanges: ignoreCaseChanges, ShowUnchangedValues: showUnchangedValues),
            services: new ReportModelBuilderServices(AttributeChangeFilterRegistry: filterRegistry));
    }

    // -------------------------------------------------------------------------
    // TC-01: Flag absent → casing-only rows are shown (no regression).
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-01: ignoreCaseChanges: false → Azure ID casing-only rows are present in AttributeChanges.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesFalse_IncludesCasingOnlyRows()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: false);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_role_assignment.casing_only");
        var attributeNames = resource.AttributeChanges.Select(a => a.Name).ToList();

        attributeNames.Should().Contain("scope",
            "the casing-only row should be shown when flag is absent");
        attributeNames.Should().Contain("role_definition_id",
            "the casing-only row should be shown when flag is absent");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-02: Flag active + all-casing resource → resource is suppressed entirely.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-02: ignoreCaseChanges: true on resource with only Azure ID casing differences → resource not rendered.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_AllAzureIdCasingOnly_ResourceSuppressed()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.FirstOrDefault(c => c.Address == "azurerm_role_assignment.casing_only");
        resource.Should().BeNull(
            "a resource whose only changes are Azure ID casing differences should be completely suppressed from display");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-03: Mixed changes → only genuine change retained.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-03: ignoreCaseChanges: true on mixed resource → display_name present, scope absent.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_MixedChanges_RetainsGenuineChanges()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_role_assignment.mixed_changes");
        var attributeNames = resource.AttributeChanges.Select(a => a.Name).ToList();

        attributeNames.Should().Contain("display_name",
            "genuine content change should be retained");
        attributeNames.Should().NotContain("scope",
            "Azure ID casing-only change should be suppressed");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-04: Null before value → row shown (not suppressed).
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-04: Null before value → tenant_id row is present even with flag active.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_NullBeforeValue_RowIsShown()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_key_vault.null_before");
        var attributeNames = resource.AttributeChanges.Select(a => a.Name).ToList();

        attributeNames.Should().Contain("tenant_id",
            "null before value should not be suppressed by the case filter");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-05: Null after value → row shown.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-05: Null after value → tenant_id row is present.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_NullAfterValue_RowIsShown()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_key_vault.null_after");
        var attributeNames = resource.AttributeChanges.Select(a => a.Name).ToList();

        attributeNames.Should().Contain("tenant_id",
            "null after value should not be suppressed by the case filter");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-06: Numeric attribute change → row shown.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-06: Numeric attribute change → soft_delete_retention_days row is present.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_NumericAttributeChange_RowIsShown()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_key_vault.numeric_change");
        var attributeNames = resource.AttributeChanges.Select(a => a.Name).ToList();

        attributeNames.Should().Contain("soft_delete_retention_days",
            "numeric changes should never be suppressed by the case filter");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-07: --ignore-azure-id-case-changes + --show-unchanged-values interaction.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-07: ignoreCaseChanges: true AND showUnchangedValues: true → Azure ID casing rows absent;
    /// ordinal-equal rows present; genuine changes present.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_AndShowUnchangedValues_CasingRowsStillSuppressed()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true, showUnchangedValues: true);

        // Act
        var model = builder.Build(plan);

        // Assert: casing-only resource is suppressed entirely (not rendered at all)
        var casingOnly = model.Changes.FirstOrDefault(c => c.Address == "azurerm_role_assignment.casing_only");
        casingOnly.Should().BeNull(
            "resource with only Azure ID casing changes must be suppressed from display even with --show-unchanged-values active");

        // Assert: genuine change is retained
        var mixed = model.Changes.First(c => c.Address == "azurerm_role_assignment.mixed_changes");
        mixed.AttributeChanges.Select(a => a.Name).Should().Contain("display_name",
            "genuine content changes must be visible");

        // Assert: ordinal-equal rows are shown (showUnchangedValues: true)
        var unchanged = model.Changes.First(c => c.Address == "azurerm_key_vault.unchanged");
        unchanged.AttributeChanges.Select(a => a.Name).Should().Contain("name",
            "ordinal-equal rows should be shown when --show-unchanged-values is active");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-11: Model.IgnoreAzureIdCaseChanges reflects flag value.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-11: Default build (no flag) → model.IgnoreAzureIdCaseChanges is true (default is on).
    /// </summary>
    [Test]
    public async Task Build_Default_IgnoreAzureIdCaseChangesTrueInModel()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = new ReportModelBuilder(); // no ignoreCaseChanges arg

        // Act
        var model = builder.Build(plan);

        // Assert
        model.IgnoreAzureIdCaseChanges.Should().BeTrue(
            "default builder should have IgnoreAzureIdCaseChanges = true");

        await Task.CompletedTask;
    }

    /// <summary>
    /// TC-12: ignoreCaseChanges: true → model.IgnoreAzureIdCaseChanges is true.
    /// </summary>
    [Test]
    public async Task Build_WithIgnoreAzureIdCaseChangesTrue_ModelReflectsFlag()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        model.IgnoreAzureIdCaseChanges.Should().BeTrue(
            "model should reflect the flag value set in the builder");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-13: Ordinal-equal value absent when showUnchangedValues: false.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-13: Ordinal-equal value in azurerm_key_vault.unchanged absent when showUnchangedValues: false.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_OrdinallyEqualValues_BehavesLikeUnchanged()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true, showUnchangedValues: false);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.FirstOrDefault(c => c.Address == "azurerm_key_vault.unchanged");
        // The resource may appear as no-op and be filtered out of displayChanges,
        // or if it appears its attribute changes should be empty.
        if (resource is not null)
        {
            resource.AttributeChanges.Select(a => a.Name).Should().NotContain("name",
                "ordinal-equal values should be hidden when showUnchangedValues is false");
        }

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-14: Model flag ignore_azure_id_case_changes is true when flag active.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-14: <see cref="ReportModel.IgnoreAzureIdCaseChanges"/> is true when the flag is active.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_ModelFlagIsTrue()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);
        var model = builder.Build(plan);

        // Assert
        model.IgnoreAzureIdCaseChanges.Should().BeTrue(
            "the model flag must be true when ignore-case filtering is enabled");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-15: Non-Azure-ID string casing change is NOT suppressed.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-15: display_name "MyApp" → "myapp" (non-Azure-ID, casing-only) → row is shown.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_NonAzureIdStringCasingChange_RowIsShown()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "azurerm_role_assignment.display_name_casing");
        resource.AttributeChanges.Select(a => a.Name).Should().Contain("display_name",
            "non-Azure-ID casing changes must NOT be suppressed");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-16: Non-azurerm provider rows are NOT filtered.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-16: random_string.non_azurerm has Azure-ID-shaped values but a non-azurerm provider → row shown.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_NonAzureRmProvider_RowIsShown()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        var resource = model.Changes.First(c => c.Address == "random_string.non_azurerm");
        resource.AttributeChanges.Select(a => a.Name).Should().Contain("result",
            "Azure-ID-shaped values in a non-azurerm provider must NOT be suppressed");

        await Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // TC-17: FilteredResourceCount reflects the number of suppressed resources.
    // -------------------------------------------------------------------------

    /// <summary>
    /// TC-17: ignoreCaseChanges: true → FilteredResourceCount is non-zero when resources are suppressed.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_FilteredResourceCountIsNonZero()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);

        // Act
        var model = builder.Build(plan);

        // Assert
        model.FilteredResourceCount.Should().BeGreaterThan(0,
            "at least one resource (casing_only) should be suppressed and counted");

        await Task.CompletedTask;
    }

    /// <summary>
    /// TC-18: ignoreCaseChanges: false → FilteredResourceCount may be non-zero if update resources
    /// have no attribute changes (e.g., all-equal values), but the note must not appear in that case.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesFalse_FilteredResourceCountNotShownInNote()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: false);

        // Act
        var model = builder.Build(plan);
        // Assert: when the flag is off, ignore-case filter metadata must be disabled.
        model.IgnoreAzureIdCaseChanges.Should().BeFalse(
            "ignore_azure_id_case_changes must be false so the filter note condition is suppressed");

        await Task.CompletedTask;
    }

    /// <summary>
    /// TC-19: Model filtered_resource_count reflects the number of suppressed resources.
    /// </summary>
    [Test]
    public async Task Build_IgnoreAzureIdCaseChangesTrue_FilteredResourceCountSet()
    {
        // Arrange
        var plan = _parser.Parse(_planJson);
        var builder = CreateBuilder(ignoreCaseChanges: true);
        var model = builder.Build(plan);

        // Assert
        model.FilteredResourceCount.Should().BeGreaterThan(0,
            "filtered_resource_count must be populated when resources are suppressed by the filter");

        await Task.CompletedTask;
    }

    /// <summary>
    /// Verifies that a casing-only update which also carries an unchanged attribute remains suppressed when both
    /// <c>--ignore-azure-id-case-changes</c> and <c>--show-unchanged-values</c> are active (Issue 169 F4).
    /// </summary>
    [Test]
    public void Build_IgnoreAzureIdCaseChangesTrue_AndShowUnchangedValues_WithUnchangedAttribute_ResourceSuppressed()
    {
        const string json = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azurerm_role_assignment.casing_with_name",
                  "mode": "managed",
                  "type": "azurerm_role_assignment",
                  "name": "casing_with_name",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": {
                    "actions": ["update"],
                    "before": {
                      "name": "stable-name",
                      "scope": "/subscriptions/ABC123/resourceGroups/my-rg"
                    },
                    "after": {
                      "name": "stable-name",
                      "scope": "/subscriptions/abc123/resourceGroups/my-rg"
                    },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """;

        var model = CreateBuilder(ignoreCaseChanges: true, showUnchangedValues: true).Build(_parser.Parse(json));

        model.Changes.Should().BeEmpty();
        model.FilteredResourceCount.Should().Be(1);
        model.HasActionableChanges.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that an unfiltered empty update resource (zero changed rows, zero suppressed rows) remains visible
    /// without incrementing <see cref="ReportModel.FilteredResourceCount"/> (Issue 169 F4).
    /// </summary>
    [Test]
    public void Build_UnfilteredEmptyUpdate_RemainsVisibleAndDoesNotIncrementFilteredResourceCount()
    {
        const string json = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "null_resource.empty_update",
                  "mode": "managed",
                  "type": "null_resource",
                  "name": "empty_update",
                  "provider_name": "registry.terraform.io/hashicorp/null",
                  "change": {
                    "actions": ["update"],
                    "before": { "x": "same" },
                    "after": { "x": "same" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """;

        var model = CreateBuilder(ignoreCaseChanges: true, showUnchangedValues: false).Build(_parser.Parse(json));

        model.Changes.Should().ContainSingle(c => c.Address == "null_resource.empty_update");
        model.FilteredResourceCount.Should().Be(0);
        model.HasActionableChanges.Should().BeTrue();
    }
}
