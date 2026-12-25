using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Builds <see cref="RoleAssignmentViewModel"/> instances from Terraform plan data.
/// Related feature: docs/features/026-template-rendering-simplification/specification.md.
/// </summary>
internal static class RoleAssignmentViewModelFactory
{
    /// <summary>
    /// Terraform action name for delete operations.
    /// </summary>
    private const string DeleteAction = "delete";

    /// <summary>
    /// Terraform action name for update operations.
    /// For update (and replace) actions, an empty <c>attributeChanges</c> list indicates
    /// that all changes were suppressed by a filter (e.g., --ignore-case-changes).
    /// </summary>
    private const string UpdateAction = "update";

    /// <summary>
    /// Terraform action name for replace (destroy-then-recreate) operations.
    /// Like update, an empty list here means all changes were filtered.
    /// </summary>
    private const string ReplaceAction = "replace";

    /// <summary>
    /// Attribute name for scope values.
    /// </summary>
    private const string ScopeAttribute = "scope";

    /// <summary>
    /// Attribute name for role definition IDs.
    /// </summary>
    private const string RoleDefinitionIdAttribute = AzureRoleAssignmentAttributes.RoleDefinitionId;

    /// <summary>
    /// Attribute name for role definition names.
    /// </summary>
    private const string RoleDefinitionNameAttribute = AzureRoleAssignmentAttributes.RoleDefinitionName;

    /// <summary>
    /// Attribute name for principal IDs.
    /// </summary>
    private const string PrincipalIdAttribute = AzureRoleAssignmentAttributes.PrincipalId;

    /// <summary>
    /// Attribute name for principal types.
    /// </summary>
    private const string PrincipalTypeAttribute = AzureRoleAssignmentAttributes.PrincipalType;

    /// <summary>
    /// Principal type label for service principals.
    /// </summary>
    private const string ServicePrincipalType = "ServicePrincipal";

    /// <summary>
    /// The order of the attribute table: scope, role and principal first; the HTML view orders its rows the same way.
    /// </summary>
    internal static readonly IReadOnlyList<string> DesiredOrder =
    [
        ScopeAttribute,
        RoleDefinitionIdAttribute,
        PrincipalIdAttribute,
        PrincipalTypeAttribute,
        "name",
        "description",
        "condition",
        "skip_service_principal_aad_check",
        "delegated_managed_identity_resource_id"
    ];

    /// <summary>
    /// Builds only the summary details of a role assignment, for a report that writes the rest itself.
    /// </summary>
    /// <param name="change">The resource change, masked.</param>
    /// <param name="action">The Terraform action string.</param>
    /// <param name="principalMapper">Mapper for principal name resolution, or <c>null</c>.</param>
    /// <param name="scopeFormatter">Optional formatter for enriched scope display.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for Azure role definition names.</param>
    /// <param name="identity">The identity services of the run, or <c>null</c>.</param>
    /// <returns>The summary details.</returns>
    internal static DisplayValue BuildSummaryDetails(
        ResourceChange change,
        string action,
        IPrincipalMapper? principalMapper,
        EnrichedAzureScopeFormatter? scopeFormatter,
        IRoleDefinitionResolver? roleDefinitionResolver,
        MarkdownGeneration.Identity.IdentityServices? identity)
    {
        var useBefore = action is DeleteAction or TerraformActions.Forget;
        var state = (useBefore ? change.Change.Before : change.Change.After) as JsonElement?;
        var resolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
        return BuildDetails(
            action,
            GetScopeInfo(state),
            GetRoleInfo(state, change.Address, resolver),
            GetPrincipalInfo(state, principalMapper ?? new NullPrincipalMapper(), change.Address),
            scopeFormatter,
            change.Address,
            identity);
    }

