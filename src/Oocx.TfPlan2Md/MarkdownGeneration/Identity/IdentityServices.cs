using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Run-scoped identity resolution services: the resolver, the marker table and the presentation helpers every
/// formatter uses to produce name-only identity text with a legend marker.
/// </summary>
/// <remarks>
/// Components built without identity services, and every component while <see cref="Enabled"/> is <c>false</c>
/// (<c>--no-resolve-guids</c>), render exactly as before feature 147. The resolver works in both modes, so the
/// <c>--unresolved-guids</c> file is the same either way.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Run-scoped bundle of the identity resolution services by design (ADR-014).")]
internal sealed class IdentityServices
{
    /// <summary>Nesting depth of <see cref="Suspend"/> scopes.</summary>
    private int _suspended;

    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityServices"/> class.
    /// </summary>
    /// <param name="enabled">Whether resolution is shown (<c>false</c> with <c>--no-resolve-guids</c>).</param>
    /// <param name="resolver">The resolver.</param>
    internal IdentityServices(bool enabled, GenericIdentityResolver resolver)
    {
        Enabled = enabled;
        Resolver = resolver;
    }

    /// <summary>Gets a value indicating whether resolution is shown in the report.</summary>
    internal bool Enabled { get; }

    /// <summary>Gets the resolver.</summary>
    internal GenericIdentityResolver Resolver { get; }

    /// <summary>Gets the run's marker table.</summary>
    internal IdentityMarkerTable Markers { get; } = new();

    /// <summary>The configuration references of the loaded plan by resource address and top-level attribute.</summary>
    private IReadOnlyDictionary<(string Address, string Attribute), IReadOnlyList<string>> _references
        = new Dictionary<(string Address, string Attribute), IReadOnlyList<string>>();

    /// <summary>
    /// Gets a value indicating whether formatters should produce name-only text with markers right now: resolution
    /// is enabled and not suspended for a section that is out of scope (outputs, legacy summary text).
    /// </summary>
    internal bool IsActive => Enabled && _suspended == 0;

    /// <summary>
    /// Gets the type of the resource being rendered, so a resource's own <c>id</c>, <c>object_id</c> and
    /// <c>client_id</c> stay raw even where formatters are not told the resource type.
    /// </summary>
    internal string? CurrentResourceType { get; private set; }

    /// <summary>
    /// Gets the full address of the resource being rendered, so module-relative references (known-after-apply naming)
    /// resolve within that resource's module.
    /// </summary>
    internal string? CurrentResourceAddress { get; private set; }

    /// <summary>
    /// Sets <see cref="CurrentResourceType"/> and <see cref="CurrentResourceAddress"/> until the returned scope is
    /// disposed.
    /// </summary>
    /// <param name="resourceType">The resource type.</param>
    /// <param name="address">The full resource address, or <c>null</c>.</param>
    /// <returns>The scope.</returns>
    internal System.IDisposable BeginResource(string? resourceType, string? address = null)
    {
        var scope = new ResourceTypeScope(this, CurrentResourceType, CurrentResourceAddress);
        CurrentResourceType = resourceType;
        CurrentResourceAddress = address;
        return scope;
    }

    /// <summary>
    /// Suspends name-only presentation until the returned scope is disposed, so sections outside the feature's scope
    /// (the Outputs table, plain-text summaries) keep their formats.
    /// </summary>
    /// <returns>The scope.</returns>
    internal System.IDisposable Suspend()
    {
        _suspended++;
        return new SuspendScope(this);
    }

    /// <summary>
    /// Indexes the resources of a plan; called once per report before any formatting.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="kinds">The kind provider.</param>
    /// <param name="showSensitive">Whether sensitive values may be shown.</param>
    /// <param name="nameAttributes">The configured summary name candidate order.</param>
    internal void LoadPlan(TerraformPlan plan, IIdentityKindProvider? kinds, bool showSensitive, ImmutableArray<string> nameAttributes)
    {
        System.ArgumentNullException.ThrowIfNull(plan);
        Resolver.UsePlanIndex(PlanIdentityIndex.Build(plan, kinds, showSensitive, nameAttributes));
        _references = Parsing.ConfigurationReferenceResolver.BuildReferenceIndex(plan.Configuration);
    }

    /// <summary>
    /// Returns the configuration references of one attribute of a resource, for known-after-apply naming.
    /// </summary>
    /// <param name="address">The full resource address; an instance key is ignored.</param>
    /// <param name="attributePath">The attribute path; its first segment selects the configuration expression.</param>
    /// <returns>The references, or an empty list.</returns>
    internal IReadOnlyList<string> ConfigurationReferences(string? address, string? attributePath)
    {
        if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(attributePath))
        {
            return [];
        }

