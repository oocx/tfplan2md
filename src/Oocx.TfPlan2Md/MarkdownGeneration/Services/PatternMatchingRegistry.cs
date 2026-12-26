using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Registers services with match patterns and resolves them by specificity.
/// </summary>
/// <typeparam name="TService">The type of service to register.</typeparam>
/// <remarks>
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </remarks>
internal sealed class PatternMatchingRegistry<TService>
    where TService : class
{
    /// <summary>The registered services, the most specific first. Equally specific services keep the order they were registered in.</summary>
    private readonly List<ServiceRegistration<TService>> _registrations = [];

    /// <summary>
    /// The registrations whose provider matches, by provider name. These patterns read the whole name, so they cost the most.
    /// </summary>
    private readonly ConcurrentDictionary<string, ServiceRegistration<TService>[]> _byProvider = new(StringComparer.Ordinal);

    /// <summary>
    /// The registrations whose provider, resource type and attribute name match, by these names. A report asks for the
    /// same names once for every value, so only the pattern of the value is matched each time.
    /// </summary>
    private readonly ConcurrentDictionary<(string? Provider, string? ResourceType, string? Attribute), ServiceRegistration<TService>[]> _candidates = new();

    /// <summary>
    /// Registers a service with a match pattern.
    /// </summary>
    /// <param name="pattern">The match pattern that determines applicability.</param>
    /// <param name="service">The service instance to register.</param>
    public void Register(MatchPattern pattern, TService service)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(service);

        var position = _registrations.FindLastIndex(other => pattern.CompareTo(other.Pattern) <= 0) + 1;
        _registrations.Insert(position, new ServiceRegistration<TService>(service, pattern));
        _byProvider.Clear();
        _candidates.Clear();
    }

    /// <summary>
    /// Resolves all services that match the given context in specificity order.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>The services ordered by specificity and tie-break rules.</returns>
    public IReadOnlyList<TService> ResolveAll(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return [.. Candidates(context).Where(registration => registration.Pattern.IsValueMatch(context)).Select(registration => registration.Service)];
    }

    /// <summary>
    /// Returns the first non-null result produced by iterating registered services in specificity order.
    /// </summary>
    /// <typeparam name="TResult">The return type of <paramref name="selector"/>.</typeparam>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <param name="selector">Delegate that attempts to produce a result from a service.</param>
    /// <returns>The first non-null result, or <c>null</c> when no service produces a result.</returns>
    public TResult? TryResolveFirst<TResult>(ServiceResolutionContext context, Func<TService, ServiceResolutionContext, TResult?> selector)
        where TResult : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(selector);

        foreach (var registration in Candidates(context))
        {
            if (registration.Pattern.IsValueMatch(context) && selector(registration.Service, context) is { } result)
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the registrations that match a context apart from its value, the most specific first.
    /// </summary>
    /// <param name="context">The resolution context.</param>
    /// <returns>The registrations.</returns>
    private ServiceRegistration<TService>[] Candidates(ServiceResolutionContext context)
    {
        var names = (context.ProviderName, context.ResourceType, context.AttributeName);
        if (!_candidates.TryGetValue(names, out var candidates))
        {
            candidates = [.. OfProvider(context.ProviderName).Where(registration => registration.Pattern.IsNameMatch(context))];
            _candidates[names] = candidates;
        }

        return candidates;
    }

    /// <summary>
    /// Returns the registrations that match a provider, the most specific first.
    /// </summary>
    /// <param name="providerName">The name of the provider.</param>
    /// <returns>The registrations.</returns>
    private ServiceRegistration<TService>[] OfProvider(string? providerName)
    {
        return providerName is null ? Filter(null) : _byProvider.GetOrAdd(providerName, Filter);

        ServiceRegistration<TService>[] Filter(string? name) => [.. _registrations.Where(registration => registration.Pattern.IsProviderMatch(name))];
    }
}
