using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// Small fixed tables: the built-in authentication strengths and the Conditional Access keywords.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Built-in sources).
/// </summary>
internal static class EntraWellKnownIdentities
{
    /// <summary>Gets the built-in authentication strengths by ID.</summary>
    internal static IReadOnlyDictionary<string, string> AuthenticationStrengths { get; } = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        ["00000000-0000-0000-0000-000000000002"] = "Multifactor authentication",
        ["00000000-0000-0000-0000-000000000003"] = "Passwordless MFA",
        ["00000000-0000-0000-0000-000000000004"] = "Phishing-resistant MFA",
    };

    /// <summary>Gets the Conditional Access keywords with their category and readable name.</summary>
    internal static IReadOnlyList<(string Keyword, IdentityCategory Category, string Name)> Keywords { get; } =
    [
        ("All", IdentityCategory.Users, "All users"),
        ("None", IdentityCategory.Users, "None"),
        ("GuestsOrExternalUsers", IdentityCategory.Users, "All guest and external users"),
        ("All", IdentityCategory.Applications, "All cloud apps"),
        ("None", IdentityCategory.Applications, "None"),
        ("Office365", IdentityCategory.Applications, "Office 365"),
        ("MicrosoftAdminPortals", IdentityCategory.Applications, "Microsoft Admin Portals"),
        ("All", IdentityCategory.NamedLocations, "Any location"),
        ("AllTrusted", IdentityCategory.NamedLocations, "All trusted locations"),
    ];

    /// <summary>
    /// Returns the keyword candidates for a value (case-insensitive).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The candidates; keywords have no icon.</returns>
    internal static IReadOnlyList<IdentityCandidate> FindKeyword(string value)
        => Keywords
            .Where(keyword => string.Equals(keyword.Keyword, value, System.StringComparison.OrdinalIgnoreCase))
            .Select(keyword => new IdentityCandidate(keyword.Name, null, IdentitySourceLabels.BuiltInKeyword, keyword.Category))
            .ToList();
}
