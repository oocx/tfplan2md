using System.Linq;
using System.Text;

namespace Oocx.TfPlan2Md.Diagnostics;

/// <summary>
/// Helper routines for formatting diagnostic markdown sections.
/// Related feature: docs/features/110-refactoring-opportunities/tasks.md.
/// </summary>
internal static partial class DiagnosticMarkdownFormatter
{
    private static void AppendPrincipalMappingFailureDiagnostics(StringBuilder sb, DiagnosticReport report)
    {
        if (!report.PrincipalMappingFileExists.HasValue && !report.PrincipalMappingErrorType.HasValue)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("**Diagnostic Details:**");
        AppendPrincipalMappingFileStatus(sb, report);
        AppendPrincipalMappingErrorDetails(sb, report);
        PrincipalMappingSolutionsMarkdown.Append(sb, report.PrincipalMappingErrorType);
    }

    private static void AppendPrincipalMappingFileStatus(StringBuilder sb, DiagnosticReport report)
    {
        if (report.PrincipalMappingFileExists.HasValue)
        {
            sb.Append("- File exists: ");
            sb.AppendLine(report.PrincipalMappingFileExists.Value ? "✅" : "❌");
        }

        if (report.PrincipalMappingDirectoryExists.HasValue)
        {
            sb.Append("- Directory exists: ");
            sb.AppendLine(report.PrincipalMappingDirectoryExists.Value ? "✅" : "❌");
        }
    }

    private static void AppendPrincipalMappingErrorDetails(StringBuilder sb, DiagnosticReport report)
    {
        if (report.PrincipalMappingErrorType.HasValue)
        {
            sb.Append("- Error type: ");
            sb.AppendLine(report.PrincipalMappingErrorType.Value.ToString());
        }

        if (!string.IsNullOrEmpty(report.PrincipalMappingErrorMessage))
        {
            sb.Append("- Error message: ");
            sb.AppendLine(report.PrincipalMappingErrorMessage);
        }

        if (!string.IsNullOrEmpty(report.PrincipalMappingErrorDetails))
        {
            sb.Append("- Details: ");
            sb.AppendLine(report.PrincipalMappingErrorDetails);
        }
    }

    private static void AppendTemplateResolutionSection(StringBuilder sb, IReadOnlyList<TemplateResolution> templateResolutions)
    {
        sb.AppendLine("### Template Resolution");
        sb.AppendLine();

        var uniqueResolutions = templateResolutions
            .GroupBy(tr => tr.ResourceType)
            .Select(group => group.First())
            .OrderBy(tr => tr.ResourceType, StringComparer.Ordinal);

        foreach (var resolution in uniqueResolutions)
        {
            sb.Append("- `");
            sb.Append(resolution.ResourceType);
            sb.Append("`: ");
            sb.AppendLine(resolution.TemplateSource);
        }
    }

    private static string FormatResolutionType(FailedResolutionType type)
    {
        return type switch
        {
            FailedResolutionType.Principal => "Principal",
            FailedResolutionType.Subscription => "Subscription",
            FailedResolutionType.ManagementGroup => "Management group",
            FailedResolutionType.Tenant => "Tenant",
            FailedResolutionType.RoleDefinition => "Role definition",
            FailedResolutionType.AzdoUser => "Azure DevOps user",
            FailedResolutionType.AzdoGroup => "Azure DevOps group",
            FailedResolutionType.AzdoProject => "Azure DevOps project",
            FailedResolutionType.AzdoRepository => "Azure DevOps repository",
            _ => "Unknown"
        };
    }
}