    /// <summary>
    /// Creates a view model for the provided role assignment change.
    /// </summary>
    /// <param name="change">The resource change containing before/after state.</param>
    /// <param name="action">The Terraform action string.</param>
    /// <param name="attributeChanges">The attribute changes for this resource.</param>
    /// <param name="principalMapper">Mapper for principal name resolution. Defaults to a no-op mapper when null.</param>
    /// <param name="scopeFormatter">Optional formatter for enriched scope display.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for Azure role definition names.</param>
    /// <param name="excludeCondition">
    /// Whether to leave out the <c>condition</c> and <c>condition_version</c> rows because the
    /// condition section shows them (docs/features/159-abac-condition-display/specification.md, P1, P5).
    /// </param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length and value resolution.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry for provider-aware icon lookup.</param>
    /// <returns>Populated <see cref="RoleAssignmentViewModel"/>.</returns>
    public static RoleAssignmentViewModel Build(
        ResourceChange change,
        string action,
        IReadOnlyList<AttributeChangeModel> attributeChanges,
        IPrincipalMapper? principalMapper = null,
        EnrichedAzureScopeFormatter? scopeFormatter = null,
        IRoleDefinitionResolver? roleDefinitionResolver = null,
        bool excludeCondition = false,
        ValueFormatterRegistry? valueFormatterRegistry = null,
        IconProviderRegistry? iconProviderRegistry = null)
    {
        var resolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
        var effectivePrincipalMapper = principalMapper ?? new NullPrincipalMapper();
        var beforeState = change.Change.Before as JsonElement?;
        var afterState = change.Change.After as JsonElement?;

        var useBefore = action is DeleteAction or TerraformActions.Forget;
        var activeState = useBefore ? beforeState : afterState;
        var alternateState = useBefore ? afterState : beforeState;
        var description = ExtractDescription(activeState);
        var isDescriptionLarge = IsLargeDescription(
            attributeChanges, description, change.ProviderName, change.Type, valueFormatterRegistry);

        var beforeScope = GetScopeInfo(beforeState);
        var afterScope = GetScopeInfo(afterState);
        var beforeRole = GetRoleInfo(beforeState, change.Address, resolver);
        var afterRole = GetRoleInfo(afterState, change.Address, resolver);
        var beforePrincipal = GetPrincipalInfo(beforeState, effectivePrincipalMapper, change.Address);
        var afterPrincipal = GetPrincipalInfo(afterState, effectivePrincipalMapper, change.Address);

        var activeScope = useBefore ? beforeScope : afterScope;
        var activeRole = useBefore ? beforeRole : afterRole;
        var activePrincipal = useBefore ? beforePrincipal : afterPrincipal;

        var identity = valueFormatterRegistry?.Identity;
        var summaryText = WriteDetails(BuildDetails(action, activeScope, activeRole, activePrincipal, scopeFormatter, change.Address, identity), identity);

        // Use BuildDefaultAttributes() only when no pre-built attribute list is provided,
        // UNLESS the action is update or replace. For update/replace, an empty list means
        // all changes were suppressed by a filter (e.g., --ignore-case-changes) — in that
        // case the attribute table should be empty, not re-populated from raw resource data.
        // For create, delete, no-op, and other actions the empty-list fallback is preserved.
        // Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
        var allAttributes = ShouldUseDefaultAttributes(action, attributeChanges)
            ? BuildDefaultAttributes(activeState, alternateState, change.ProviderName, change.Type, valueFormatterRegistry)
            : attributeChanges;

        var smallAttrs = new List<RoleAssignmentAttributeViewModel>();
        var largeAttrs = new List<RoleAssignmentAttributeViewModel>();

        foreach (var attr in allAttributes.Where(attr => !excludeCondition || !IsConditionAttribute(attr.Name)))
        {
            var beforeValue = FormatRoleValue(
                attr.Name,
                beforeState,
                beforeScope,
                beforeRole,
                beforePrincipal,
                scopeFormatter,
                change.Address,
                change.ProviderName,
                valueFormatterRegistry,
                iconProviderRegistry);
            var afterValue = FormatRoleValue(
                attr.Name,
                afterState,
                afterScope,
                afterRole,
                afterPrincipal,
                scopeFormatter,
                change.Address,
                change.ProviderName,
                valueFormatterRegistry,
                iconProviderRegistry);

            if (string.IsNullOrWhiteSpace(beforeValue) && string.IsNullOrWhiteSpace(afterValue))
            {
                continue;
            }

            var attrViewModel = new RoleAssignmentAttributeViewModel
            {
                Name = attr.Name,
                Before = beforeValue,
                After = afterValue
            };

            if (attr.IsLarge)
            {
                largeAttrs.Add(attrViewModel);
            }
            else
            {
                smallAttrs.Add(attrViewModel);
            }
        }

        var orderedSmall = OrderAttributes(smallAttrs);
        var orderedLarge = OrderAttributes(largeAttrs);

        return new RoleAssignmentViewModel
        {
            ResourceName = ExtractResourceName(change.Address),
            Description = description,
            IsDescriptionLarge = isDescriptionLarge,
            SummaryText = summaryText,
            SmallAttributes = orderedSmall,
            LargeAttributes = orderedLarge
        };
    }

