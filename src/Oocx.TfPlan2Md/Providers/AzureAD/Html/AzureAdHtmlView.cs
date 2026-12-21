using System.Collections.Generic;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Html;

/// <summary>
/// The HTML view of an Azure AD resource type whose generic card already shows what the markdown view shows: the
/// provider's summary line with resolved names, and the attribute table with formatted values.
/// </summary>
/// <remarks>
/// It adds nothing; registering it removes the "specialised view not yet available" note.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="resourceType">The Terraform resource type.</param>
internal sealed class AzureAdHtmlView(string resourceType) : IHtmlResourceView
{
    /// <summary>The types without parts of their own.</summary>
    private static readonly string[] GenericTypes =
    [
        "azuread_user",
        "azuread_group_without_members",
        "azuread_group_member",
        "azuread_service_principal",
        "azuread_invitation",
        "azuread_app_role_assignment",
        "azuread_directory_role_assignment",
        "azuread_service_principal_delegated_permission_grant",
    ];

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <summary>
    /// Creates the views of the types without parts of their own.
    /// </summary>
    /// <returns>The views.</returns>
    internal static IEnumerable<IHtmlResourceView> CreateAll()
    {
        foreach (var type in GenericTypes)
        {
            yield return new AzureAdHtmlView(type);
        }
    }

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change) => new();
}
