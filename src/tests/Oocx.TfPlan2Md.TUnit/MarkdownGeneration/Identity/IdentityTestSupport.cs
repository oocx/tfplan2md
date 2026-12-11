using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// In-memory sources and helpers for identity resolution tests.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md.
/// </summary>
internal static class IdentityTestSupport
{
    /// <summary>A random (version 4) GUID.</summary>
    internal const string JaneId = "6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b";

    /// <summary>A second random GUID.</summary>
    internal const string GroupId = "1a2b3c4d-5e6f-4a7b-9c8d-0e1f2a3b4c5d";

    /// <summary>A non-random well-known GUID (Phishing-resistant MFA).</summary>
    internal const string PhishingResistantId = "00000000-0000-0000-0000-000000000004";

    /// <summary>
    /// Creates a resolver with the given sources and the simple test path hints.
    /// </summary>
    internal static GenericIdentityResolver CreateResolver(IReadOnlyList<IIdentitySource>? mapping = null, IReadOnlyList<IIdentitySource>? builtIn = null)
        => new(mapping ?? [], builtIn ?? [], new TestPathHints());

    /// <summary>
    /// Builds a plan index from plan JSON with the test kind provider.
    /// </summary>
    internal static PlanIdentityIndex BuildIndex(string planJson)
    {
        var plan = new TerraformPlanParser().Parse(planJson);
        return PlanIdentityIndex.Build(plan, new TestKinds(), showSensitive: false, ImmutableArray<string>.Empty);
    }

    /// <summary>
    /// A source backed by a list of (id, candidate) pairs.
    /// </summary>
    internal sealed class ListSource(params (string Id, IdentityCandidate Candidate)[] entries) : IIdentitySource
    {
        /// <inheritdoc/>
        public IReadOnlyList<IdentityCandidate> Find(string value)
            => entries.Where(entry => string.Equals(entry.Id, value, System.StringComparison.OrdinalIgnoreCase)).Select(entry => entry.Candidate).ToList();
    }

    /// <summary>
    /// Path hints: last segment ends with users/groups/roles/applications/locations, or path ends with
    /// <c>authenticationStrength.id</c>, or segment <c>tenantId</c>.
    /// </summary>
    internal sealed class TestPathHints : IIdentityPathHintProvider
    {
        /// <inheritdoc/>
        public IdentityCategory GetCategory(string? attributePath)
        {
            if (string.IsNullOrEmpty(attributePath))
            {
                return IdentityCategory.None;
            }

            var lower = attributePath.ToLowerInvariant();
            if (lower.EndsWith("authenticationstrength.id", System.StringComparison.Ordinal))
            {
                return IdentityCategory.AuthenticationStrengths;
            }

            var last = lower.Split('.').Last(segment => !segment.StartsWith('[') && !int.TryParse(segment, out _));
            var bracket = last.IndexOf('[', System.StringComparison.Ordinal);
            if (bracket >= 0)
            {
                last = last[..bracket];
            }

            last = last.Replace("_", string.Empty, System.StringComparison.Ordinal);
            if (last == "tenantid")
            {
                return IdentityCategory.Tenants;
            }

            if (last.EndsWith("users", System.StringComparison.Ordinal))
            {
                return IdentityCategory.Users;
            }

            if (last.EndsWith("groups", System.StringComparison.Ordinal))
            {
                return IdentityCategory.Groups;
            }

            if (last.EndsWith("roles", System.StringComparison.Ordinal))
            {
                return IdentityCategory.DirectoryRoles;
            }

            if (last.EndsWith("applications", System.StringComparison.Ordinal))
            {
                return IdentityCategory.Applications;
            }

            return last.EndsWith("locations", System.StringComparison.Ordinal) ? IdentityCategory.NamedLocations : IdentityCategory.None;
        }
    }

    /// <summary>
    /// Kinds for azuread resources.
    /// </summary>
    internal sealed class TestKinds : IIdentityKindProvider
    {
        /// <inheritdoc/>
        public IdentityKind? GetKind(string resourceType, JsonElement? state) => resourceType switch
        {
            "azuread_group" => new IdentityKind(IdentityIcons.Group, IdentityCategory.Groups),
            "azuread_user" => new IdentityKind(IdentityIcons.User, IdentityCategory.Users),
            "azuread_application" or "azuread_service_principal" => new IdentityKind(IdentityIcons.Application, IdentityCategory.Applications),
            _ => null,
        };
    }
}