    /// <summary>
    /// Checks whether an attribute belongs to the condition section.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>Whether the attribute is the condition or its version.</returns>
    private static bool IsConditionAttribute(string name)
        => name is AzureRoleAssignmentAttributes.Condition or AzureRoleAssignmentAttributes.ConditionVersion;

    /// <summary>
    /// Extracts the resource name from the full address (last component after the last dot).
    /// </summary>
    private static string ExtractResourceName(string address)
    {
        if (string.IsNullOrEmpty(address))
        {
            return address;
        }

        var lastDot = address.LastIndexOf('.', StringComparison.Ordinal);
        return lastDot >= 0 && lastDot < address.Length - 1
            ? address[(lastDot + 1)..]
            : address;
    }

    /// <summary>
    /// Extracts the description field from the state.
    /// </summary>
    private static string? ExtractDescription(JsonElement? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!element.TryGetProperty("description", out var desc) || desc.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = desc.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>
    /// Writes the summary details as the markdown report's summary HTML.
    /// </summary>
    /// <param name="details">The details.</param>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <returns>The summary HTML after the em dash.</returns>
    private static string WriteDetails(DisplayValue details, MarkdownGeneration.Identity.IdentityServices? identity)
        => DisplayValueMarkdown.RoleAssignmentSummary(details, identity?.Markers);

    /// <summary>
    /// Builds the summary details combining principal, role, and scope information.
    /// </summary>
    /// <param name="action">The Terraform action string.</param>
    /// <param name="scope">The parsed scope information.</param>
    /// <param name="role">The resolved role information.</param>
    /// <param name="principal">The resolved principal information.</param>
    /// <param name="scopeFormatter">Optional formatter for display name enrichment.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <param name="identity">The run's identity services, for the legend (feature 147).</param>
    /// <returns>The details for the role assignment.</returns>
    private static DisplayValue BuildDetails(
        string action,
        Platforms.Azure.ScopeInfo scope,
        RoleInfo role,
        PrincipalInfo principal,
        EnrichedAzureScopeFormatter? scopeFormatter,
        string resourceAddress,
        MarkdownGeneration.Identity.IdentityServices? identity)
    {
        var principalReference = principal.Source is null ? null : identity?.NameReference(principal.Id, principal.Name, principal.Source);
        var principalPart = DisplayPart.ForName(
            MarkdownGeneration.Identity.IdentityServices.Label(GetPrincipalIcon(principal.Type), principal.Name),
            principalReference);
        var rolePart = DisplayPart.ForName(
            $"🛡️{NonBreakingSpace}{role.Name}",
            AzureSummaryIdentities.ForRole(identity, role.Name, role.Id, role.Source));
        var scopeParts = BuildScopeDetails(scope, scopeFormatter, resourceAddress).Parts;

        return action switch
        {
            ReplaceAction or TerraformActions.ReplaceKeep => new([DisplayPart.Plain("recreate as "), principalPart, DisplayPart.Plain(" → "), rolePart, DisplayPart.Plain(" on "), .. scopeParts]),
            DeleteAction => new([DisplayPart.Plain("remove "), rolePart, DisplayPart.Plain(" on "), .. scopeParts, DisplayPart.Plain(" from "), principalPart]),
            TerraformActions.Forget => new([DisplayPart.Plain("forget "), rolePart, DisplayPart.Plain(" on "), .. scopeParts, DisplayPart.Plain(" from "), principalPart]),
            _ => new([principalPart, DisplayPart.Plain(" → "), rolePart, DisplayPart.Plain(" on "), .. scopeParts]),
        };
    }

    /// <summary>
    /// Builds the scope of the summary details with icon formatting for resource group scopes.
    /// </summary>
    /// <param name="scope">The parsed scope information.</param>
    /// <param name="scopeFormatter">Optional formatter for display name enrichment.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <returns>The scope.</returns>
    private static DisplayValue BuildScopeDetails(
        Platforms.Azure.ScopeInfo scope,
        EnrichedAzureScopeFormatter? scopeFormatter,
        string resourceAddress)
    {
        if (scope.Level == ScopeLevel.ResourceGroup)
        {
            return SummaryDisplay("resource_group_name", scope.ResourceGroup ?? scope.SummaryName);
        }

        if (scope.Level == ScopeLevel.Subscription)
        {
            var subscriptionId = scope.SubscriptionId ?? scope.SummaryName;
            var subscription = scopeFormatter?.SubscriptionSummary(subscriptionId, resourceAddress) ?? SummaryDisplay("subscription_id", subscriptionId);
            return subscription.Surround("subscription ");
        }

        var label = DisplayPart.Plain(scope.SummaryLabel) with { IsVerbatimInMarkdown = true };
        if (scope.Level == ScopeLevel.ManagementGroup)
        {
            return new([label, scopeFormatter?.ManagementGroupPart(scope.Name, resourceAddress) ?? DisplayPart.Code(AzureLabelFormatter.FormatManagementGroupLabel(scope.SummaryName))]);
        }

        return new([label, DisplayPart.Code(scope.SummaryName)]);
    }

    /// <summary>
    /// Formats a role assignment attribute value for display.
    /// </summary>
    /// <param name="attrName">The attribute name to format.</param>
    /// <param name="state">The JSON element to read from.</param>
    /// <param name="scope">The parsed scope information.</param>
    /// <param name="role">The resolved role information.</param>
    /// <param name="principal">The resolved principal information.</param>
    /// <param name="scopeFormatter">Optional scope formatter for display name enrichment.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted value for the attribute, or null when unavailable.</returns>
    [SuppressMessage(
        "Maintainability",
        "CA1502:Avoid excessive complexity",
        Justification = "Baseline for docs/features/046-code-quality-metrics-enforcement/.")]
    private static string? FormatRoleValue(
        string attrName,
        JsonElement? state,
        ScopeInfo scope,
        RoleInfo role,
        PrincipalInfo principal,
        EnrichedAzureScopeFormatter? scopeFormatter,
        string resourceAddress,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return attrName switch
        {
            ScopeAttribute => FormatScopeValue(scope, scopeFormatter, resourceAddress),
            RoleDefinitionIdAttribute => FormatRoleDefinitionIdValue(role, providerName, valueFormatterRegistry?.Identity),
            PrincipalIdAttribute => FormatResolvedPrincipal(principal, valueFormatterRegistry?.Identity) ?? FormatPrincipalIdValue(principal),
            PrincipalTypeAttribute => FormatPrincipalTypeValue(element, providerName),
            RoleDefinitionNameAttribute => FormatRoleDefinitionNameValue(element, providerName),
            _ => FormatDefaultValue(element, attrName, providerName, valueFormatterRegistry, iconProviderRegistry)
        };
    }

    /// <summary>
    /// Formats the scope attribute for table display.
    /// </summary>
    /// <param name="scope">The parsed scope information.</param>
    /// <param name="scopeFormatter">Optional scope formatter for display name enrichment.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <returns>Formatted scope string.</returns>
    private static string? FormatScopeValue(
        ScopeInfo scope,
        EnrichedAzureScopeFormatter? scopeFormatter,
        string resourceAddress)
    {
        var subscriptionLabel = scopeFormatter?.GetSubscriptionTableLabel(scope.SubscriptionId, resourceAddress);
        var managementGroupLabel = scope.Level == ScopeLevel.ManagementGroup && scopeFormatter is not null
            ? scopeFormatter.GetManagementGroupScopeLabel(scope.Name, resourceAddress)
            : null;
        return FormatAzureScopeForTable(scope, subscriptionLabel, managementGroupLabel);
    }

    /// <summary>
    /// Formats the role definition attribute using resolved role info.
    /// </summary>
    /// <param name="role">The resolved role information.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <returns>Formatted role definition string.</returns>
    /// <param name="identity">The run's identity services, for name-only cells (feature 147).</param>
    private static string? FormatRoleDefinitionIdValue(RoleInfo role, string? providerName, MarkdownGeneration.Identity.IdentityServices? identity)
    {
        if (role.Source is not null
            && !string.IsNullOrWhiteSpace(role.Name)
            && identity?.NameDisplay(MarkdownGeneration.Identity.IdentityIcons.Role, role.Name, role.Id, role.Source) is { } resolved)
        {
            return DisplayValueMarkdown.TableCell(resolved, identity.Markers);
        }

        var roleName = !string.IsNullOrWhiteSpace(role.Name)
            ? FormatAttributeValueTable(RoleDefinitionNameAttribute, role.Name, providerName)
            : string.Empty;
        var roleId = !string.IsNullOrWhiteSpace(role.Id)
            ? FormatCodeTable(role.Id)
            : string.Empty;

        if (string.IsNullOrWhiteSpace(roleName) && string.IsNullOrWhiteSpace(roleId))
        {
            return null;
        }
        if (string.IsNullOrWhiteSpace(roleId))
        {
            return roleName;
        }
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return roleId;
        }

        return $"{roleName} ({roleId})";
    }

