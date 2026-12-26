using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the steps of a Conditional Access policy and its review notes, for both resources that can have one.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </summary>
public class HtmlConditionalAccessFlowTests
{
    private const string AzureAd = "azuread_conditional_access_policy.p";

    private const string Graph = "msgraph_resource.p";

    /// <summary>A policy with nearly every setting, as the azuread provider and as Microsoft Graph write it.</summary>
    private static readonly (string AzureAd, string Graph) Full = (
        """
        {"display_name": "P", "state": "enabled",
         "conditions": [{"client_app_types": ["browser"], "sign_in_risk_levels": ["high"], "user_risk_levels": [], "service_principal_risk_levels": null, "insider_risk_levels": "elevated",
           "authentication_flow_transfer_methods": ["deviceCodeFlow", "authenticationTransfer"],
           "applications": [{"included_applications": ["All"], "excluded_applications": ["Office365"], "included_user_actions": [], "filter": [{"mode": "exclude", "rule": "CustomSecurityAttribute.a -eq \"1\""}]}],
           "devices": [{"filter": [{"mode": "include", "rule": "device.isCompliant -eq True"}]}],
           "locations": [{"included_locations": ["All"], "excluded_locations": ["AllTrusted"]}],
           "platforms": [{"included_platforms": ["all"], "excluded_platforms": ["iOS"]}],
           "users": [{"included_users": ["All"], "excluded_users": [], "included_groups": [], "excluded_groups": ["00000000-0000-0000-0000-000000000001"], "excluded_roles": ["62e90394-69f5-4237-9190-012177145e10"],
             "excluded_guests_or_external_users": [{"guest_or_external_user_types": ["internalGuest", "serviceProvider"], "external_tenants": [{"membership_kind": "enumerated", "members": ["00000000-0000-0000-0000-0000000000aa"]}]}]}]}],
         "grant_controls": [{"operator": "AND", "built_in_controls": ["mfa", "compliantDevice"], "custom_authentication_factors": [], "terms_of_use": ["00000000-0000-0000-0000-0000000000bb"], "authentication_strength_policy_id": "/policies/authenticationStrengthPolicies/00000000-0000-0000-0000-000000000004"}],
         "session_controls": [{"application_enforced_restrictions_enabled": true, "cloud_app_security_policy": "monitorOnly", "disable_resilience_defaults": false, "persistent_browser_mode": "never", "sign_in_frequency": 4, "sign_in_frequency_period": "hours", "sign_in_frequency_interval": "timeBased", "sign_in_frequency_authentication_type": "primaryAndSecondaryAuthentication"}]}
        """,
        """
        {"displayName": "P", "state": "enabled",
         "conditions": {"clientAppTypes": ["browser"], "signInRiskLevels": ["high"], "insiderRiskLevels": "elevated",
           "authenticationFlows": {"transferMethods": "deviceCodeFlow,authenticationTransfer"},
           "applications": {"includeApplications": ["All"], "excludeApplications": ["Office365"], "applicationFilter": {"mode": "exclude", "rule": "CustomSecurityAttribute.a -eq \"1\""}},
           "devices": {"deviceFilter": {"mode": "include", "rule": "device.isCompliant -eq True"}},
           "locations": {"includeLocations": ["All"], "excludeLocations": ["AllTrusted"]},
           "platforms": {"includePlatforms": ["all"], "excludePlatforms": ["iOS"]},
           "users": {"includeUsers": ["All"], "excludeGroups": ["00000000-0000-0000-0000-000000000001"], "excludeRoles": ["62e90394-69f5-4237-9190-012177145e10"],
             "excludeGuestsOrExternalUsers": {"guestOrExternalUserTypes": "internalGuest,serviceProvider", "externalTenants": {"@odata.type": "#x", "membershipKind": "enumerated", "members": ["00000000-0000-0000-0000-0000000000aa"]}}}},
         "grantControls": {"operator": "AND", "builtInControls": ["mfa", "compliantDevice"], "termsOfUse": ["00000000-0000-0000-0000-0000000000bb"], "authenticationStrength": {"id": "00000000-0000-0000-0000-000000000004"}},
         "sessionControls": {"applicationEnforcedRestrictions": {"isEnabled": true}, "cloudAppSecurity": {"isEnabled": true, "cloudAppSecurityType": "monitorOnly"}, "persistentBrowser": {"isEnabled": true, "mode": "never"},
           "signInFrequency": {"isEnabled": true, "type": "hours", "value": 4, "frequencyInterval": "timeBased", "authenticationType": "primaryAndSecondaryAuthentication"}}}
        """);

