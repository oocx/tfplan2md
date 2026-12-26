using System;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Name-matched list support for <see cref="ResourceChangeStage"/>: element membership of rows and order rows.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 4).
/// </summary>
internal sealed partial class ResourceChangeStage
{
    /// <summary>
    /// Returns a copy of a row with its indexed source path and its named element membership set.
    /// </summary>
    /// <param name="alignment">The resource's name-matched list alignment.</param>
    /// <param name="row">The row built from the name-keyed path.</param>
    /// <param name="keyedPath">The structured name-keyed path of the row.</param>
    /// <param name="sourcePath">The indexed display path the row came from.</param>
    /// <returns>The completed row.</returns>
    private static AttributeChangeModel WithElement(
        NamedListAlignment alignment,
        AttributeChangeModel row,
        AttributePath keyedPath,
        string sourcePath)
    {
        var element = alignment.ElementPathOf(keyedPath);
        return new AttributeChangeModel
        {
            Name = row.Name,
            Before = row.Before,
            After = row.After,
            IsSensitive = row.IsSensitive,
            IsLarge = row.IsLarge,
            HasCompactDisplay = row.HasCompactDisplay,
            Collection = row.Collection,
            IsUnchanged = row.IsUnchanged,
            IsNullToValue = row.IsNullToValue,
            Kinds = row.Kinds,
            SourcePath = sourcePath,
            ElementPath = element?.Model.Path,
            RelativeName = element is null ? row.Name : keyedPath.RelativeTo(element.Path).FormatDisplay()
        };
    }

    /// <summary>
    /// Builds the row of an order-only change of a name-matched list (G7). It reuses the compact collection display
    /// of feature 148: the element names on each side, with the order-changed line.
    /// </summary>
    /// <param name="alignment">The resource's name-matched list alignment.</param>
    /// <param name="orderChange">The order change.</param>
    /// <returns>The order row.</returns>
    private static AttributeChangeModel BuildOrderRow(NamedListAlignment alignment, NamedListOrderPathChange orderChange)
    {
        var beforeKeys = orderChange.BeforeNames.Select(name => new CollectionElementKey(JsonValueKind.String, name)).ToList();
        var afterKeys = orderChange.AfterNames.Select(name => new CollectionElementKey(JsonValueKind.String, name)).ToList();
        var diff = CollectionElementDiffer.Diff(beforeKeys, afterKeys);
        var model = new CollectionChangeModel
        {
            BeforeState = CollectionState.Elements,
            AfterState = CollectionState.Elements,
            Before = orderChange.BeforeNames.Select((name, index) => new CollectionElementModel(index, name, JsonValueKind.String, diff.Before[index])).ToList(),
            After = orderChange.AfterNames.Select((name, index) => new CollectionElementModel(index, name, JsonValueKind.String, diff.After[index])).ToList(),
            OrderChanged = true
        };

        var row = new AttributeChangeModel
        {
            Name = orderChange.ListPath.FormatDisplay(),
            Before = CollectionCanonicalText.FromModel(model.BeforeState, model.Before),
            After = CollectionCanonicalText.FromModel(model.AfterState, model.After),
            Collection = model
        };

        var sourcePath = (alignment.ToSourcePath(orderChange.ListPath, afterSide: true) ?? orderChange.ListPath).FormatDisplay();
        return WithElement(alignment, row, orderChange.ListPath, sourcePath);
    }
}