    /// <summary>
    /// Formats a mapped principal as a name-only cell while identity resolution is active (feature 147).
    /// </summary>
    /// <param name="principal">The principal.</param>
    /// <param name="identity">The run's identity services.</param>
    /// <returns>The cell, or <c>null</c>.</returns>
    private static string? FormatResolvedPrincipal(PrincipalInfo principal, MarkdownGeneration.Identity.IdentityServices? identity)
    {
        if (principal.Source is null || identity is null)
        {
            return null;
        }

        var icon = GetPrincipalIcon(principal.Type);
        return identity.NameDisplay(icon, principal.Name, principal.Id, principal.Source) is { } name
            ? DisplayValueMarkdown.TableCell(name, identity.Markers)
            : null;
    }

    /// <summary>
    /// Returns the words for a principal type.
    /// </summary>
    /// <param name="type">The type as Azure names it.</param>
    /// <returns>The label.</returns>
    private static string PrincipalTypeLabel(string type) => type == ServicePrincipalType ? "Service Principal" : type;

    /// <summary>
    /// Returns the display value of a principal no mapping names: its ID with the icon and words of its type, so a
    /// reviewer at least sees what kind of identity gets the role.
    /// </summary>
    /// <param name="state">The masked state of the side that shows the principal.</param>
    /// <param name="principalMapper">The principal mapper.</param>
    /// <param name="address">The resource address.</param>
    /// <returns>The value, or <c>null</c> when the principal has a name or its type is unknown or masked.</returns>
    internal static DisplayValue? UnmappedPrincipalDisplay(object? state, IPrincipalMapper principalMapper, string address)
    {
        var principal = GetPrincipalInfo(state as JsonElement?, principalMapper, address);
        return principal.Id.Length == 0 || principal.Type.Length == 0 || SensitiveValueTokens.IsToken(principal.Id) || SensitiveValueTokens.IsToken(principal.Type)
            || !string.Equals(principal.Name, principal.Id, StringComparison.OrdinalIgnoreCase)
            ? null
            : new DisplayValue([
                DisplayPart.Code(MarkdownGeneration.Identity.IdentityServices.Label(GetPrincipalIcon(principal.Type), principal.Id)),
                DisplayPart.Plain($" ({PrincipalTypeLabel(principal.Type)})"),
            ]);
    }

