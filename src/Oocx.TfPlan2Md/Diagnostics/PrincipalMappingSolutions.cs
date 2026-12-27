namespace Oocx.TfPlan2Md.Diagnostics;

/// <summary>
/// One step of a suggested solution: a sentence, in which backticks mark code, and an optional shell command.
/// </summary>
/// <param name="Text">The sentence; text between backticks is code.</param>
/// <param name="Command">The shell command, one line per command line, or <c>null</c>.</param>
internal sealed record SolutionStep(string Text, string? Command = null);

/// <summary>
/// The common solutions for a principal mapping file that failed to load, shown in the debug section of both reports.
/// </summary>
/// <param name="Steps">The numbered steps.</param>
/// <param name="ExpectedFormat">An example of the expected file as JSON, or <c>null</c>.</param>
/// <remarks>Related feature: docs/features/026-debug-output and docs/features/171-html-output/specification.md (§2.4).</remarks>
internal sealed record PrincipalMappingSolutions(IReadOnlyList<SolutionStep> Steps, string? ExpectedFormat = null)
{
    /// <summary>The Docker command that mounts the working directory.</summary>
    private const string DockerMountCommand = "docker run -v $(pwd):/data oocx/tfplan2md \\\n  --principal-mapping /data/principals.json \\\n  /data/plan.json";

    /// <summary>
    /// Returns the solutions for an error.
    /// </summary>
    /// <param name="error">The load error.</param>
    /// <returns>The solutions.</returns>
    internal static PrincipalMappingSolutions For(PrincipalLoadError error) => error switch
    {
        PrincipalLoadError.FileNotFound => new(
        [
            new("Verify the file path is correct"),
            new("If using Docker, ensure the file is mounted:", DockerMountCommand),
            new("Check the file exists on your host system"),
        ]),
        PrincipalLoadError.DirectoryNotFound => new(
        [
            new("Verify the directory path exists"),
            new("If using Docker, the directory must be mounted:", DockerMountCommand.Replace("$(pwd)", "/host/path", StringComparison.Ordinal)),
            new("Check directory permissions and accessibility"),
        ]),
        PrincipalLoadError.JsonParseError => new(
            [
                new("Validate JSON syntax using `jq` or an online validator"),
                new("Check for trailing commas (not allowed in JSON)"),
                new("Ensure all strings are properly quoted"),
            ],
            "{\n  \"00000000-0000-0000-0000-000000000001\": \"Jane Doe (User)\",\n  \"11111111-1111-1111-1111-111111111111\": \"DevOps Team (Group)\"\n}"),
        PrincipalLoadError.AccessDenied => new(
        [
            new("Check file permissions: `ls -l <file>`"),
            new("Ensure the file is readable: `chmod +r <file>`"),
            new("If using Docker, check container user permissions"),
        ]),
        PrincipalLoadError.EmptyFile => new(
        [
            new("Verify the file contains principal mappings"),
            new("Use Azure CLI to generate principal mappings:", "az ad user list --query \"[].{id:id, name:displayName}\" -o json"),
        ]),
        _ => new(
        [
            new("Check the error details above"),
            new("Verify file accessibility and format"),
            new("Check system logs for additional information"),
        ]),
    };
}