        var normalized = address.EndsWith(']') && address.AsSpan().LastIndexOf('[') is var bracket and > 0 ? address[..bracket] : address;
        var end = attributePath.IndexOfAny(['.', '[']);
        var attribute = end < 0 ? attributePath : attributePath[..end];
        return _references.TryGetValue((normalized, attribute), out var references) ? references : [];
    }

    /// <summary>
    /// Returns the reference behind a resolved name. The name receives an ID suffix on a same-name collision.
    /// </summary>
    /// <param name="id">The identifier as written.</param>
    /// <param name="name">The resolved name.</param>
    /// <param name="source">The legend source label.</param>
    /// <returns>The reference, or <c>null</c> when presentation is not active.</returns>
    internal DisplayIdentityReference? NameReference(string id, string name, string source)
        => IsActive ? new DisplayIdentityReference([new DisplayIdentity(name, id, source)], id, name) : null;

    /// <summary>
    /// Returns the marker of a resolved name for markdown that is not built from display parts.
    /// </summary>
    /// <param name="id">The identifier as written.</param>
    /// <param name="name">The resolved name.</param>
    /// <param name="source">The legend source label.</param>
    /// <returns>The marker, or <c>null</c> when presentation is not active.</returns>
    internal string? NameMarker(string id, string name, string source)
        => NameReference(id, name, source) is { } reference ? Markers.Intern(reference) : null;

    /// <summary>
    /// Returns the reference of an ambiguous value: the value stays raw, the legend lists every candidate.
    /// </summary>
    /// <param name="resolution">The ambiguous resolution.</param>
    /// <returns>The reference, or <c>null</c> when presentation is not active or the value is not ambiguous.</returns>
    internal DisplayIdentityReference? AmbiguityReference(IdentityResolution resolution)
        => IsActive && resolution.Status == IdentityResolutionStatus.Ambiguous
            ? new DisplayIdentityReference(
                resolution.Candidates.Select(candidate => new DisplayIdentity(candidate.Name, resolution.Id, candidate.Source)).ToList(),
                null,
                null)
            : null;

    /// <summary>
    /// Returns the display value of a resolved identity: icon and name as code, with the reference for the legend.
    /// </summary>
    /// <param name="icon">The icon, or <c>null</c>.</param>
    /// <param name="name">The name.</param>
    /// <param name="id">The identifier as written.</param>
    /// <param name="source">The legend source label.</param>
    /// <returns>The value, or <c>null</c> when presentation is not active.</returns>
    internal DisplayValue? NameDisplay(string? icon, string name, string id, string source)
        => NameReference(id, name, source) is { } reference ? new DisplayValue([DisplayPart.ForName(Label(icon, name), reference)]) : null;

    /// <summary>
    /// Returns the display value of a resolution.
    /// </summary>
    /// <param name="resolution">A resolved resolution.</param>
    /// <returns>The value, or <c>null</c> when presentation is not active or the value did not resolve.</returns>
    internal DisplayValue? NameDisplay(IdentityResolution resolution)
        => resolution is { Status: IdentityResolutionStatus.Resolved, Identity: { } identity }
            ? NameDisplay(identity.Icon, identity.Name, resolution.Id, identity.Source)
            : null;

    /// <summary>
    /// Formats a resolution as plain text (no code span): icon, name and marker.
    /// </summary>
    /// <param name="resolution">A resolved resolution.</param>
    /// <returns>The text, or <c>null</c> when presentation is not active or the value did not resolve.</returns>
    internal string? FormatPlain(IdentityResolution resolution)
    {
        if (resolution is not { Status: IdentityResolutionStatus.Resolved, Identity: { } identity })
        {
            return null;
        }

        var marker = NameMarker(resolution.Id, identity.Name, identity.Source);
        return marker is null ? null : Label(identity.Icon, identity.Name) + marker;
    }

    /// <summary>
    /// Builds the visible label: icon, non-breaking space and name, or the name alone for keywords.
    /// </summary>
    /// <param name="icon">The icon, or <c>null</c>.</param>
    /// <param name="name">The name.</param>
    /// <returns>The label.</returns>
    internal static string Label(string? icon, string name)
        => string.IsNullOrEmpty(icon) ? name : $"{icon}{MarkdownHelpers.NonBreakingSpace}{name}";

    /// <summary>
    /// Creates services for tests and callers without a mapping file: built-in and plan sources only.
    /// </summary>
    /// <param name="enabled">Whether resolution is shown.</param>
    /// <param name="mappingSources">Mapping sources.</param>
    /// <param name="builtInSources">Built-in sources.</param>
    /// <param name="pathHints">The path hint table.</param>
    /// <returns>The services.</returns>
    internal static IdentityServices Create(
        bool enabled,
        IReadOnlyList<IIdentitySource> mappingSources,
        IReadOnlyList<IIdentitySource> builtInSources,
        IIdentityPathHintProvider pathHints)
        => new(enabled, new GenericIdentityResolver(mappingSources, builtInSources, pathHints));

    /// <summary>
    /// Restores the previous resource type and address.
    /// </summary>
    /// <param name="owner">The services.</param>
    /// <param name="previous">The previous resource type.</param>
    /// <param name="previousAddress">The previous resource address.</param>
    private sealed class ResourceTypeScope(IdentityServices owner, string? previous, string? previousAddress) : System.IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
            owner.CurrentResourceType = previous;
            owner.CurrentResourceAddress = previousAddress;
        }
    }

    /// <summary>
    /// Ends a <see cref="Suspend"/> scope.
    /// </summary>
    /// <param name="owner">The services.</param>
    private sealed class SuspendScope(IdentityServices owner) : System.IDisposable
    {
        /// <summary>Whether the scope already ended.</summary>
        private bool _disposed;

        /// <inheritdoc/>
        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                owner._suspended--;
            }
        }
    }
}
