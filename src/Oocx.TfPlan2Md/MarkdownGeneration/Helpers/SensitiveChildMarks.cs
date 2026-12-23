using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Shares the marks between the two forms of a child: a block or member in its parent, and a resource of its own. The
/// report shows both forms in one table, so a value that one of them marks must be hidden in the other too.
/// </summary>
/// <remarks>
/// The drift of a parent gets marks only from children that the plan creates. Marks of existing children would take marked
/// names out of the groups of the drift section; there the drift classifiers read the marks of the child instead.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </remarks>
internal static class SensitiveChildMarks
{
    /// <summary>
    /// Returns the plan with the marks shared between parents and their child resources.
    /// </summary>
    /// <param name="plan">The plan, whose marks are already shared between the states of each resource.</param>
    /// <param name="registry">The known parent and child resources.</param>
    /// <returns>The plan to build the report from.</returns>
    internal static TerraformPlan Share(TerraformPlan plan, IParentChildRelationshipRegistry registry)
    {
        var resources = plan.ResourceChanges
            .Select((change, index) => new SensitiveChildResource(index, change))
            .ToList();
        var drift = (plan.ResourceDrift ?? [])
            .Select((change, index) => new SensitiveChildResource(index, change, isDrift: true))
            .ToList();
        ShareWithParents(resources, resources.ToLookup(resource => resource.Type, StringComparer.Ordinal), registry);
        ShareWithParents(drift, resources.Where(resource => resource.IsNew).ToLookup(resource => resource.Type, StringComparer.Ordinal), registry);
        return plan with
        {
            ResourceChanges = resources.ConvertAll(resource => resource.Result()),
            ResourceDrift = plan.ResourceDrift is null ? null : drift.ConvertAll(resource => resource.Result())
        };
    }

    /// <summary>
    /// Shares the marks between parents and their children.
    /// </summary>
    private static void ShareWithParents(
        List<SensitiveChildResource> resources,
        ILookup<string, SensitiveChildResource> children,
        IParentChildRelationshipRegistry registry)
    {
        foreach (var parents in resources.GroupBy(resource => resource.Type, StringComparer.Ordinal))
        {
            foreach (var relationship in registry.GetRelationshipsForParent(parents.Key).Where(IsInlineRelationship))
            {
                Share(parents, children[relationship.ChildResourceType], relationship);
            }
        }
    }

    /// <summary>
    /// Returns whether the child can also be written in its parent.
    /// </summary>
    private static bool IsInlineRelationship(ParentChildRelationship relationship)
        => !string.IsNullOrEmpty(relationship.InlineAttributeName) && !string.IsNullOrEmpty(relationship.ChildReferenceAttribute);

    /// <summary>
    /// Shares the marks of all parents and children of one relationship.
    /// </summary>
    private static void Share(IEnumerable<SensitiveChildResource> parents, IEnumerable<SensitiveChildResource> children, ParentChildRelationship relationship)
    {
        var childrenByParent = children
            .SelectMany(child => child.Texts(relationship.ChildReferenceAttribute!).Select(text => (text, child)))
            .ToLookup(entry => entry.text, entry => entry.child, StringComparer.OrdinalIgnoreCase);
        var scope = relationship.DriftMatching?.SharedScopeAttribute;
        foreach (var parent in parents)
        {
            var own = parent.Texts(relationship.ParentIdAttribute).SelectMany(text => childrenByParent[text]).Distinct();
            foreach (var child in own.Where(child => (parent.HasMarks || child.HasMarks) && parent.IsInScopeOf(child, scope)))
            {
                SensitiveChildElements.Share(parent, child, relationship);
            }
        }
    }
}
