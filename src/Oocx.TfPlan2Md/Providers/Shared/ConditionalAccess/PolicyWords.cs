namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// The words of the Microsoft Entra admin center for fixed values of a policy. A value without words is shown as it is.
/// </summary>
/// <remarks>
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/entra/identity/conditional-access/ with the pages
/// concept-conditional-access-users-groups, -conditions, -grant and -report-only.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
internal static class PolicyWords
{
    /// <summary>
    /// Returns the words for a value.
    /// </summary>
    /// <param name="graphPath">The Graph path of the setting.</param>
    /// <param name="value">The value.</param>
    /// <returns>The words, or <c>null</c>.</returns>
    internal static string? Of(string graphPath, string value) => (graphPath.Split('.')[^1], value) switch
    {
        ("guestOrExternalUserTypes", "b2bCollaborationGuest") => "B2B collaboration guest users",
        ("guestOrExternalUserTypes", "b2bCollaborationMember") => "B2B collaboration member users",
        ("guestOrExternalUserTypes", "b2bDirectConnectUser") => "B2B direct connect users",
        ("guestOrExternalUserTypes", "internalGuest") => "Local guest users",
        ("guestOrExternalUserTypes", "serviceProvider") => "Service provider users",
        ("guestOrExternalUserTypes", "otherExternalUser") => "Other external users",
        ("includePlatforms", "all") => "Any device platform",
        ("includeLocations", "All") => "Any location",
        ("clientAppTypes", "all") => "Any client app",
        ("clientAppTypes", "browser") => "Browser",
        ("clientAppTypes", "mobileAppsAndDesktopClients") => "Mobile apps and desktop clients",
        ("clientAppTypes", "exchangeActiveSync") => "Exchange ActiveSync clients",
        ("clientAppTypes", "other") => "Other clients",
        ("builtInControls", "block") => "Block access",
        ("builtInControls", "mfa") => "Require multifactor authentication",
        ("builtInControls", "compliantDevice") => "Require device to be marked as compliant",
        ("builtInControls", "domainJoinedDevice") => "Require Microsoft Entra hybrid joined device",
        ("builtInControls", "approvedApplication") => "Require approved client app",
        ("builtInControls", "compliantApplication") => "Require app protection policy",
        ("builtInControls", "passwordChange") => "Require password change",
        ("builtInControls", "riskRemediation") => "Require risk remediation",
        ("state", PolicyState.On) => "🟢\u00A0On",
        ("state", PolicyState.ReportOnly) => "🧪\u00A0Report-only",
        ("state", PolicyState.Off) => "⚪\u00A0Off",
        _ => null,
    };

    /// <summary>
    /// Tells whether the words of a value already say what kind of value it is, so that it needs no label.
    /// </summary>
    /// <param name="words">The words, or <c>null</c>.</param>
    /// <returns><c>true</c> for "Any location" and the like.</returns>
    internal static bool NameTheirKind(string? words) => words?.StartsWith("Any ", StringComparison.Ordinal) == true;
}

/// <summary>
/// The states of a policy.
/// </summary>
internal static class PolicyState
{
    /// <summary>The policy is enforced.</summary>
    internal const string On = "enabled";

    /// <summary>The policy is evaluated and reported, but not enforced.</summary>
    internal const string ReportOnly = "enabledForReportingButNotEnforced";

    /// <summary>The policy is not evaluated.</summary>
    internal const string Off = "disabled";
}
