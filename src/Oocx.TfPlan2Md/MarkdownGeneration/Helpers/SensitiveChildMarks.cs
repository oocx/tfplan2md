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
/// The drift of a parent gets no marks here, because a marked name would take its elements out of the groups of the drift
/// section. The drift classifiers read the marks of the child instead.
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
        var byType = resources.ToLookup(resource => resource.Type, StringComparer.Ordinal);
        foreach (var parents in byType)
        {
            foreach (var relationship in registry.GetRelationshipsForParent(parents.Key).Where(IsInlineRelationship))
            {
                Share(parents, byType[relationship.ChildResourceType], relationship);
            }
        }

        var changes = plan.ResourceChanges.ToList();
        resources.ForEach(resource => changes[resource.Index] = resource.Result());
        return plan with { ResourceChanges = changes };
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
