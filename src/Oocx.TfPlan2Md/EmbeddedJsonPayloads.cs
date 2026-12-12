using System;
using EmbeddedJsonResources;

namespace Oocx.TfPlan2Md;

/// <summary>
/// Provides access to generated embedded JSON payloads.
/// Related feature: docs/features/107-remove-scriban/reflection-removal-analysis.md.
/// </summary>
internal static class EmbeddedJsonPayloads
{
    /// <summary>
    /// Gets Azure role definitions JSON bytes.
    /// </summary>
    internal static ReadOnlySpan<byte> AzureRoleDefinitions => EmbeddedJsonResources.AzureRoleDefinitions.Utf8;

    /// <summary>
    /// Gets Microsoft Graph app roles JSON bytes.
    /// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
    /// </summary>
    internal static ReadOnlySpan<byte> MicrosoftGraphAppRoles => EmbeddedJsonResources.MicrosoftGraphAppRoles.Utf8;

    /// <summary>
    /// Gets the Microsoft Entra built-in role template catalog JSON bytes.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 5).
    /// </summary>
    internal static ReadOnlySpan<byte> EntraRoleTemplates => EmbeddedJsonResources.EntraRoleTemplates.Utf8;

    /// <summary>
    /// Gets the Microsoft first-party application catalog JSON bytes.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 5).
    /// </summary>
    internal static ReadOnlySpan<byte> FirstPartyApplications => EmbeddedJsonResources.FirstPartyApplications.Utf8;

    /// <summary>
    /// Gets AzAPI documentation mapping JSON bytes.
    /// </summary>
    internal static ReadOnlySpan<byte> AzureApiDocumentationMappings => EmbeddedJsonResources.AzureApiDocumentationMappings.Utf8;

    /// <summary>
    /// Resolves icon rules JSON payload by legacy resource name.
    /// </summary>
    /// <param name="resourceName">Legacy manifest resource name.</param>
    /// <param name="payload">Payload bytes when mapped; otherwise empty.</param>
    /// <returns><c>true</c> when the name is mapped.</returns>
    internal static bool TryGetIconRulesPayload(string resourceName, out ReadOnlySpan<byte> payload)
    {
        payload = resourceName switch
        {
            "Oocx.TfPlan2Md.Providers.Shared.Icons.azure-common-icons.json" => Azure_common_icons.Utf8,
            "Oocx.TfPlan2Md.Providers.AzureAD.Icons.azuread-icons.json" => Azuread_icons.Utf8,
            "Oocx.TfPlan2Md.Providers.AzureDevOps.Icons.azuredevops-icons.json" => Azuredevops_icons.Utf8,
            _ => default,
        };
        return !payload.IsEmpty;
    }
}