    /// <summary>A small policy in both forms.</summary>
    private static readonly (string AzureAd, string Graph) Small = (
        Policy("[\"mfa\"]", "OR", "enabledForReportingButNotEnforced"),
        """{"displayName": "P", "state": "enabledForReportingButNotEnforced", "conditions": {"clientAppTypes": ["all"], "applications": {"includeApplications": ["All"]}, "users": {"includeUsers": ["All"]}}, "grantControls": {"operator": "OR", "builtInControls": ["mfa"]}}""");

    /// <summary>
    /// One policy on both sides, a change in each direction, a new and a destroyed policy.
    /// </summary>
    [Test]
    [MatrixDataSource]
    public void BothResources_GiveTheSameFlow([Matrix(0, 1, 2)] int before, [Matrix(0, 1, 2)] int after)
    {
        if (before == 0 && after == 0)
        {
            return;
        }

        string? Pick(int side, bool graph) => side switch
        {
            1 => graph ? Small.Graph : Small.AzureAd,
            2 => graph ? Full.Graph : Full.AzureAd,
            _ => null,
        };
        var azureAd = InsightPlans.Render([Change(Pick(before, false), Pick(after, false))]);
        var graph = InsightPlans.Render([GraphChange(Pick(before, true), Pick(after, true))]);

        Flow(graph).Should().Be(Flow(azureAd)).And.Contain("👤 Who").And.Contain("🔒 Then");
        InsightPlans.Notes(graph).Should().Equal(InsightPlans.Notes(azureAd));
    }

    [Test]
    public void FullPolicy_ListsEverySetting()
    {
        var html = InsightPlans.Render([Change(null, Full.AzureAd)]);

        Flow(html).Split('\n').Should().Equal(
            "👤 Who", "All users", "Except", "00000000-0000-0000-0000-000000000001", "🛡️ Global Administrator", "Local guest users", "Service provider users", "External tenants: enumerated", "External tenant: 00000000-0000-0000-0000-0000000000aa",
            "🖥️ To what", "All cloud apps", "Except", "Office 365", "App filter: CustomSecurityAttribute.a -eq \"1\"",
            "🌍 When", "Any device platform", "Any location", "Client app: Browser", "Device filter: device.isCompliant -eq True", "Sign-in risk: high", "Insider risk: elevated", "Authentication flow: deviceCodeFlow", "Authentication flow: authenticationTransfer",
            "Except", "Device platform: iOS", "Location: All trusted locations",
            "🔒 Then", "All of", "Require multifactor authentication", "Require device to be marked as compliant", "Authentication strength: 🔑 Phishing-resistant MFA", "Terms of use: 00000000-0000-0000-0000-0000000000bb",
            "Session", "Sign-in frequency: 4 hours", "Persistent browser session: never", "App control: monitorOnly", "Application enforced restrictions",
            "State", "🟢 On");
        InsightPlans.Text(html).Should().Contain("Other policies can apply too.").And.NotContain("The policy has more settings");
        InsightPlans.Notes(html).Should().BeEmpty(because: "a new policy excludes nobody who had to follow it before");
    }

