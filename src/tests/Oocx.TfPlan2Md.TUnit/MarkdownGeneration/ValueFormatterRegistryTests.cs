using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Reporting.Values;
using Oocx.TfPlan2Md.Tests.TestSupport;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Tests the typed registries for value formatting and icon resolution.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
public class ValueFormatterRegistryTests
{
    /// <summary>
    /// Ensures value formatters fall back until a formatter handles the context.
    /// </summary>
    [Test]
    public void ValueFormatterRegistry_TryFormat_UsesFirstNonNullFormatter()
    {
        var registry = new ValueFormatterRegistry();
        registry.Register(new MatchPattern(null, null, null, null), new NullFormatter());
        registry.Register(new MatchPattern(null, null, null, null), new FixedFormatter("formatted"));

        var result = registry.TryFormatTable(new ServiceResolutionContext("provider", "resource", "attribute", "value"));

        result.Should().Be("formatted");
    }

    /// <summary>
    /// Verifies that a mapped single-line descriptor exceeding 100 characters shows just its display value in the
    /// attribute table and the display value with the descriptor in <c>Large values</c>.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/667; docs/features/163-complete-attribute-rendering/specification.md (F2a).
    /// </summary>
    [Test]
    public void FormatLongSingleLineDescriptor_Exceeds100Chars_ShowsDisplayValueInTableAndDescriptorInLargeValues()
    {
        const string mappedSvcDescriptor = "svc.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiOkJ1aWxkOjExMTExMTExLTIyMjItMzMzMy00NDQ0LTU1NTU1NTU1NTU1NQ";
        var module = new AzureDevOpsModule(
            azdoUserMapper: new AzdoUserMapper(
                new Dictionary<string, string>
                {
                    [mappedSvcDescriptor] = "Project Collection Build Service"
                }.ToFrozenDictionary(),
                diagnostics: null));

        var registry = new ProviderRegistry();
        registry.RegisterProvider(module);
        var contributions = registry.CreateContributionSet();
        var valueFormatterRegistry = contributions.CreateValueFormatterRegistry();

        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azuredevops_group_membership.build",
              "mode": "managed",
              "type": "azuredevops_group_membership",
              "name": "build",
              "provider_name": "registry.terraform.io/microsoft/azuredevops",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "user": "{{mappedSvcDescriptor}}"
                },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(planJson);
        var model = new ReportModelBuilder(
            services: new ReportModelBuilderServices(
                ProviderRegistry: registry,
                ProviderContributions: contributions)).Build(plan);
        var markdown = new MarkdownRenderer(
            providerRegistry: registry,
            providerContributions: contributions).Render(model);

        mappedSvcDescriptor.Length.Should().BeGreaterThan(100);
        var user = model.Changes.Single().AttributeChanges.Single(a => a.Name == "user");
        user.IsLarge.Should().BeTrue();
        user.HasCompactDisplay.Should().BeTrue();
        valueFormatterRegistry.TryFormatTable(new ServiceResolutionContext("azuredevops", "azuredevops_group_membership", "user", mappedSvcDescriptor))
            .Should().Be($"`👤\u00A0Project Collection Build Service ({mappedSvcDescriptor})`");
        markdown.Should().Contain("| user | `👤\u00A0Project Collection Build Service` |");
        markdown.Should().Contain("Large values: user");
        markdown.Should().Contain($"👤\u00A0Project Collection Build Service ({mappedSvcDescriptor})");
    }

    /// <summary>
    /// Verifies that a value handled by a formatter without a separate display value has no display value, so long
    /// formatted values such as readable resource IDs keep their placement.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2a).
    /// </summary>
    [Test]
    public void TryFormatDisplayValue_HandlingFormatterWithoutDisplayValue_ReturnsNull()
    {
        var registry = new ValueFormatterRegistry();
        registry.Register(new MatchPattern(null, null, null, null), new NullFormatter());
        registry.Register(new MatchPattern(null, null, null, null), new FixedFormatter("formatted"));

        var result = registry.TryFormatDisplayValue(new ServiceResolutionContext("provider", "resource", "attribute", "value"));

        result.Should().BeNull();
    }

    /// <summary>
    /// Ensures icon providers fall back until a provider handles the context.
    /// </summary>
    [Test]
    public void IconProviderRegistry_TryGetIcon_UsesFirstNonNullProvider()
    {
        var registry = new IconProviderRegistry();
        registry.Register(new MatchPattern(null, null, null, null), new NullIconProvider());
        registry.Register(new MatchPattern(null, null, null, null), new FixedIconProvider("icon"));

        var result = registry.TryGetIcon(new ServiceResolutionContext("provider", "resource", "attribute", "value"));

        result.Should().Be("icon");
    }

    /// <summary>
    /// Formatter that always declines to handle the context.
    /// </summary>
    private sealed class NullFormatter : IValueFormatter
    {
        /// <summary>
        /// Returns null to signal fallback behavior.
        /// </summary>
        /// <param name="context">The resolution context to evaluate.</param>
        /// <returns>Always null.</returns>
        public DisplayValue? TryFormat(ServiceResolutionContext context)
        {
            return null;
        }
    }

    /// <summary>
    /// Formatter that returns a fixed formatted value.
    /// </summary>
    private sealed class FixedFormatter : IValueFormatter
    {
        /// <summary>
        /// The formatted value to return.
        /// </summary>
        private readonly string _formatted;

        /// <summary>
        /// Initializes a new instance of the <see cref="FixedFormatter"/> class.
        /// </summary>
        /// <param name="formatted">The formatted value to return.</param>
        public FixedFormatter(string formatted)
        {
            _formatted = formatted;
        }

        /// <summary>
        /// Returns the fixed formatted value.
        /// </summary>
        /// <param name="context">The resolution context to evaluate.</param>
        /// <returns>The formatted value.</returns>
        public DisplayValue? TryFormat(ServiceResolutionContext context)
        {
            return DisplayValues.Of(_formatted);
        }
    }

    /// <summary>
    /// Icon provider that always declines to handle the context.
    /// </summary>
    private sealed class NullIconProvider : IIconProvider
    {
        /// <summary>
        /// Returns null to signal fallback behavior.
        /// </summary>
        /// <param name="context">The resolution context to evaluate.</param>
        /// <returns>Always null.</returns>
        public string? TryGetIcon(ServiceResolutionContext context)
        {
            return null;
        }
    }

    /// <summary>
    /// Icon provider that returns a fixed icon value.
    /// </summary>
    private sealed class FixedIconProvider : IIconProvider
    {
        /// <summary>
        /// The icon value to return.
        /// </summary>
        private readonly string _icon;

        /// <summary>
        /// Initializes a new instance of the <see cref="FixedIconProvider"/> class.
        /// </summary>
        /// <param name="icon">The icon value to return.</param>
        public FixedIconProvider(string icon)
        {
            _icon = icon;
        }

        /// <summary>
        /// Returns the fixed icon value.
        /// </summary>
        /// <param name="context">The resolution context to evaluate.</param>
        /// <returns>The icon value.</returns>
        public string? TryGetIcon(ServiceResolutionContext context)
        {
            return _icon;
        }
    }
}
