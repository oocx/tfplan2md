namespace Oocx.TfPlan2Md.Reporting.States;

/// <summary>
/// Says why a view cannot read a part of a planned state. The reasons of several parts can be combined.
/// </summary>
[Flags]
internal enum StateGap
{
    /// <summary>The value can be read. It may be missing.</summary>
    None = 0,

    /// <summary>The value is sensitive.</summary>
    Sensitive = 1,

    /// <summary>The value is known only after apply.</summary>
    Unknown = 2,

    /// <summary>The value has a form that the view does not understand.</summary>
    Unexpected = 4,
}
