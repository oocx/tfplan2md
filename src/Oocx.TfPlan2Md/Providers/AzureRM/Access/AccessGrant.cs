using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Access;

/// <summary>
/// A role of an identity at a scope.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
/// <param name="assignment">The role assignment.</param>
/// <param name="scope">The scope.</param>
/// <param name="identity">The identity.</param>
/// <param name="role">The role.</param>
internal sealed class AccessGrant(ResourceChangeModel assignment, AccessScope scope, AccessName identity, AccessName role)
{
    /// <summary>Gets the role assignment.</summary>
    internal ResourceChangeModel Assignment { get; } = assignment;

    /// <summary>Gets the scope.</summary>
    internal AccessScope Scope { get; } = scope;

    /// <summary>Gets the identity.</summary>
    internal AccessName Identity { get; } = identity;

    /// <summary>Gets the role.</summary>
    internal AccessName Role { get; } = role;

    /// <summary>Gets a value indicating whether the identity has to activate the role first.</summary>
    internal bool IsEligible { get; init; }

    /// <summary>Gets a value indicating whether the assignment has a condition, or may have one.</summary>
    internal bool HasCondition { get; init; }

    /// <summary>Gets or sets a value indicating whether the identity has the role here before the change.</summary>
    internal bool IsBefore { get; set; }

    /// <summary>Gets or sets a value indicating whether the identity has the role here after the change.</summary>
    internal bool IsAfter { get; set; }

    /// <summary>Gets or sets the change to show.</summary>
    internal string Action { get; set; } = TerraformActions.NoOp;

    /// <summary>
    /// Tells whether the other side of the role assignment looks the same.
    /// </summary>
    /// <param name="after">The side after the change.</param>
    /// <returns><c>true</c> if it does. Sensitive values are not compared.</returns>
    internal bool LooksLike(AccessGrant after)
        => ReferenceEquals(Scope, after.Scope) && Identity.LooksLike(after.Identity) && Role.LooksLike(after.Role);

    /// <summary>
    /// Tells whether the other side of the role assignment certainly gives other access.
    /// </summary>
    /// <param name="after">The side after the change.</param>
    /// <returns><c>true</c> if it does; <c>false</c> also if the plan does not show it.</returns>
    internal bool Differs(AccessGrant after)
        => (!ReferenceEquals(Scope, after.Scope) && Scope.Kind < ScopeKind.Reference && after.Scope.Kind < ScopeKind.Reference) || Identity.Differs(after.Identity) || Role.Differs(after.Role);

    /// <summary>
    /// Tells whether another role assignment is for the same identity.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if the plan shows that it is.</returns>
    internal bool HasSameIdentity(AccessGrant other) => Identity.IsSame(other.Identity);

    /// <summary>
    /// Tells whether this role assignment already gave the identity what another one gives it.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if it did, at the same scope or a wider one.</returns>
    internal bool Covered(AccessGrant other)
        => IsBefore && Identity.IsSame(other.Identity) && Role.IsSame(other.Role) && (other.IsEligible || !IsEligible) && (other.HasCondition || !HasCondition)
            && (other.Scope.IsIn(Scope) || (other.Scope.Kind == ScopeKind.Reference && Scope.Resource is not null && ReferenceEquals(other.Scope.Resource, Scope.Resource)));
}

/// <summary>
/// The name of an identity or a role in a role assignment.
/// </summary>
/// <param name="attribute">The attribute that has it.</param>
/// <param name="value">The value for the reader: what the plan says, or a placeholder.</param>
/// <param name="key">What tells it apart from others, or <c>null</c> if the plan does not show who or what it is.</param>
/// <param name="gap">Why it cannot be read.</param>
internal sealed class AccessName(string attribute, string value, string? key, StateGap gap)
{
    /// <summary>Whether the plan shows the value itself, and not only what it refers to.</summary>
    private readonly bool _hasValue = gap == StateGap.None;

    /// <summary>Gets the attribute that has the value.</summary>
    internal string Attribute { get; } = attribute;

    /// <summary>Gets the value for the reader.</summary>
    internal string Value { get; } = value;

    /// <summary>Gets what tells it apart from others, or <c>null</c>.</summary>
    internal string? Key { get; } = key;

    /// <summary>Gets the ID of a role, if the plan shows it. Two roles can have the same name, but not the same ID.</summary>
    internal string? Id { get; init; }

    /// <summary>Gets a value indicating whether the value is sensitive.</summary>
    internal bool IsSensitive { get; } = gap == StateGap.Sensitive;

    /// <summary>
    /// Creates the value for something that a resource of the plan will have.
    /// </summary>
    /// <param name="reference">The resource, with the attribute if it matters.</param>
    /// <returns>The placeholder.</returns>
    internal static string Unknown(string? reference) => KnownAfterApplyChip.Prefix + (reference is null ? ")" : ": " + reference + ")");

    /// <summary>
    /// Tells whether both are certainly the same.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if they are.</returns>
    internal bool IsSame(AccessName other) => Id is not null && other.Id is not null ? Id == other.Id : Key is not null && Key == other.Key;

    /// <summary>
    /// Tells whether both are certainly not the same. A value that is known only after apply can turn out to be the known one.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if they are not.</returns>
    internal bool Differs(AccessName other) => _hasValue && other._hasValue && !IsSame(other);

    /// <summary>
    /// Tells whether both look the same to the reader.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if they do, or if one of them is sensitive.</returns>
    internal bool LooksLike(AccessName other) => IsSensitive || other.IsSensitive || IsSame(other);
}
