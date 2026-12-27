namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// How much of some traffic a rule applies to.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal enum Fit
{
    /// <summary>To nothing of it.</summary>
    None = 0,

    /// <summary>Perhaps to all, a part or nothing of it: the plan does not prove it.</summary>
    Part = 1,

    /// <summary>To all of it.</summary>
    Full = 2,
}

/// <summary>
/// The kind of the addresses of some traffic. All addresses of a packet have the same kind.
/// </summary>
internal enum IpFamily
{
    /// <summary>Not known, for example for a service tag.</summary>
    Any = 0,

    /// <summary>IPv4.</summary>
    V4 = 1,

    /// <summary>IPv6.</summary>
    V6 = 2,
}
