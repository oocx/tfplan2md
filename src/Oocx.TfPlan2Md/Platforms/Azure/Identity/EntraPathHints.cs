using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// The path hint table for Microsoft Entra identifiers: maps an attribute path to the identity category its values
/// belong to. Matches Microsoft Graph camelCase names and, with underscores removed, the snake_case names of the
/// azuread provider.
/// </summary>
/// <remarks>
/// Rules (case-insensitive, on the last named segment without indices and underscores): ends with <c>users</c>,
/// <c>groups</c>, <c>roles</c>, <c>applications</c> or <c>locations</c>; equals <c>tenantid</c>; the path ends with
/// <c>authenticationStrength.id</c> or a segment is <c>authenticationstrengthpolicyid</c>.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Path hints).
/// </remarks>
internal sealed class EntraPathHints : IIdentityPathHintProvider
{
    /// <summary>Gets the shared instance.</summary>
    internal static EntraPathHints Instance { get; } = new();

    /// <inheritdoc/>
    public IdentityCategory GetCategory(string? attributePath)
    {
        if (string.IsNullOrWhiteSpace(attributePath))
        {
            return IdentityCategory.None;
        }

        var segments = GetNamedSegments(attributePath);
        if (segments.Length == 0)
        {
            return IdentityCategory.None;
        }

        var last = segments[^1];
        if (last == "authenticationstrengthpolicyid"
            || (last == "id" && segments.Length > 1 && segments[^2] == "authenticationstrength"))
        {
            return IdentityCategory.AuthenticationStrengths;
        }

        if (last == "tenantid")
        {
            return IdentityCategory.Tenants;
        }

        return last switch
        {
            _ when last.EndsWith("users", System.StringComparison.Ordinal) => IdentityCategory.Users,
            _ when last.EndsWith("groups", System.StringComparison.Ordinal) => IdentityCategory.Groups,
            _ when last.EndsWith("roles", System.StringComparison.Ordinal) => IdentityCategory.DirectoryRoles,
            _ when last.EndsWith("applications", System.StringComparison.Ordinal) => IdentityCategory.Applications,
            _ when last.EndsWith("locations", System.StringComparison.Ordinal) => IdentityCategory.NamedLocations,
            _ => IdentityCategory.None,
        };
    }

    /// <summary>
    /// Splits a path into lower-case named segments without indices and underscores.
    /// </summary>
    private static string[] GetNamedSegments(string path)
    {
        var segments = new System.Collections.Generic.List<string>();
        foreach (var raw in path.Split('.'))
        {
            var bracket = raw.IndexOf('[', System.StringComparison.Ordinal);
            var name = (bracket >= 0 ? raw[..bracket] : raw)
                .Replace("_", string.Empty, System.StringComparison.Ordinal)
                .ToLowerInvariant();
            if (name.Length > 0 && !int.TryParse(name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                segments.Add(name);
            }
        }

        return [.. segments];
    }
}