    [Test]
    [Arguments("[\"mfa\"]", "OR", "", "🔒 Then\nRequire multifactor authentication\nState")]
    [Arguments("[\"mfa\"]", "AND", "", "🔒 Then\nRequire multifactor authentication\nState")]
    [Arguments("[\"mfa\", \"compliantDevice\"]", "OR", "", "🔒 Then\nOne of\nRequire multifactor authentication")]
    [Arguments("[\"mfa\", \"compliantDevice\"]", "AND", "", "🔒 Then\nAll of\nRequire multifactor authentication")]
    [Arguments("[\"mfa\", \"compliantDevice\"]", "XOR", "", "🔒 Then\nAll or one of (not in the plan)\nRequire multifactor authentication")]
    [Arguments("[\"block\"]", "OR", "", "🔒 Then\nBlock access\nState")]
    [Arguments("[]", "OR", "", "🔒 Then\nNo grant control\nState")]
    [Arguments("[\"mfa\"]", "OR", ", \"terms_of_use\": [\"t\"]", "🔒 Then\nOne of\nRequire multifactor authentication\nTerms of use: t")]
    [Arguments("[\"newControl\"]", "OR", "", "🔒 Then\nnewControl\nState")]
    public void GrantControls_SayHowTheyAreCombined(string controls, string combination, string more, string expected)
        => Flow(InsightPlans.Render([Change(null, Policy(controls, combination, more: more))])).Should().Contain(expected);

