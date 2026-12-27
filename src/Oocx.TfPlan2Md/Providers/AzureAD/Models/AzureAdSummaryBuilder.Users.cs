using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Models;

/// <summary>
/// User-focused summary builders for Azure AD resources.
/// Related feature: docs/features/053-azuread-resources-enhancements/specification.md.
/// </summary>
internal static partial class AzureAdSummaryBuilder
{
    /// <summary>
    /// Builds the summary details for Azure AD user resources.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildUserSummary(
        ResourceChangeModel model,
        object? state,
        IconProviderRegistry? iconProviderRegistry)
    {
        var displayName = JsonStateReader.GetStringProperty(state, "display_name");
        var upn = JsonStateReader.GetStringProperty(state, "user_principal_name");
        var mail = JsonStateReader.GetStringProperty(state, "mail");
        return DisplayValue.Join(
            " ",
            FormatOptionalValue(model, "display_name", displayName, iconProviderRegistry),
            FormatOptionalValue(model, "user_principal_name", upn, iconProviderRegistry)?.Surround("(", ")"),
            FormatOptionalValue(model, "mail", mail, iconProviderRegistry)) ?? DisplayValue.Code(model.Name);
    }

    /// <summary>
    /// Builds the summary details for Azure AD service principal resources.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildServicePrincipalSummary(
        ResourceChangeModel model,
        object? state,
        IconProviderRegistry? iconProviderRegistry)
    {
        var displayName = JsonStateReader.GetStringProperty(state, "display_name");
        var appId = JsonStateReader.GetStringProperty(state, "application_id");
        var description = JsonStateReader.GetStringProperty(state, "description");

        // The application's name, unless it repeats the name that the line already shows.
        var applicationName = SummaryLineIdentity.Resolve(model, "application_id", appId);
        var application = applicationName is null || string.Equals(applicationName.Identity!.Name, displayName, StringComparison.Ordinal)
            ? FormatOptionalValue(model, "application_id", appId, iconProviderRegistry)?.WithIdentity(SummaryLineIdentity.Ambiguity(model, "application_id", appId))
            : new DisplayValue([applicationName]);

        return DisplayValue.Join(
            " ",
            FormatOptionalValue(model, "display_name", displayName, iconProviderRegistry),
            application?.Surround("(", ")"),
            FormatDescription(description)) ?? DisplayValue.Code(model.Name);
    }

    /// <summary>
    /// Builds the summary details for Azure AD invitation resources.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildInvitationSummary(
        ResourceChangeModel model,
        object? state,
        IconProviderRegistry? iconProviderRegistry)
    {
        var email = JsonStateReader.GetStringProperty(state, "user_email_address");
        var userType = JsonStateReader.GetStringProperty(state, "user_type");
        return DisplayValue.Join(
            " ",
            FormatOptionalValue(model, "user_email_address", email, iconProviderRegistry),
            string.IsNullOrWhiteSpace(userType) ? null : DisplayValue.Code(userType).Surround("(", ")")) ?? DisplayValue.Code(model.Name);
    }

    /// <summary>
    /// Formats a description, which stands on the line as text.
    /// </summary>
    /// <param name="description">The description, or <c>null</c>.</param>
    /// <returns>The value, or <c>null</c> for no description.</returns>
    private static DisplayValue? FormatDescription(string? description)
        => string.IsNullOrWhiteSpace(description) ? null : new DisplayValue([DisplayPart.Plain(description)]);
}
