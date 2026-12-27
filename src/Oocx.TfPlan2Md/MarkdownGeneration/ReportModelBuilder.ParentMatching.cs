using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Decides which of several parents with the same name a child belongs to.
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </summary>
internal partial class ReportModelBuilder
{
    /// <summary>
    /// Tells whether a child belongs to a parent that has the name the child refers to. A name is unique only within its
    /// scope, for example a resource group. If several parents fit equally well, the child belongs to none of them, so
    /// that it is never shown in the wrong one. A sensitive name can be any name. So the place of the child does not say
    /// whether two names are equal, unless an ID or the configuration says it anyway.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child.</param>
    /// <param name="relationship">The relationship.</param>
    /// <param name="parents">All resources of the parent's type.</param>
    /// <returns><c>true</c> if it does.</returns>
    private bool IsParentOf(ResourceChangeModel parent, ResourceChangeModel child, ParentChildRelationship relationship, List<ResourceChangeModel> parents)
    {
        if (relationship.SharedScopeAttribute is not { } scope)
        {
            return true;
        }

        var isBefore = child.Action is DeleteAction or ForgetAction;
        if (!CanOwn(parent))
        {
            return false;
        }

        var name = TextOf(child, isBefore, relationship.ChildReferenceAttribute!);
        var candidates = parents.FindAll(candidate => ReferenceEquals(candidate, parent)
            || ((string.Equals(TextOf(candidate, isBefore, relationship.ParentIdAttribute), name, StringComparison.OrdinalIgnoreCase) || IsNameHidden(candidate, child, relationship)) && CanOwn(candidate)));
        Prefer(candidate => (isBefore ? candidate.BeforeJson : candidate.AfterJson) is not null);
        Prefer(candidate => candidate.Deposed is null);
        Prefer(candidate => ContainsId(candidate, child, isBefore) == true);
        Prefer(candidate => SharesScope(candidate, child, isBefore, scope) == true);
        Prefer(candidate => RefersTo(child, candidate, relationship));
        Prefer(candidate => string.Equals(candidate.ModuleAddress, child.ModuleAddress, StringComparison.Ordinal));
        return candidates is [var only] && ReferenceEquals(only, parent)
            && (!IsNameHidden(parent, child, relationship) || ContainsId(parent, child, isBefore) == true || RefersTo(child, parent, relationship));

        bool CanOwn(ResourceChangeModel candidate)
            => SharesScope(candidate, child, isBefore, scope) != false && ContainsId(candidate, child, isBefore) != false;

        void Prefer(Predicate<ResourceChangeModel> isBetter)
        {
            if (candidates.Count > 1 && candidates.FindAll(isBetter) is { Count: > 0 } better)
            {
                candidates = better;
            }
        }
    }

    /// <summary>
    /// Tells whether the name of a parent, or the name that a child refers to, is sensitive. Such names are not compared.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child.</param>
    /// <param name="relationship">The relationship.</param>
    /// <returns><c>true</c> if one of them is.</returns>
    private static bool IsNameHidden(ResourceChangeModel parent, ResourceChangeModel child, ParentChildRelationship relationship)
    {
        var isBefore = child.Action is DeleteAction or ForgetAction;
        return relationship.SharedScopeAttribute is not null
            && (IsHidden(child, relationship.ChildReferenceAttribute!) || IsHidden(parent, relationship.ParentIdAttribute));

        bool IsHidden(ResourceChangeModel resource, string attribute)
            => TextOf(resource, isBefore, attribute) is null && TextOf(resource, isBefore, attribute, isMasked: false) is not null;
    }

    /// <summary>
    /// Compares the scope of a parent and a child, for example their resource groups.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child.</param>
    /// <param name="isBefore">Whether the child exists only before the change.</param>
    /// <param name="scope">The attribute with the scope.</param>
    /// <returns>Whether they are equal, or <c>null</c> if one is missing, sensitive or known only after apply.</returns>
    private static bool? SharesScope(ResourceChangeModel parent, ResourceChangeModel child, bool isBefore, string scope)
        => TextOf(parent, isBefore, scope) is { } own && TextOf(child, isBefore, scope) is { } other
            ? string.Equals(own, other, StringComparison.OrdinalIgnoreCase)
            : null;

    /// <summary>
    /// Compares the resource IDs of a parent and a child: that of the child starts with that of its parent.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child.</param>
    /// <param name="isBefore">Whether the child exists only before the change.</param>
    /// <returns>Whether that is so, or <c>null</c> if one is missing, not a path, sensitive or known only after apply.</returns>
    private static bool? ContainsId(ResourceChangeModel parent, ResourceChangeModel child, bool isBefore)
        => TextOf(parent, isBefore, "id") is ['/', ..] own && TextOf(child, isBefore, "id") is ['/', ..] other
            ? other.StartsWith(own + "/", StringComparison.OrdinalIgnoreCase)
            : null;

    /// <summary>
    /// Tells whether the configuration of a child refers to a parent. Instances of a parent cannot be told apart here.
    /// </summary>
    /// <param name="child">The child.</param>
    /// <param name="parent">The parent.</param>
    /// <param name="relationship">The relationship.</param>
    /// <returns><c>true</c> if it does.</returns>
    private bool RefersTo(ResourceChangeModel child, ResourceChangeModel parent, ParentChildRelationship relationship)
    {
        var address = NormalizeResourceAddressForConfigurationLookup(parent.Address);
        return _configurationReferenceIndex.TryGetValue((NormalizeResourceAddressForConfigurationLookup(child.Address), relationship.ChildReferenceAttribute!), out var references)
            && ReferencesParent(references, address, string.Concat(address, ".", relationship.ParentIdAttribute));
    }

    /// <summary>
    /// Reads an attribute on the side of the change on which the child exists, or on the other one if there is no such side.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="isBefore">Whether the child exists only before the change.</param>
    /// <param name="attribute">The attribute.</param>
    /// <param name="isMasked">Whether to leave out a sensitive value, so that the report does not reveal it.</param>
    /// <returns>The text, or <c>null</c> if there is none.</returns>
    private static string? TextOf(ResourceChangeModel resource, bool isBefore, string attribute, bool isMasked = true)
    {
        var before = isMasked ? resource.MaskedBeforeJson : resource.BeforeJson;
        var after = isMasked ? resource.MaskedAfterJson : resource.AfterJson;
        var text = DriftJson.StringProperty((isBefore ? before ?? after : after ?? before) as JsonElement?, attribute);
        return string.IsNullOrEmpty(text) || (isMasked && Oocx.TfPlan2Md.Reporting.Masking.SensitiveValueTokens.IsHidden(text)) ? null : text;
    }
}
