using System.Collections.Generic;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzApi;

/// <summary>
/// Unit tests for <see cref="AzApiBodyRenderer"/> formatter-aware large body property rendering.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
public class AzApiBodyRendererTests
{
    /// <summary>
    /// Verifies that large body properties (&gt;200 characters) containing a resolvable Azure Resource ID
    /// apply <see cref="AzureResourceIdFormatter"/> and enriched scope mapping rather than remaining unformatted.
    /// </summary>
    [Test]
    public void WriteLargeBodyProperty_ResolvableScopeOrId_AppliesFormatter()
    {
        const string subscriptionId = "12345678-1234-1234-1234-123456789012";
        const string longResourceId =
            $"/subscriptions/{subscriptionId}/resourceGroups/rg-production-platform-networking-eastus/providers/Microsoft.Network/virtualNetworks/vnet-production-hub-core-eastus-001/subnets/snet-application-workload-tier-eastus-001";

        longResourceId.Length.Should().BeGreaterThan(200);

        var entityMapper = new AzureEntityMapper(
            subscriptions: [new MappingEntry(subscriptionId, "Production Core")],
            managementGroups: [],
            tenants: [],
            diagnosticContext: null);
        var scopeFormatter = new EnrichedAzureScopeFormatter(entityMapper);

        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzApiModule(scopeFormatter: scopeFormatter, entityMapper: entityMapper));
        var contributions = registry.CreateContributionSet();

        var context = new RenderContext(
            showSensitive: false,
            showUnchangedValues: false,
            ignoreAzureIdCaseChanges: false,
            renderTarget: RenderTarget.GitHub,
            detailsDisplayMode: DetailsDisplayMode.Auto,
            valueFormatterRegistry: contributions.CreateValueFormatterRegistry(),
            iconProviderRegistry: contributions.CreateIconProviderRegistry());

        using var bodyDoc = JsonDocument.Parse($$"""
        {
          "properties": {
            "targetSubnetId": "{{longResourceId}}"
          }
        }
        """);

        var writer = new MarkdownWriter();
        AzApiBodyRenderer.RenderCreateDeleteBody(writer, "Body", bodyDoc.RootElement.Clone(), null, context);
        var markdown = writer.Build();

        markdown.Should().Contain("Large body properties");
        markdown.Should().Contain("Production Core (12345678-1234-1234-1234-123456789012)");
        markdown.Should().Contain("snet-application-workload-tier-eastus-001");
        markdown.Should().NotContain("`🆔");
    }
}