    [Test]
    public void ChangedCombination_ShowsBothSides()
    {
        var html = InsightPlans.Render([Change(Policy("[\"mfa\", \"compliantDevice\"]", "AND"), Policy("[\"mfa\", \"compliantDevice\"]", "OR"))]);

        html.Should().Contain("<p><del>All of</del> → <ins>One of</ins></p>");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    [Arguments("enabled", true, "🟢 On")]
    [Arguments("enabledForReportingButNotEnforced", false, "🧪 Report-only\nReport-only: this policy does not block anything.")]
    [Arguments("disabled", false, "⚪ Off\nThis policy is off and has no effect.")]
    [Arguments("other", false, "other")]
    public void OnlyAnEnforcedPolicy_LooksActive(string state, bool active, string expected)
    {
        var html = InsightPlans.Render([Change(null, Policy("[\"mfa\"]", "OR", state))]);

        html.Contains("<ol class=\"flow\" aria-label=\"Steps of the policy\" data-active", StringComparison.Ordinal).Should().Be(active);
        Flow(html).Should().EndWith("State\n" + expected);
    }

    [Test]
    public void DestroyedPolicy_HasNoMarks_AndIsNotActive()
    {
        var html = InsightPlans.Render([Change(Policy("[\"mfa\"]", "OR"), null)]);

        html.Should().Contain("<ol class=\"flow\" aria-label=\"Steps of the policy\">");
        Flow(html).Should().Contain("Require multifactor authentication").And.NotContain("❌").And.NotContain("➕");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void NewExclusions_AreNoted_WithTheirNames()
    {
        var html = InsightPlans.Render(
        [
            InsightPlans.Change("azuread_group.contractors", "no-op", GroupState, GroupState),
            Change(Policy(users: "\"excluded_groups\": []"), Policy(users: "\"excluded_groups\": [\"00000000-0000-0000-0000-000000000002\"], \"excluded_roles\": [\"62e90394-69f5-4237-9190-012177145e10\"], \"excluded_guests_or_external_users\": [{\"guest_or_external_user_types\": [\"internalGuest\"]}]")),
        ]);

        InsightPlans.Notes(html).Should().Equal("⚠️ Newly excluded: 👥 Contractors, 🛡️ Global Administrator, Local guest users. This policy does not apply to them, even if it also includes them.");
        Flow(html).Should().Contain("Except\n➕ 👥 Contractors\n➕ 🛡️ Global Administrator\n➕ Local guest users");
        InsightPlans.SectionText(html, "verdict").Should().Contain($"🔎 1 review note: {AzureAd}");
    }

    /// <summary>
    /// An application or a location that is excluded is in the flow. The specification has no note for it.
    /// </summary>
    [Test]
    public void OtherExclusions_AndFewerExclusions_AreNotNoted()
        => InsightPlans.Notes(InsightPlans.Render(
        [
            Change(
                Policy(users: "\"excluded_users\": [\"a\", \"b\"]"),
                Policy(users: "\"excluded_users\": [\"b\"], \"included_groups\": [\"c\"]", conditions: ", \"locations\": [{\"included_locations\": [\"All\"], \"excluded_locations\": [\"x\"]}]")),
        ])).Should().BeEmpty();

    [Test]
    public void ExclusionKnownAfterApply_IsNoted_WithItsResource()
    {
        var after = JsonNode.Parse(Policy(users: "\"excluded_groups\": [\"00000000-0000-0000-0000-000000000001\", null]"))!.ToJsonString();
        JsonObject[] changes =
        [
            InsightPlans.Change("azuread_group.new", "create", null, "{\"display_name\": \"New\"}", "{\"object_id\": true}"),
            InsightPlans.Change(AzureAd, "update", Policy(users: "\"excluded_groups\": [\"00000000-0000-0000-0000-000000000001\"]"), after, "{\"conditions\": [{\"users\": [{\"excluded_groups\": [false, true]}]}]}"),
        ];

        InsightPlans.Notes(InsightPlans.Render(changes)).Should().Equal("⚠️ Newly excluded: a value known only after apply. This policy does not apply to them, even if it also includes them.");
        var named = InsightPlans.RenderWithReferences(changes.Select(change => (JsonObject)change.DeepClone()), (AzureAd, "conditions", "azuread_group.new.object_id"));
        InsightPlans.Notes(named).Should().ContainSingle().Which.Should().StartWith("⚠️ Newly excluded: azuread_group.new.");
        Flow(named).Should().Contain("➕ ⏳ azuread_group.new");
    }

    [Test]
    [Arguments("enabled", "disabled", "⚠️ This policy was on and is switched off. It no longer has an effect.")]
    [Arguments("enabled", "enabledForReportingButNotEnforced", "⚠️ This policy was on and is switched to report-only. It no longer blocks anything.")]
    [Arguments("enabledForReportingButNotEnforced", "disabled", "")]
    [Arguments("disabled", "enabled", "")]
    [Arguments("enabled", "enabled", "")]
    public void PolicyThatIsNoLongerEnforced_IsNoted(string before, string after, string note)
        => string.Join('\n', InsightPlans.Notes(InsightPlans.Render([Change(Policy(state: before), Policy(state: after))]))).Should().Be(note);

    [Test]
    [Arguments("AND", "⚠️ Grant control removed: Require device to be marked as compliant.")]
    [Arguments("OR", "⚠️ Grant control removed: Require device to be marked as compliant. Before, one of several controls was enough.")]
    public void RemovedGrantControl_IsNoted(string combination, string note)
        => InsightPlans.Notes(InsightPlans.Render([Change(Policy("[\"mfa\", \"compliantDevice\"]", combination), Policy("[\"mfa\"]", combination))])).Should().Equal(note);

    [Test]
    public void AddedGrantControl_IsNotNoted()
        => InsightPlans.Notes(InsightPlans.Render([Change(Policy("[\"mfa\"]"), Policy("[\"mfa\", \"compliantDevice\"]", "AND"))])).Should().BeEmpty();

    [Test]
    public void UnknownSettings_AreNamed()
    {
        const string more = ", \"secureSignInSession\": {\"isEnabled\": true}";
        var before = Small.Graph.Replace("\"grantControls\"", "\"sessionControls\": {\"continuousAccessEvaluation\": {\"mode\": \"disabled\"}}, \"grantControls\"", StringComparison.Ordinal);
        var html = InsightPlans.Render([GraphChange(before, Small.Graph[..^1] + more + "}")]);

        InsightPlans.Text(html).Should().Contain("The policy has more settings, which are not shown here: sessionControls.continuousAccessEvaluation.mode, secureSignInSession.isEnabled.");
    }

    /// <summary>
    /// The flow already says that a block it knows cannot be read; a block it does not know is still named (review #19).
    /// </summary>
    [Test]
    public void BlockKnownAfterApply_IsNotCalledAnotherSetting()
    {
        var html = InsightPlans.Render([InsightPlans.Change(Graph, "create", null, GraphState(Small.Graph), unknown: "{\"body\": {\"conditions\": {\"locations\": true}, \"newBlock\": true}}")]);

        Flow(html).Should().Contain("known after apply");
        InsightPlans.Text(html).Should().Contain("which are not shown here: newBlock.");
    }

    /// <summary>
    /// A session control that may be on is never left out (review #19).
    /// </summary>
    [Test]
    [Arguments("{\"signInFrequency\": {\"isEnabled\": true}}", "{\"signInFrequency\": {\"isEnabled\": true}}", "Sign-in frequency: (sensitive)")]
    [Arguments("{\"signInFrequency\": {\"isEnabled\": true, \"value\": 0, \"frequencyInterval\": \"everyTime\"}}", "{\"signInFrequency\": {\"frequencyInterval\": true}}", "Sign-in frequency: (sensitive)")]
    [Arguments("{\"persistentBrowser\": {\"isEnabled\": true}}", "{\"persistentBrowser\": {\"isEnabled\": true}}", "Persistent browser session: (sensitive)")]
    [Arguments("{\"cloudAppSecurity\": {\"isEnabled\": true}}", "{}", "App control: Not understood")]
    [Arguments("{\"signInFrequency\": {\"isEnabled\": true}}", "{}", "Sign-in frequency: Not understood")]
    public void SessionControlThatMayBeOn_IsNamed(string controls, string marks, string expected)
    {
        var body = Small.Graph[..^1] + ", \"sessionControls\": " + controls + "}";

        var html = InsightPlans.Render([InsightPlans.Change(Graph, "create", null, GraphState(body), afterSensitive: "{\"body\": {\"sessionControls\": " + marks + "}}")]);

        Flow(html).Should().Contain(expected);
    }

    [Test]
    public void SignInFrequencyOfZero_WithASensitiveInterval_IsNamed()
    {
        var after = Policy().Replace("\"session_controls\": []", "\"session_controls\": [{\"sign_in_frequency\": 0, \"sign_in_frequency_interval\": \"everyTime\"}]", StringComparison.Ordinal);

        var html = InsightPlans.Render([InsightPlans.Change(AzureAd, "create", null, after, afterSensitive: "{\"session_controls\": [{\"sign_in_frequency_interval\": true}]}")]);

        Flow(html).Should().Contain("Sign-in frequency: (sensitive)");
    }

    /// <summary>
    /// The report must not say whether a sensitive value is new, removed or the same.
    /// </summary>
    [Test]
    [Arguments("{\"conditions\": [{\"users\": [{\"excluded_groups\": true}]}]}")]
    [Arguments("{\"conditions\": [{\"users\": [{\"excluded_groups\": [true, true]}]}]}")]
    [Arguments("{\"conditions\": true}")]
    [Arguments("true")]
    public void SensitiveExclusions_RevealNothing(string marks)
    {
        string Render(string before, string after) => InsightPlans.Render(
            [InsightPlans.Change(AzureAd, "update", Policy(users: $"\"excluded_groups\": {before}"), Policy(users: $"\"excluded_groups\": {after}"), beforeSensitive: marks, afterSensitive: marks)], "--hide-metadata");

        var moved = Render("[\"g-one\", \"g-two\"]", "[\"g-one\", \"g-three\"]");

        ViewOf(moved).Should().Be(ViewOf(Render("[\"g-one\", \"g-two\"]", "[\"g-two\", \"g-one\"]")));
        moved.Should().NotContain("g-one").And.NotContain("g-three").And.NotContain("Newly excluded");
        Flow(moved).Should().Contain("(sensitive)").And.NotContain("➕").And.NotContain("❌");
    }

    [Test]
    public void SensitivityOfOneSide_KeepsTheOtherVisible_WithoutAClaim()
    {
        var html = InsightPlans.Render([InsightPlans.Change(AzureAd, "update", Policy(users: "\"excluded_groups\": [\"g-one\"]"), Policy(users: "\"excluded_groups\": [\"g-two\"]"), afterSensitive: "{\"conditions\": [{\"users\": [{\"excluded_groups\": true}]}]}")]);

        Flow(html).Should().Contain("Except\nBefore the change: g-one\n(sensitive)");
        InsightPlans.Notes(html).Should().BeEmpty();
        html.Should().NotContain("g-two");
    }

    [Test]
    public void UpdateResource_HasNoFlow()
        => InsightPlans.Render([InsightPlans.Change("msgraph_update_resource.p", "update", GraphState(Small.Graph), GraphState(Small.Graph.Replace("mfa", "block", StringComparison.Ordinal)))]).Should().NotContain("class=\"flow\"");

    [Test]
    public void OtherGraphResources_HaveNoFlow()
        => InsightPlans.Render([InsightPlans.Change(Graph, "create", null, "{\"url\": \"groups\", \"body\": {\"displayName\": \"G\"}}")]).Should().NotContain("class=\"flow\"");

    [Test]
    [Arguments("{}")]
    [Arguments("{\"conditions\": null, \"grant_controls\": \"x\", \"state\": 5}")]
    [Arguments("{\"conditions\": [], \"grant_controls\": [null], \"state\": {\"a\": 1}}")]
    [Arguments("{\"conditions\": [{\"users\": [\"a\", 1, {\"excluded_groups\": {\"x\": [1]}}], \"platforms\": 7}, {}], \"session_controls\": [{\"sign_in_frequency\": \"abc\"}]}")]
    public void DamagedPolicies_StillGiveAReport(string state)
    {
        foreach (var html in new[] { InsightPlans.Render([Change(state, Full.AzureAd)]), InsightPlans.Render([Change(Full.AzureAd, state)]), InsightPlans.Render([GraphChange(state, Full.Graph)]) })
        {
            Flow(html).Should().Contain("👤 Who").And.Contain("State");
        }
    }

    private const string GroupState = "{\"object_id\": \"00000000-0000-0000-0000-000000000002\", \"display_name\": \"Contractors\"}";

    private static string Policy(string controls = "[\"mfa\"]", string combination = "OR", string state = "enabled", string users = "\"excluded_users\": []", string conditions = "", string more = "")
        => $$"""{"display_name": "P", "state": "{{state}}", "conditions": [{"client_app_types": ["all"], "applications": [{"included_applications": ["All"]}], "users": [{"included_users": ["All"], {{users}}}]{{conditions}}}], "grant_controls": [{"operator": "{{combination}}", "built_in_controls": {{controls}}{{more}}}], "session_controls": []}""";

    private static string Action(string? before, string? after)
    {
        if (before is null)
        {
            return "create";
        }

        return after is null ? "delete" : "update";
    }

    private static JsonObject Change(string? before, string? after) => InsightPlans.Change(AzureAd, Action(before, after), before, after);

    private static JsonObject GraphChange(string? before, string? after)
        => InsightPlans.Change(Graph, Action(before, after), before is null ? null : GraphState(before), after is null ? null : GraphState(after));

    private static string GraphState(string body) => $$"""{"url": "identity/conditionalAccess/policies", "api_version": "v1.0", "body": {{body}}}""";

    private static string Flow(string html)
    {
        var start = html.IndexOf("<ol class=\"flow\"", StringComparison.Ordinal);
        return InsightPlans.Text(html[start..html.IndexOf("</ol>", start, StringComparison.Ordinal)].Replace("<strong>", "<p>", StringComparison.Ordinal));
    }

    private static string ViewOf(string html) => InsightPlans.ViewMarkup(html, AzureAd);
}
