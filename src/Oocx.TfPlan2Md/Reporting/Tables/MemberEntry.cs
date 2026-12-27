namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// One member (or administrator) row of a member table, whichever provider it comes from.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3).
/// </summary>
/// <param name="Change">How the membership changes.</param>
/// <param name="Before">The member before, or <c>null</c>.</param>
/// <param name="After">The member after, or <c>null</c>.</param>
/// <param name="ChildAddress">The membership resource that manages the member, or <c>null</c> for the inline list.</param>
internal sealed record MemberEntry(ElementRowChange Change, string? Before, string? After, string? ChildAddress);
