namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// The steps of a Conditional Access policy.
/// </summary>
internal enum PolicyStep
{
    /// <summary>Who signs in.</summary>
    Who,

    /// <summary>What they sign in to.</summary>
    What,

    /// <summary>Under which conditions.</summary>
    When,
}

/// <summary>
/// The form of a setting.
/// </summary>
internal enum PolicySettingForm
{
    /// <summary>A list of values, or one text with values separated by commas.</summary>
    Values,

    /// <summary>A filter with a rule and a mode, which says whether matches are included or excluded.</summary>
    Filter,
}

/// <summary>
/// A setting that a step of the flow lists.
/// </summary>
/// <param name="step">The step.</param>
/// <param name="isExclusion">Whether the policy does not apply to the values. A filter has both lists.</param>
/// <param name="label">What the values are, or an empty text if their names say it.</param>
/// <param name="graphPath">The path in the Microsoft Graph API, as <c>msgraph_resource</c> has it.</param>
/// <param name="azureAdPath">The path in <c>azuread_conditional_access_policy</c>.</param>
/// <param name="unset">What an empty setting means, or <c>null</c> if nothing.</param>
/// <param name="form">The form.</param>
/// <remarks>
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/graph/api/resources/conditionalaccessconditionset with the
/// types it links to, https://learn.microsoft.com/entra/identity/conditional-access/concept-conditional-access-conditions,
/// and the documentation of <c>azuread_conditional_access_policy</c> 3.x.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
internal sealed class PolicySetting(
    PolicyStep step,
    bool isExclusion,
    string label,
    string graphPath,
    string azureAdPath,
    string? unset = null,
    PolicySettingForm form = PolicySettingForm.Values)
{
    /// <summary>Gets the step.</summary>
    internal PolicyStep Step { get; } = step;

    /// <summary>Gets a value indicating whether the policy does not apply to the values. A filter has both lists.</summary>
    internal bool IsExclusion { get; } = isExclusion;

    /// <summary>Gets what the values are, or an empty text if their names say it.</summary>
    internal string Label { get; } = label;

    /// <summary>Gets the path in the Microsoft Graph API, as <c>msgraph_resource</c> has it.</summary>
    internal string GraphPath { get; } = graphPath;

    /// <summary>Gets the path in <c>azuread_conditional_access_policy</c>.</summary>
    internal string AzureAdPath { get; } = azureAdPath;

    /// <summary>Gets what an empty setting means, or <c>null</c> if nothing.</summary>
    internal string? Unset { get; } = unset;

    /// <summary>Gets the form.</summary>
    internal PolicySettingForm Form { get; } = form;

    /// <summary>The start of the Graph paths of the conditions.</summary>
    private const string Users = "conditions.users.";

    /// <summary>The path of the applications.</summary>
    private const string Applications = "conditions.applications.";

    /// <summary>The path of the workload identities in Microsoft Graph.</summary>
    private const string Clients = "conditions.clientApplications.";

    /// <summary>Gets the settings in the order of the flow.</summary>
    internal static List<PolicySetting> All { get; } =
    [
        .. WhoSettings(isExclusion: false),
        .. WhoSettings(isExclusion: true),
        new(PolicyStep.What, false, string.Empty, Applications + "includeApplications", Applications + "included_applications"),
        new(PolicyStep.What, false, "User action", Applications + "includeUserActions", Applications + "included_user_actions"),
        new(PolicyStep.What, false, "Authentication context", Applications + "includeAuthenticationContextClassReferences", Applications + "included_authentication_context_class_references"),
        new(PolicyStep.What, false, "App filter", Applications + "applicationFilter", Applications + "filter", form: PolicySettingForm.Filter),
        new(PolicyStep.What, true, string.Empty, Applications + "excludeApplications", Applications + "excluded_applications"),
        new(PolicyStep.What, true, "App filter", Applications + "applicationFilter", Applications + "filter", form: PolicySettingForm.Filter),
        new(PolicyStep.When, false, "Device platform", "conditions.platforms.includePlatforms", "conditions.platforms.included_platforms", "all"),
        new(PolicyStep.When, false, "Location", "conditions.locations.includeLocations", "conditions.locations.included_locations", "All"),
        new(PolicyStep.When, false, "Client app", "conditions.clientAppTypes", "conditions.client_app_types", "all"),
        new(PolicyStep.When, false, "Device filter", "conditions.devices.deviceFilter", "conditions.devices.filter", form: PolicySettingForm.Filter),
        new(PolicyStep.When, false, "Sign-in risk", "conditions.signInRiskLevels", "conditions.sign_in_risk_levels"),
        new(PolicyStep.When, false, "User risk", "conditions.userRiskLevels", "conditions.user_risk_levels"),
        new(PolicyStep.When, false, "Service principal risk", "conditions.servicePrincipalRiskLevels", "conditions.service_principal_risk_levels"),
        new(PolicyStep.When, false, "Insider risk", "conditions.insiderRiskLevels", "conditions.insider_risk_levels"),
        new(PolicyStep.When, false, "Authentication flow", "conditions.authenticationFlows.transferMethods", "conditions.authentication_flow_transfer_methods"),
        new(PolicyStep.When, true, "Device platform", "conditions.platforms.excludePlatforms", "conditions.platforms.excluded_platforms"),
        new(PolicyStep.When, true, "Location", "conditions.locations.excludeLocations", "conditions.locations.excluded_locations"),
        new(PolicyStep.When, true, "Device filter", "conditions.devices.deviceFilter", "conditions.devices.filter", form: PolicySettingForm.Filter),
    ];

    /// <summary>Gets a value indicating whether the setting lists people, so that a new exclusion is a review note.</summary>
    internal bool IsAboutPeople => Step == PolicyStep.Who && Form == PolicySettingForm.Values && GraphPath.StartsWith(Users, StringComparison.Ordinal) && !Label.StartsWith("External", StringComparison.Ordinal);

    /// <summary>
    /// Returns the settings of the first step.
    /// </summary>
    /// <param name="isExclusion">Whether to return the exclusions.</param>
    /// <returns>The settings.</returns>
    private static IEnumerable<PolicySetting> WhoSettings(bool isExclusion)
    {
        var graph = isExclusion ? "exclude" : "include";
        var azureAd = isExclusion ? "excluded_" : "included_";
        foreach (var (graphName, azureAdName) in new[] { ("Users", "users"), ("Groups", "groups"), ("Roles", "roles") })
        {
            yield return new(PolicyStep.Who, isExclusion, string.Empty, Users + graph + graphName, Users + azureAd + azureAdName);
        }

        var guests = Users + graph + "GuestsOrExternalUsers.";
        var azureAdGuests = Users + azureAd + "guests_or_external_users.";
        yield return new(PolicyStep.Who, isExclusion, string.Empty, guests + "guestOrExternalUserTypes", azureAdGuests + "guest_or_external_user_types");
        yield return new(PolicyStep.Who, isExclusion, "External tenants", guests + "externalTenants.membershipKind", azureAdGuests + "external_tenants.membership_kind");
        yield return new(PolicyStep.Who, isExclusion, "External tenant", guests + "externalTenants.members", azureAdGuests + "external_tenants.members");
        yield return new(PolicyStep.Who, isExclusion, "Service principal", Clients + graph + "ServicePrincipals", "conditions.client_applications." + azureAd + "service_principals");
        yield return new(PolicyStep.Who, isExclusion, "Service principal filter", Clients + "servicePrincipalFilter", "conditions.client_applications.filter", form: PolicySettingForm.Filter);
    }
}
