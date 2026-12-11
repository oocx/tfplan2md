using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// Creates the identity resolution services over a mapping file and the built-in Microsoft Entra catalogs: mapping
/// file sections first, then plan resources, then the built-in catalogs.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md.
/// </summary>
internal static class AzureIdentityServicesFactory
{
    /// <summary>
    /// Creates the services.
    /// </summary>
    /// <param name="mapping">The loaded mapping file (empty when none was given).</param>
    /// <param name="enabled">Whether resolution is shown (<c>false</c> with <c>--no-resolve-guids</c>).</param>
    /// <returns>The services.</returns>
    internal static IdentityServices Create(AzureMappingFileResult mapping, bool enabled)
        => new(
            enabled,
            new GenericIdentityResolver(
                MappingFileIdentitySource.Create(mapping),
                [EntraBuiltInIdentitySource.Default],
                EntraPathHints.Instance));
}
