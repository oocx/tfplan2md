using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Gives manually composed test registries the identity services that production composition creates, so snapshot
/// tests render identity resolution like the CLI does.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Task 8).
/// </summary>
internal static class IdentityTestServices
{
    /// <summary>
    /// Attaches identity services to a registry (and the scope formatter, when given).
    /// </summary>
    /// <param name="registry">The registry.</param>
    /// <param name="mapping">The mapping file, or <c>null</c> for none.</param>
    /// <param name="scopeFormatter">The scope formatter, or <c>null</c>.</param>
    /// <returns>The registry.</returns>
    internal static ProviderRegistry Enable(ProviderRegistry registry, AzureMappingFileResult? mapping = null, EnrichedAzureScopeFormatter? scopeFormatter = null)
    {
        registry.Identity = AzureIdentityServicesFactory.Create(mapping ?? AzureMappingFileResult.Empty, enabled: true);
        if (scopeFormatter is not null)
        {
            scopeFormatter.Identity = registry.Identity;
        }

        return registry;
    }
}
