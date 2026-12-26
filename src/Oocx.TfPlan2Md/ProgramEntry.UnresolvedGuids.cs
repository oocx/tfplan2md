using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md;

/// <summary>
/// Writes the file of the <c>--unresolved-guids</c> option.
/// </summary>
internal static partial class ProgramEntry
{
    /// <summary>
    /// Writes the identifiers resolution considered but could not name to <paramref name="path"/>, when set.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision U3).
    /// </summary>
    /// <param name="path">The output file path, or <c>null</c> when the option is not set.</param>
    /// <param name="services">The composed services.</param>
    /// <param name="model">The built report model.</param>
    /// <returns><see langword="false"/> when the file could not be written.</returns>
    private static bool WriteUnresolvedGuids(string? path, ApplicationServices services, ReportModel model)
    {
        if (path is null)
        {
            return true;
        }

        var report = services.Identity is { } identity
            ? new UnresolvedGuidCollector(identity.Resolver).Collect(model)
            : new UnresolvedGuidReport([]);
        try
        {
            File.WriteAllText(path, report.Serialize());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            Console.Error.WriteLine($"Error: Cannot write unresolved GUIDs file '{path}': {ex.Message}");
            return false;
        }
    }
}