    /// <summary>
    /// Formats the principal ID attribute with icons and type information.
    /// </summary>
    /// <param name="principal">The resolved principal information.</param>
    /// <returns>Formatted principal string.</returns>
    private static string? FormatPrincipalIdValue(PrincipalInfo principal)
    {
        var principalIcon = GetPrincipalIcon(principal.Type);
        var typeLabel = PrincipalTypeLabel(principal.Type);

        var namePart = principal.Name;
        var hasTypeAlready = !string.IsNullOrWhiteSpace(namePart)
            && !string.IsNullOrWhiteSpace(typeLabel)
            && namePart.TrimEnd().EndsWith($"({typeLabel})", StringComparison.Ordinal);

        var decoratedName = !string.IsNullOrWhiteSpace(namePart) && !string.IsNullOrWhiteSpace(typeLabel) && !hasTypeAlready
            ? $"{namePart} ({typeLabel})"
            : namePart;

        var needsIconPrefix = !string.IsNullOrWhiteSpace(principalIcon)
            && !string.IsNullOrWhiteSpace(decoratedName)
            && !decoratedName.StartsWith(principalIcon, StringComparison.Ordinal);

        string nameAndType;
        if (string.IsNullOrWhiteSpace(decoratedName))
        {
            nameAndType = string.Empty;
        }
        else if (needsIconPrefix)
        {
            nameAndType = $"{principalIcon}{NonBreakingSpace}{decoratedName}";
        }
        else
        {
            nameAndType = decoratedName;
        }

        var nameValue = !string.IsNullOrWhiteSpace(nameAndType)
            ? FormatCodeTable(nameAndType)
            : string.Empty;

        var idValue = !string.IsNullOrWhiteSpace(principal.Id)
            ? $"[{FormatCodeTable(principal.Id)}]"
            : string.Empty;

        var text = nameValue;
        if (!string.IsNullOrWhiteSpace(idValue))
        {
            text = string.IsNullOrWhiteSpace(text) ? idValue : $"{text} {idValue}";
        }

        return !string.IsNullOrWhiteSpace(text) ? text : null;
    }

