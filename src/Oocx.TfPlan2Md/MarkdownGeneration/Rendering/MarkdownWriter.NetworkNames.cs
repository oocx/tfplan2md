using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// The names of networks and addresses, which are added when a part of the report is finished.
/// Related feature: docs/features/171-html-output/specification-network-names.md.
/// </summary>
internal sealed partial class MarkdownWriter
{
    /// <summary>
    /// The length of the text that already has its names.
    /// </summary>
    private int _named;

    /// <summary>
    /// Gets or sets the names of networks and addresses.
    /// </summary>
    internal NetworkNames NetworkNames { get; set; } = NetworkNames.None;

    /// <summary>
    /// Adds the names to the text since the last call.
    /// </summary>
    /// <param name="card">The resources whose names the text shows anyway, or <c>null</c>.</param>
    private void InsertNetworkNames(IReadOnlySet<string>? card)
    {
        if (!NetworkNames.IsEmpty && _named < _builder.Length)
        {
            var text = _builder.ToString(_named, _builder.Length - _named);
            _builder.Length = _named;
            _builder.Append(NetworkNameInserter.Insert(text, NetworkNames, card));
        }

        _named = _builder.Length;
    }
}
