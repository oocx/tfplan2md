using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using Oocx.TfPlan2Md.Tests.TestSupport;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Tests for API Management named value factory summary and sensitivity overrides.
/// </summary>
public class AzureRMApimNamedValueFactoryTests
{
    private const string Nbsp = "\u00A0";
    private const string CreateAction = "create";
    private const string ValueAttributeName = "value";
    private const string SensitivePlaceholder = "(sensitive)";

    /// <summary>
    /// Verifies named value summaries include api_management_name.
    /// </summary>
    [Test]
    public void ApplyViewModel_SetsNamedValueSummaryHtml()
    {
        var afterDocument = JsonDocument.Parse("{\"name\":\"IDP-WEB-CLIENT-ID\",\"api_management_name\":\"apim-demo\",\"resource_group_name\":\"rg-apim\"}");
        var change = new Change(
            [CreateAction],
            null,
            afterDocument.RootElement,
            null,
            null,
            null);
        var resourceChange = new ResourceChange(
            "azurerm_api_management_named_value.this",
            null,
            "managed",
            "azurerm_api_management_named_value",
            "this",
            "azurerm",
            change);
        var model = new ResourceChangeModel
        {
            Address = resourceChange.Address,
            BeforeJson = resourceChange.Change.Before,
            AfterJson = resourceChange.Change.After,
            ModuleAddress = resourceChange.ModuleAddress,
            Type = resourceChange.Type,
            Name = resourceChange.Name,
            ProviderName = resourceChange.ProviderName,
            Action = CreateAction,
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = []
        };
        var factory = new AzureRMApimNamedValueFactory();

        factory.ApplyViewModel(new ApplyViewModelContext(model, resourceChange, "create", model.AttributeChanges, new NullPrincipalMapper(), null));

        model.SummaryHtml.Should().Be(
            $"{ActionIcons.Add}{Nbsp}azurerm_api_management_named_value <b><code>this</code></b> — <code>🆔{Nbsp}IDP-WEB-CLIENT-ID</code> <code>apim-demo</code> in <code>📁{Nbsp}rg-apim</code>");
    }

    /// <summary>
    /// Verifies named value secret=false exposes the real value even when Terraform marks it sensitive.
    /// </summary>
    [Test]
    public void ApplyViewModel_WhenSecretFalse_UnmasksValue()
    {
        var afterDocument = JsonDocument.Parse("{\"secret\":false,\"value\":\"https://example.com\"}");
        var change = new Change(
            [CreateAction],
            null,
            afterDocument.RootElement,
            null,
            null,
            null);
        var resourceChange = new ResourceChange(
            "azurerm_api_management_named_value.client_id",
            null,
            "managed",
            "azurerm_api_management_named_value",
            "client_id",
            "azurerm",
            change);
        var model = new ResourceChangeModel
        {
            Address = resourceChange.Address,
            BeforeJson = resourceChange.Change.Before,
            AfterJson = resourceChange.Change.After,
            ModuleAddress = resourceChange.ModuleAddress,
            Type = resourceChange.Type,
            Name = resourceChange.Name,
            ProviderName = resourceChange.ProviderName,
            Action = CreateAction,
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new()
                {
                    Name = ValueAttributeName,
                    Before = SensitivePlaceholder,
                    After = SensitivePlaceholder,
                    IsSensitive = true,
                    IsLarge = false
                }
            }
        };
        var factory = new AzureRMApimNamedValueFactory();

        factory.ApplyViewModel(new ApplyViewModelContext(model, resourceChange, CreateAction, model.AttributeChanges, new NullPrincipalMapper(), null));