    /// <summary>
    /// Formats the principal type attribute.
    /// </summary>
    /// <param name="element">The JSON element to read from.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <returns>Formatted principal type value.</returns>
    private static string? FormatPrincipalTypeValue(JsonElement element, string? providerName)
    {
        if (!TryGetStringProperty(element, PrincipalTypeAttribute, out var value))
        {
            return null;
        }

        return FormatAttributeValueTable(PrincipalTypeAttribute, value, providerName);
    }

    /// <summary>
    /// Formats the role definition name attribute.
    /// </summary>
    /// <param name="element">The JSON element to read from.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <returns>Formatted role definition name value.</returns>
    private static string? FormatRoleDefinitionNameValue(JsonElement element, string? providerName)
    {
        if (!TryGetStringProperty(element, RoleDefinitionNameAttribute, out var value))
        {
            return null;
        }

        return FormatAttributeValueTable(RoleDefinitionNameAttribute, value, providerName);
    }

    /// <summary>
    /// Formats a default scalar attribute when no special handling exists; returns null for nested objects/arrays
    /// so structured attributes fall through to the generic resource renderer table.
    /// </summary>
    /// <param name="element">The JSON element to read from.</param>
    /// <param name="attrName">The attribute name to format.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted attribute value.</returns>
    private static string? FormatDefaultValue(
        JsonElement element,
        string attrName,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (!element.TryGetProperty(attrName, out var prop))
        {
            return null;
        }

        if (prop.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.Object or JsonValueKind.Array)
        {
            return null;
        }

        var value = prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => prop.ToString()
        };

        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return valueFormatterRegistry is not null || iconProviderRegistry is not null
            ? FormatAttributeValueTableWithRegistry(attrName, value, providerName, valueFormatterRegistry, iconProviderRegistry)
            : FormatAttributeValueTable(attrName, value, providerName);
    }

    /// <summary>
    /// Determines whether the role assignment description should render in the large-values section
    /// rather than the pre-table summary paragraph.
    /// </summary>
    /// <param name="attributeChanges">Precomputed attribute changes.</param>
    /// <param name="description">Extracted description text.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns><c>true</c> if description is large or multiline; otherwise <c>false</c>.</returns>
    private static bool IsLargeDescription(
        IReadOnlyList<AttributeChangeModel> attributeChanges,
        string? description,
        string providerName,
        string resourceType,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        return attributeChanges.Any(a => string.Equals(a.Name, "description", StringComparison.Ordinal) && a.IsLarge)
            || (!string.IsNullOrWhiteSpace(description)
                && IsLargeValue(description, providerName, resourceType, "description", valueFormatterRegistry));
    }

    /// <summary>
    /// Determines whether fallback attribute extraction from raw state should run.
    /// </summary>
    /// <param name="action">The Terraform action.</param>
    /// <param name="attributeChanges">Precomputed attribute changes.</param>
    /// <returns><c>true</c> for non-update/replace actions when <paramref name="attributeChanges"/> is empty.</returns>
    private static bool ShouldUseDefaultAttributes(string action, IReadOnlyList<AttributeChangeModel> attributeChanges)
        => attributeChanges.Count == 0 && action is not (UpdateAction or ReplaceAction or TerraformActions.ReplaceKeep);

    /// <summary>
    /// Attempts to read a string property from a JSON element.
    /// </summary>
    /// <param name="element">The JSON element to read from.</param>
    /// <param name="propertyName">The property name to read.</param>
    /// <param name="value">The extracted string value.</param>
    /// <returns>True when the property was found and non-empty.</returns>
    private static bool TryGetStringProperty(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;

        if (!element.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var rawValue = prop.GetString();
        if (string.IsNullOrEmpty(rawValue))
        {
            return false;
        }

        value = rawValue;
        return true;
    }

    /// <summary>
    /// Builds default attributes from all non-null state keys when no precomputed attribute changes exist.
    /// </summary>
    /// <param name="activeState">Primary JSON state object for the action.</param>
    /// <param name="alternateState">Secondary JSON state object when present.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for large-value classification.</param>
    /// <returns>Attribute change models representing every non-null top-level key in state.</returns>
    private static AttributeChangeModel[] BuildDefaultAttributes(
        JsonElement? activeState,
        JsonElement? alternateState,
        string? providerName,
        string? resourceType,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var attributes = new List<AttributeChangeModel>();

        void Collect(JsonElement? state)
        {
            if (state is not JsonElement obj || obj.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            foreach (var prop in obj.EnumerateObject())
            {
                if (prop.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                    || string.Equals(prop.Name, "_tfplan2md_metadata", StringComparison.OrdinalIgnoreCase)
                    || !seen.Add(prop.Name))
                {
                    continue;
                }

                var raw = prop.Value.ValueKind == JsonValueKind.String ? prop.Value.GetString() : prop.Value.GetRawText();
                attributes.Add(new AttributeChangeModel
                {
                    Name = prop.Name,
                    Before = null,
                    After = null,
                    IsSensitive = false,
                    IsLarge = IsLargeValue(raw, providerName, resourceType, prop.Name, valueFormatterRegistry)
                });
            }
        }

        Collect(activeState);
        Collect(alternateState);

        return attributes.ToArray();
    }

    /// <summary>
    /// Orders attributes by the desired order, with unspecified attributes at the end.
    /// </summary>
    private static List<RoleAssignmentAttributeViewModel> OrderAttributes(List<RoleAssignmentAttributeViewModel> attributes)
    {
        var ordered = new List<RoleAssignmentAttributeViewModel>();
        var remaining = new HashSet<RoleAssignmentAttributeViewModel>(attributes);

        foreach (var desiredName in DesiredOrder)
        {
            var match = attributes.Find(a => string.Equals(a.Name, desiredName, StringComparison.Ordinal));
            if (match != null)
            {
                ordered.Add(match);
                remaining.Remove(match);
            }
        }

        ordered.AddRange(remaining);
        return ordered;
    }

    /// <summary>
    /// Extracts scope information from the state using Azure helpers.
    /// </summary>
    private static Platforms.Azure.ScopeInfo GetScopeInfo(JsonElement? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return Platforms.Azure.ScopeInfo.Empty;
        }

        if (!element.TryGetProperty(ScopeAttribute, out var scopeProp) || scopeProp.ValueKind != JsonValueKind.String)
        {
            return Platforms.Azure.ScopeInfo.Empty;
        }

        var scopeValue = scopeProp.GetString();
        return AzureScopeParser.Parse(scopeValue);
    }

    /// <summary>
    /// Extracts role information from the state.
    /// </summary>
    private static RoleInfo GetRoleInfo(
        JsonElement? state,
        string resourceAddress,
        IRoleDefinitionResolver roleDefinitionResolver)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return new RoleInfo(string.Empty, string.Empty);
        }

        var roleDefId = element.TryGetProperty(RoleDefinitionIdAttribute, out var idProp) && idProp.ValueKind == JsonValueKind.String
            ? idProp.GetString() ?? string.Empty
            : string.Empty;

        var roleDefName = element.TryGetProperty(RoleDefinitionNameAttribute, out var nameProp) && nameProp.ValueKind == JsonValueKind.String
            ? nameProp.GetString() ?? string.Empty
            : string.Empty;

        // Use the same logic as the template helper to get consistent output
        var roleInfo = roleDefinitionResolver.GetRoleDefinition(roleDefId, roleDefName, resourceAddress);

        return new RoleInfo(roleInfo.Name, roleInfo.Id, roleInfo.Source);
    }

    /// <summary>
    /// Extracts principal information from the state.
    /// </summary>
    /// <param name="state">JSON element containing principal information.</param>
    /// <param name="principalMapper">Mapper used to resolve principal names.</param>
    /// <param name="resourceAddress">Terraform resource address for diagnostic tracking of failed resolutions.</param>
    /// <returns>Resolved principal name, id, and type information for formatting.</returns>
    private static PrincipalInfo GetPrincipalInfo(JsonElement? state, IPrincipalMapper principalMapper, string resourceAddress)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return new PrincipalInfo(string.Empty, string.Empty, string.Empty);
        }

        var principalId = element.TryGetProperty(PrincipalIdAttribute, out var idProp) && idProp.ValueKind == JsonValueKind.String
            ? idProp.GetString() ?? string.Empty
            : string.Empty;

        var principalType = element.TryGetProperty(PrincipalTypeAttribute, out var typeProp) && typeProp.ValueKind == JsonValueKind.String
            ? typeProp.GetString() ?? string.Empty
            : string.Empty;

        if (string.IsNullOrEmpty(principalType)
            && !string.IsNullOrEmpty(principalId)
            && principalMapper.TryGetPrincipalType(principalId, out var inferredType)
            && !string.IsNullOrEmpty(inferredType))
        {
            principalType = inferredType;
        }

        var principalName = !string.IsNullOrEmpty(principalId)
            ? principalMapper.GetName(principalId, principalType, resourceAddress) ?? principalId
            : string.Empty;

        return new PrincipalInfo(principalName, principalId, principalType, GetPrincipalSource(principalId, principalName, principalMapper));
    }

    /// <summary>
    /// Returns the legend source of a mapped principal: its mapping file section (feature 147).
    /// </summary>
    /// <param name="principalId">The principal ID.</param>
    /// <param name="principalName">The resolved name.</param>
    /// <param name="principalMapper">The principal mapper.</param>
    /// <returns>The source, or <c>null</c> when the principal is not mapped.</returns>
    private static string? GetPrincipalSource(string principalId, string principalName, IPrincipalMapper principalMapper)
    {
        if (string.IsNullOrEmpty(principalId) || string.Equals(principalName, principalId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return PrincipalMappingSources.ForType(principalMapper.TryGetPrincipalType(principalId, out var mappedType) ? mappedType : null);
    }

    private sealed record RoleInfo(string Name, string Id, string? Source = null);

    private sealed record PrincipalInfo(string Name, string Id, string Type, string? Source = null);
}
