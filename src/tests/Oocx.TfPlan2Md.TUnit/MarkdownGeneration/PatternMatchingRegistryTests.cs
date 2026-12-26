using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Tests the pattern matching registry infrastructure.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
public class PatternMatchingRegistryTests
{
    /// <summary>
    /// Ensures pattern specificity and dimension priority are calculated from non-null patterns.
    /// </summary>
    [Test]
    public void MatchPattern_CalculatesSpecificityAndPriority()
    {
        var pattern = new MatchPattern("^azurerm$", null, null, "^prod$");

        pattern.Specificity.Should().Be(2);
        pattern.DimensionPriority.Should().Be(9);
    }

    /// <summary>
    /// Ensures regex patterns for all dimensions resolve matching services.
    /// </summary>
    [Test]
    public void PatternMatchingRegistry_RegexMatching_ResolvesMatchingServices()
    {
        var registry = new PatternMatchingRegistry<string>();
        registry.Register(new MatchPattern("^azurerm$", "^azurerm_.*$", "^name$", "^prod-.*$"), "match");

        var context = new ServiceResolutionContext("azurerm", "azurerm_resource_group", "name", "prod-core");
        var results = registry.ResolveAll(context);

        results.Should().Equal(new List<string> { "match" });
    }

    /// <summary>
    /// Ensures null patterns act as wildcards for all dimensions.
    /// </summary>
    [Test]
    public void PatternMatchingRegistry_NullPatterns_MatchAll()
    {
        var registry = new PatternMatchingRegistry<string>();
        registry.Register(new MatchPattern(null, null, null, null), "wildcard");

        var context = new ServiceResolutionContext("any", "resource", "attribute", "value");
        var results = registry.ResolveAll(context);

        results.Should().Equal(new List<string> { "wildcard" });
    }

    /// <summary>
    /// Ensures resolution ordering uses specificity, then dimension priority, then registration order.
    /// </summary>
    [Test]
    public void PatternMatchingRegistry_SpecificityResolution_OrdersBySpecificityDimensionAndRegistration()
    {
        var registry = new PatternMatchingRegistry<string>();
        registry.Register(new MatchPattern("^azurerm$", null, null, null), "provider-only");
        registry.Register(new MatchPattern("^azurerm$", null, "^name$", null), "provider-attribute");
        registry.Register(new MatchPattern("^azurerm$", null, null, "^prod$"), "provider-value");
        registry.Register(new MatchPattern("^azurerm$", "^azurerm_resource_group$", "^name$", null), "provider-resource-attribute");
        registry.Register(new MatchPattern("^azurerm$", "^azurerm_resource_group$", "^name$", null), "provider-resource-attribute-2");

        var context = new ServiceResolutionContext("azurerm", "azurerm_resource_group", "name", "prod");
        var results = registry.ResolveAll(context);

        results.Should().Equal(new List<string>
        {
            "provider-resource-attribute",
            "provider-resource-attribute-2",
            "provider-value",
            "provider-attribute",
            "provider-only"
        });
    }

    /// <summary>
    /// Ensures that an answer for one set of names is not given for another one: the registry keeps the services that
    /// match the names of a context, so each name has to be a part of the key.
    /// </summary>
    [Test]
    public void PatternMatchingRegistry_ContextsThatDifferInOneDimension_ResolveTheirOwnServices()
    {
        var registry = new PatternMatchingRegistry<string>();
        registry.Register(new MatchPattern("^azurerm$", "^group$", "^name$", "^prod$"), "all");
        registry.Register(new MatchPattern("^azurerm$", null, null, null), "provider");
        registry.Register(new MatchPattern(null, "^group$", null, null), "type");
        registry.Register(new MatchPattern(null, null, "^name$", null), "attribute");
        registry.Register(new MatchPattern(null, null, null, "^prod$"), "value");

        // Each context is asked twice, so the second answer comes from the kept services.
        for (var round = 0; round < 2; round++)
        {
            registry.ResolveAll(new ServiceResolutionContext("azurerm", "group", "name", "prod")).Should().Equal("all", "value", "attribute", "type", "provider");
            registry.ResolveAll(new ServiceResolutionContext("azuread", "group", "name", "prod")).Should().Equal("value", "attribute", "type");
            registry.ResolveAll(new ServiceResolutionContext(null, "group", "name", "prod")).Should().Equal("value", "attribute", "type");
            registry.ResolveAll(new ServiceResolutionContext("azurerm", "vault", "name", "prod")).Should().Equal("value", "attribute", "provider");
            registry.ResolveAll(new ServiceResolutionContext("azurerm", "group", "size", "prod")).Should().Equal("value", "type", "provider");
            registry.ResolveAll(new ServiceResolutionContext("azurerm", "group", "name", "test")).Should().Equal("attribute", "type", "provider");
            registry.TryResolveFirst(new ServiceResolutionContext("azurerm", "group", "name", "test"), (service, _) => service).Should().Be("attribute");
        }
    }

    /// <summary>
    /// Ensures that a service registered after a resolution is found.
    /// </summary>
    [Test]
    public void PatternMatchingRegistry_RegisterAfterResolve_ResolvesTheNewService()
    {
        var registry = new PatternMatchingRegistry<string>();
        registry.Register(new MatchPattern("^azurerm$", null, null, null), "first");
        var context = new ServiceResolutionContext("azurerm", "group", "name", "prod");
        registry.ResolveAll(context).Should().Equal("first");

        registry.Register(new MatchPattern("^azurerm$", null, "^name$", null), "second");

        registry.ResolveAll(context).Should().Equal("second", "first");
        registry.ResolveAll(new ServiceResolutionContext("azurerm", "group", "size", "prod")).Should().Equal("first");
    }
}