        var valueChange = model.AttributeChanges.Single(item => item.Name == ValueAttributeName);
        valueChange.IsSensitive.Should().BeFalse();
        valueChange.After.Should().Be("https://example.com");
        valueChange.Before.Should().BeNull();
    }

    /// <summary>
    /// Verifies named value secret=true retains the masked value.
    /// </summary>
    [Test]
    public void ApplyViewModel_WhenSecretTrue_KeepsMaskedValue()
    {
        var afterDocument = JsonDocument.Parse("{\"secret\":true,\"value\":\"super-secret\"}");
        var change = new Change(
            [CreateAction],
            null,
            afterDocument.RootElement,
            null,
            null,
            null);
        var resourceChange = new ResourceChange(
            "azurerm_api_management_named_value.secret",
            null,
            "managed",
            "azurerm_api_management_named_value",
            "secret",
            "azurerm",
            change);
        var model = new ResourceChangeModel
        {
            Address = resourceChange.Address,
            BeforeJson = resourceChange.Change.Before,
            AfterJson = resourceChange.Change.After,
            ModuleAddress = resourceChange.ModuleAddress,
            Type = resourceChange.Type,
            Name = resourceChange.Name,
            ProviderName = resourceChange.ProviderName,
            Action = CreateAction,
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new()
                {
                    Name = ValueAttributeName,
                    Before = SensitivePlaceholder,
                    After = SensitivePlaceholder,
                    IsSensitive = true,
                    IsLarge = false
                }
            }
        };
        var factory = new AzureRMApimNamedValueFactory();

        factory.ApplyViewModel(new ApplyViewModelContext(model, resourceChange, CreateAction, model.AttributeChanges, new NullPrincipalMapper(), null));

        var valueChange = model.AttributeChanges.Single(item => item.Name == ValueAttributeName);
        valueChange.IsSensitive.Should().BeTrue();
        valueChange.After.Should().Be(SensitivePlaceholder);
    }

    /// <summary>
    /// Verifies that a non-secret named value exceeding 100 characters stays inline when a formatter resolves it,
    /// while a multiline named value still marks <see cref="AttributeChangeModel.IsLarge"/> true.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/667.
    /// </summary>
    [Test]
    public void ApplyViewModel_LongSingleLineFormattedValueWhenSecretFalse_KeepsIsLargeFalse()
    {
        const string longSingleLineScope = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-apim/providers/Microsoft.KeyVault/vaults/kv-demo-01";
        var inlineModel = BuildAndApplyNamedValue(longSingleLineScope, out var valueFormatterRegistry);
        inlineModel.AttributeChanges.Single(item => item.Name == ValueAttributeName).IsLarge.Should().BeFalse();

        var multilineModel = BuildAndApplyNamedValue("line1\nline2", out _, valueFormatterRegistry);
        multilineModel.AttributeChanges.Single(item => item.Name == ValueAttributeName).IsLarge.Should().BeTrue();
    }

    /// <summary>
    /// Builds and applies <see cref="AzureRMApimNamedValueFactory"/> for an unmasked named value test case.
    /// </summary>
    /// <param name="value">The named value content.</param>
    /// <param name="formatterRegistry">The created or reused formatter registry.</param>
    /// <param name="existingRegistry">Optional existing formatter registry to reuse.</param>
    /// <returns>The updated resource change model.</returns>
    private static ResourceChangeModel BuildAndApplyNamedValue(
        string value,
        out ValueFormatterRegistry formatterRegistry,
        ValueFormatterRegistry? existingRegistry = null)
    {
        formatterRegistry = existingRegistry ?? new ValueFormatterRegistry();
        if (existingRegistry is null)
        {
            formatterRegistry.Register(
                new MatchPattern(null, "azurerm_api_management_named_value", "^value$", null),
                new FixedValueFormatter("`🔑\u00A0kv-demo-01`"));
        }

        var afterDocument = JsonDocument.Parse(JsonSerializer.Serialize(new { secret = false, value }));
        var change = new Change([CreateAction], null, afterDocument.RootElement, null, null, null);
        var resourceChange = new ResourceChange(
            "azurerm_api_management_named_value.endpoint",
            null,
            "managed",
            "azurerm_api_management_named_value",
            "endpoint",
            "azurerm",
            change);
        var model = new ResourceChangeModel
        {
            Address = resourceChange.Address,
            BeforeJson = resourceChange.Change.Before,
            AfterJson = resourceChange.Change.After,
            Type = resourceChange.Type,
            Name = resourceChange.Name,
            ProviderName = resourceChange.ProviderName,
            Action = CreateAction,
            ActionSymbol = ActionIcons.Add,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new()
                {
                    Name = ValueAttributeName,
                    Before = SensitivePlaceholder,
                    After = SensitivePlaceholder,
                    IsSensitive = true,
                    IsLarge = false
                }
            }
        };

        new AzureRMApimNamedValueFactory().ApplyViewModel(new ApplyViewModelContext(
            model,
            resourceChange,
            CreateAction,
            model.AttributeChanges,
            new NullPrincipalMapper(),
            null,
            ValueFormatterRegistry: formatterRegistry));

        return model;
    }

    /// <summary>
    /// Fixed formatter returning a constant formatted output for unit testing.
    /// </summary>
    /// <param name="formatted">The fixed output string.</param>
    private sealed class FixedValueFormatter(string formatted) : IValueFormatter
    {
        /// <inheritdoc />
        public DisplayValue? TryFormat(ServiceResolutionContext context) => DisplayValues.Of(formatted);
    }
}
