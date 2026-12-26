using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// Reads the session controls of a policy. Microsoft Graph has a block with a switch for each of them; the azuread
/// provider has single attributes, some with a default that has no effect without the others.
/// </summary>
/// <remarks>
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/graph/api/resources/conditionalaccesssessioncontrols with
/// the types it links to, https://learn.microsoft.com/entra/identity/conditional-access/concept-conditional-access-session,
/// and the documentation of <c>azuread_conditional_access_policy</c> 3.x.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
/// <param name="side">The policy.</param>
internal sealed class PolicySession(PolicySide side)
{
    /// <summary>The path of the controls in Microsoft Graph.</summary>
    private const string Graph = "sessionControls.";

    /// <summary>The path of the controls in the azuread provider.</summary>
    private const string AzureAd = "session_controls.";

    /// <summary>
    /// Reads the controls that are on.
    /// </summary>
    /// <returns>The items.</returns>
    internal IEnumerable<PolicyItem> Read()
        => new[]
        {
            Frequency(),
            Control("Persistent browser session", "persistentBrowser", "mode", "persistent_browser_mode"),
            Control("App control", "cloudAppSecurity", "cloudAppSecurityType", "cloud_app_security_policy"),
            Switch("Application enforced restrictions", Find("applicationEnforcedRestrictions.isEnabled", "application_enforced_restrictions_enabled")),
            Switch("Resilience defaults disabled", Find("disableResilienceDefaults", "disable_resilience_defaults")),
        }.OfType<PolicyItem>();

    /// <summary>
    /// Finds an attribute.
    /// </summary>
    /// <param name="graph">The path below the session controls in Microsoft Graph.</param>
    /// <param name="azureAd">The attribute of the azuread provider.</param>
    /// <returns>The attribute.</returns>
    private StateNode Find(string graph, string azureAd) => side.Text(Graph + graph, AzureAd + azureAd);

    /// <summary>
    /// Reads a control that is only on or off.
    /// </summary>
    /// <param name="words">The words for it.</param>
    /// <param name="node">The switch.</param>
    /// <returns>The item, or <c>null</c> if it is off.</returns>
    private static PolicyItem? Switch(string words, StateNode node)
    {
        if (node.IsEmpty || node.Text == "false")
        {
            return null;
        }

        return node.Text == "true" ? new PolicyItem(string.Empty, words, words, node.Path) : PolicySide.Unreadable(node, words, isElement: false);
    }

    /// <summary>
    /// Reads a control with a mode.
    /// </summary>
    /// <param name="label">What it is.</param>
    /// <param name="block">The block in Microsoft Graph.</param>
    /// <param name="mode">The mode in the block.</param>
    /// <param name="azureAd">The mode in the azuread provider.</param>
    /// <returns>The item, or <c>null</c> if it is off.</returns>
    private PolicyItem? Control(string label, string block, string mode, string azureAd)
    {
        var enabled = Find(block + ".isEnabled", azureAd);
        var node = Find($"{block}.{mode}", azureAd);
        if (enabled.Text == "false" || (node.IsEmpty && enabled.IsEmpty))
        {
            return null;
        }

        var unreadable = enabled.Gap != StateGap.None ? enabled : node;
        return unreadable.Text is null ? PolicySide.Unreadable(unreadable, label, isElement: false) : new PolicyItem(label, null, node.Text!, node.Path);
    }

    /// <summary>
    /// Reads how often a sign-in is needed.
    /// </summary>
    /// <returns>The item, or <c>null</c> if the control is off.</returns>
    private PolicyItem? Frequency()
    {
        const string label = "Sign-in frequency";
        var enabled = side.Text(Graph + "signInFrequency.isEnabled", AzureAd + "sign_in_frequency");
        var value = Find("signInFrequency.value", "sign_in_frequency");
        var unit = Find("signInFrequency.type", "sign_in_frequency_period");
        var interval = Find("signInFrequency.frequencyInterval", "sign_in_frequency_interval");
        var kind = Find("signInFrequency.authenticationType", "sign_in_frequency_authentication_type");
        var hasNoValue = value.IsEmpty || value.Text == "0";
        var isEveryTime = interval.Text == "everyTime";
        if (enabled.Text == "false" || (hasNoValue && !isEveryTime && interval.Gap == StateGap.None && (enabled.IsEmpty || enabled.Text == "0")))
        {
            return null;
        }

        if (Array.Find([enabled, value, unit, interval, kind], node => node.Gap != StateGap.None) is { } unreadable)
        {
            return PolicySide.Unreadable(unreadable, label, isElement: false);
        }

        if (hasNoValue && !isEveryTime)
        {
            return PolicySide.Unreadable(value, label, isElement: false);
        }

        var often = isEveryTime ? "every time" : $"{value.Text} {unit.Text}";
        var words = kind.Text is null or "primaryAndSecondaryAuthentication" ? often : $"{often} ({kind.Text})";
        return new PolicyItem(label, words, words, value.Path);
    }
}
