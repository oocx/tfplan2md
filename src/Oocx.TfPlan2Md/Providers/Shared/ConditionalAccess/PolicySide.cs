using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// Reads a Conditional Access policy on one side of a change, from the names of Microsoft Graph or of the azuread provider.
/// </summary>
/// <remarks>
/// It remembers what it has read, so the flow can name every setting that it does not show.
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/graph/api/resources/conditionalaccesspolicy with the types
/// it links to, and the documentation of <c>azuread_conditional_access_policy</c> 3.x.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads every part of a policy (docs/features/171-html-output/).")]
internal sealed class PolicySide
{
    /// <summary>The value of an item that is known only after apply.</summary>
    private const string KnownAfterApply = "(known after apply)";

    /// <summary>The attributes that describe the policy and do not change what it does.</summary>
    private static readonly string[] Descriptions = ["id", "object_id", "displayName", "display_name", "description", "createdDateTime", "modifiedDateTime", "timeouts"];

    /// <summary>The policy.</summary>
    private readonly StateNode _policy;

    /// <summary>Whether the names are those of Microsoft Graph.</summary>
    private readonly bool _isGraph;

    /// <summary>The paths that were read, without positions.</summary>
    private readonly HashSet<string> _read = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="PolicySide"/> class.
    /// </summary>
    /// <param name="policy">The policy.</param>
    /// <param name="isGraph">Whether the names are those of Microsoft Graph.</param>
    internal PolicySide(StateNode policy, bool isGraph)
    {
        _policy = policy;
        _isGraph = isGraph;
        Conditions = PolicySetting.All.ConvertAll(setting => setting.Form == PolicySettingForm.Filter ? Filter(setting) : Values(setting));
        Controls =
        [
            .. List("grantControls.builtInControls", "grant_controls.built_in_controls", string.Empty),
            .. Strength(),
            .. List("grantControls.customAuthenticationFactors", "grant_controls.custom_authentication_factors", "Custom control"),
            .. List("grantControls.termsOfUse", "grant_controls.terms_of_use", "Terms of use"),
        ];
        Operator = Text("grantControls.operator", "grant_controls.operator");
        Session = [.. new PolicySession(this).Read()];
        State = List("state", "state", string.Empty);
        More = Leaves(policy).Where(path => !_read.Contains(path) && !IsDescription(path)).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Gets the items of each setting in <see cref="PolicySetting.All"/>.</summary>
    internal List<List<PolicyItem>> Conditions { get; }

    /// <summary>Gets the grant controls.</summary>
    internal List<PolicyItem> Controls { get; }

    /// <summary>Gets how the grant controls are combined: <c>AND</c> or <c>OR</c>.</summary>
    internal StateNode Operator { get; }

    /// <summary>Gets the session controls.</summary>
    internal List<PolicyItem> Session { get; }

    /// <summary>Gets the state as the only item; empty if the plan has none.</summary>
    internal List<PolicyItem> State { get; }

    /// <summary>Gets the paths of the settings that the flow does not show.</summary>
    internal IReadOnlyList<string> More { get; }

    /// <summary>
    /// Finds a setting.
    /// </summary>
    /// <param name="graphPath">The path in Microsoft Graph.</param>
    /// <param name="azureAdPath">The path in the azuread provider.</param>
    /// <returns>The setting; the part around it if that cannot be read.</returns>
    internal StateNode Text(string graphPath, string azureAdPath)
    {
        var path = _isGraph ? graphPath : azureAdPath;
        _read.Add(path);
        var node = _policy;
        foreach (var name in path.Split('.'))
        {
            node = node[name];
        }

        return node;
    }

    /// <summary>
    /// Creates an item for a value that cannot be read.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="label">What it is.</param>
    /// <param name="isElement">Whether it is an element of a list.</param>
    /// <returns>The item.</returns>
    internal static PolicyItem Unreadable(StateNode node, string label, bool isElement) => new(
        label,
        node.Gap == StateGap.None ? "Not understood" : null,
        node.Gap == StateGap.Unknown ? KnownAfterApply : SensitiveValueTokens.Placeholder,
        node.Path,
        node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap,
        isElement);

    /// <summary>
    /// Reads a list of values.
    /// </summary>
    /// <param name="graphPath">The path in Microsoft Graph.</param>
    /// <param name="azureAdPath">The path in the azuread provider.</param>
    /// <param name="label">What the values are.</param>
    /// <returns>The items.</returns>
    private List<PolicyItem> List(string graphPath, string azureAdPath, string label)
    {
        var node = Text(graphPath, azureAdPath);
        if (node.Gap != StateGap.None)
        {
            return [Unreadable(node, label, isElement: false)];
        }

        // Microsoft Graph writes a few lists as one text with commas.
        if (node.Text is { } text)
        {
            return text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(value => Item(graphPath, label, value, node.Path)).ToList();
        }

        return node.Filled().ConvertAll(item => item.Text is { } value ? Item(graphPath, label, value, item.Path) : Unreadable(item, label, isElement: true));
    }

    /// <summary>
    /// Creates an item for a value.
    /// </summary>
    /// <param name="graphPath">The Graph path of the setting.</param>
    /// <param name="label">What the value is.</param>
    /// <param name="value">The value.</param>
    /// <param name="path">The attribute path.</param>
    /// <returns>The item.</returns>
    private static PolicyItem Item(string graphPath, string label, string value, string path)
    {
        var words = PolicyWords.Of(graphPath, value);
        return new PolicyItem(PolicyWords.NameTheirKind(words) ? string.Empty : label, words, value, path);
    }

    /// <summary>
    /// Reads the values of a condition.
    /// </summary>
    /// <param name="setting">The setting.</param>
    /// <returns>The items; what an empty setting means if it has no value.</returns>
    private List<PolicyItem> Values(PolicySetting setting)
    {
        var items = List(setting.GraphPath, setting.AzureAdPath, setting.Label);
        if (items.Count > 0 || setting.Unset is not { } value)
        {
            return items;
        }

        var path = _isGraph ? setting.GraphPath : setting.AzureAdPath;
        return [Item(setting.GraphPath, setting.Label, value, path)];
    }

    /// <summary>
    /// Reads a filter. Its mode says in which of the two lists it belongs; without a readable mode it is in the first.
    /// </summary>
    /// <param name="setting">The setting.</param>
    /// <returns>The rule as the only item, or none.</returns>
    private List<PolicyItem> Filter(PolicySetting setting)
    {
        var mode = Text(setting.GraphPath + ".mode", setting.AzureAdPath + ".mode");
        var rule = Text(setting.GraphPath + ".rule", setting.AzureAdPath + ".rule");
        if (rule.IsEmpty || (mode.Text == "exclude") != setting.IsExclusion)
        {
            return [];
        }

        var label = mode.Text is "include" or "exclude" ? setting.Label : setting.Label + " with an unreadable mode";
        return [rule.Text is { } text ? new PolicyItem(label, null, text, rule.Path) : Unreadable(rule, label, isElement: false)];
    }

    /// <summary>
    /// Reads the authentication strength. The azuread provider and a reference in Microsoft Graph have a path before the ID.
    /// </summary>
    /// <returns>The strength as the only item, or none.</returns>
    private IEnumerable<PolicyItem> Strength()
    {
        const string label = "Authentication strength";
        var bound = _isGraph ? Text("grantControls.authenticationStrength@odata.bind", string.Empty) : null;
        var node = Text("grantControls.authenticationStrength.id", "grant_controls.authentication_strength_policy_id");
        node = node.IsEmpty && bound is not null ? bound : node;
        if (node.IsEmpty)
        {
            return [];
        }

        return [node.Text is { } id ? new PolicyItem(label, null, id.Split('/')[^1], node.Path) : Unreadable(node, label, isElement: false)];
    }

    /// <summary>
    /// Lists the paths of all settings that have a value.
    /// </summary>
    /// <param name="node">The part of the policy.</param>
    /// <param name="path">Its path without positions.</param>
    /// <returns>The paths.</returns>
    private IEnumerable<string> Leaves(StateNode node, string path = "")
    {
        // Of a block that cannot be read, the flow already says so for the settings that it knows there.
        if (node.IsEmpty || (node.Gap != StateGap.None && _read.Any(read => read.StartsWith(path + ".", StringComparison.Ordinal))))
        {
            return [];
        }

        var names = node.Names();
        if (names.Count > 0)
        {
            return names.SelectMany(name => Leaves(node[name], path.Length == 0 ? name : path + "." + name));
        }

        var items = node.IsContainer ? node.Items() : [];
        return items.Any(item => item.IsContainer) ? items.SelectMany(item => Leaves(item, path)) : [path];
    }

    /// <summary>
    /// Tells whether an attribute only describes the policy.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns><c>true</c> if it does not change what the policy does.</returns>
    private static bool IsDescription(string path) => path.Length == 0 || Descriptions.Contains(path.Split('.')[0]) || path.EndsWith("@odata.type", StringComparison.Ordinal);
}
