namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// A directory for the files of one test, deleted on dispose.
/// </summary>
internal sealed class TemporaryDirectory : IDisposable
{
    /// <summary>Path of the directory.</summary>
    private readonly string _path = Directory.CreateTempSubdirectory("tfplan2md-test-").FullName;

    /// <summary>
    /// Gets the path of a file in this directory.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    internal string PathOf(string name) => Path.Combine(_path, name);

    /// <summary>
    /// Writes a file into this directory.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <param name="content">The content.</param>
    /// <returns>The full path.</returns>
    internal string Write(string name, string content)
    {
        File.WriteAllText(PathOf(name), content);
        return PathOf(name);
    }

    /// <inheritdoc />
    public void Dispose() => Directory.Delete(_path, recursive: true);
}
