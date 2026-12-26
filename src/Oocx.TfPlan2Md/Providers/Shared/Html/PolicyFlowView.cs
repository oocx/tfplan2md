using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.Shared.Html;

/// <summary>
/// Writes a Conditional Access policy in four steps: who signs in, to what, when, and what happens then.
/// </summary>
/// <remarks>
/// The steps are lists, so the view needs no table with the same data.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the policy with the shared value views (docs/features/171-html-output/).")]
internal sealed class PolicyFlowView
{
    /// <summary>The report context.</summary>
    private readonly HtmlReportContext _context;

    /// <summary>The policy.</summary>
    private readonly PolicyFlow _flow;

    /// <summary>Names the resources behind values known only after apply.</summary>
    private readonly UnknownSources _sources;

    /// <summary>
    /// Initializes a new instance of the <see cref="PolicyFlowView"/> class.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="flow">The policy.</param>
    private PolicyFlowView(HtmlReportContext context, PolicyFlow flow)
    {
        _context = context;
        _flow = flow;
        _sources = new UnknownSources(context.Model.PlanResources, context.Model.Configuration);
    }

    /// <summary>
    /// Writes the flow.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="flow">The policy.</param>
    internal static void Write(HtmlReportContext context, PolicyFlow flow) => new PolicyFlowView(context, flow).Write();

    /// <summary>Writes the steps and what they leave out.</summary>
    private void Write()
    {
        var html = _context.Writer;
        html.Start("ol", "flow").Attribute("aria-label", "Steps of the policy");
        if (_flow.CurrentState == PolicyState.On && _flow.After is not null)
        {
            html.Attribute("data-active");
        }

        WriteStep("👤\u00A0Who", PolicyStep.Who);
        WriteStep("🖥️\u00A0To what", PolicyStep.What);
        WriteStep("🌍\u00A0When", PolicyStep.When);
        html.Start("li").Element("strong", "🔒\u00A0Then");
        WriteOperator();
        WriteList(_flow.Controls.Marked(), "No grant control");
        WriteTitled("Session", _flow.Session.Marked());
        WriteState();
        html.End().End();
        var remarks = new RemarksView(html);
        remarks.Next().Text("This is what happens under this policy. Other policies can apply too.");
        if (_flow.More() is { Count: > 0 } more)
        {
            remarks.WriteNames("The policy has more settings, which are only in the table: ", more, ".");
        }

        remarks.End();
    }

    /// <summary>
    /// Writes one of the first three steps.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="step">The step.</param>
    private void WriteStep(string title, PolicyStep step)
    {
        _context.Writer.Start("li").Element("strong", title);
        var included = Marked(step, isExclusion: false);
        WriteList(included, "Not set");

        // A part of the policy that cannot be read holds all lists of the step, so it is named once.
        var except = Marked(step, isExclusion: true);
        except.RemoveAll(item => included.Exists(other => IsSamePart(other, item)));
        WriteTitled("Except", except);
        _context.Writer.End();
    }

    /// <summary>
    /// Returns the items of a step.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="isExclusion">Whether to return the exclusions.</param>
    /// <returns>The items; a part that cannot be read is in the list once.</returns>
    private List<PolicyItem> Marked(PolicyStep step, bool isExclusion)
    {
        var items = new List<PolicyItem>();
        foreach (var condition in _flow.Conditions(step, isExclusion))
        {
            foreach (var item in _flow.WithSources(condition, _sources).Marked())
            {
                var known = items.FindIndex(other => other.Mark == item.Mark && IsSamePart(other, item));
                if (known < 0)
                {
                    items.Add(item);
                }
                else
                {
                    items[known] = item with { Label = string.Empty };
                }
            }
        }

        return items;
    }

    /// <summary>
    /// Tells whether two items stand for the same part of the policy, which cannot be read as a whole.
    /// </summary>
    /// <param name="left">One item.</param>
    /// <param name="right">The other item.</param>
    /// <returns><c>true</c> if one of them is enough.</returns>
    private static bool IsSamePart(PolicyItem left, PolicyItem right)
        => !left.IsElement && !right.IsElement && left.Gap != StateGap.None && left.Path == right.Path && left.Gap == right.Gap;

    /// <summary>
    /// Writes a list with a title, unless it is empty.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="items">The items.</param>
    private void WriteTitled(string title, List<PolicyItem> items)
    {
        if (items.Count > 0)
        {
            _context.Writer.Element("p", title);
            WriteList(items, string.Empty);
        }
    }

    /// <summary>
    /// Writes a list.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="empty">The text without an item.</param>
    private void WriteList(List<PolicyItem> items, string empty)
    {
        var html = _context.Writer;
        html.Start("ul");
        foreach (var item in items)
        {
            html.Start("li");
            WriteMarked(item);
            html.End();
        }

        if (items.Count == 0)
        {
            html.Element("li", empty);
        }

        html.End();
    }

    /// <summary>
    /// Writes a value with the sign and the element of its change, so that the colour is not the only sign.
    /// </summary>
    /// <param name="item">The value.</param>
    private void WriteMarked(PolicyItem item)
    {
        var html = _context.Writer;
        if (item.Mark is PolicyMark.Added or PolicyMark.Removed)
        {
            html.Start(item.Mark == PolicyMark.Added ? "ins" : "del").Text(item.Mark == PolicyMark.Added ? "➕\u00A0" : "❌\u00A0");
            WriteItem(item);
            html.End();
            return;
        }

        html.Text(item.Mark == PolicyMark.Earlier ? "Before the change: " : string.Empty);
        WriteItem(item);
    }

    /// <summary>
    /// Writes the value of an item.
    /// </summary>
    /// <param name="item">The item.</param>
    private void WriteItem(PolicyItem item)
    {
        var html = _context.Writer;
        html.Text(item.Label.Length == 0 || item.Label == item.Words ? string.Empty : item.Label + ": ");
        if (item.Source is { } source)
        {
            html.Text("⏳\u00A0");
            _context.WriteResourceAddress(source);
        }
        else if (item.Words is { } words)
        {
            html.Text(words);
        }
        else
        {
            FactValueView.Write(_context, _flow.Resource, item.Path, item.Value);
        }
    }

    /// <summary>
    /// Writes whether all grant controls are needed or one of them. It matters only for more than one.
    /// </summary>
    private void WriteOperator()
    {
        var before = Combination(_flow.Before);
        var after = Combination(_flow.After);
        var html = _context.Writer;
        if ((after ?? (_flow.After is null ? before : null)) is not { } current)
        {
            return;
        }

        html.Start("p");
        if (before is not null && after is not null && before != after && _flow.Before!.Operator.Gap == StateGap.None && _flow.After!.Operator.Gap == StateGap.None)
        {
            html.Element("del", before).Text(" → ").Element("ins", after);
        }
        else
        {
            html.Text(current);
        }

        html.End();
    }

    /// <summary>
    /// Says how the grant controls of one side are combined.
    /// </summary>
    /// <param name="side">The side, or <c>null</c>.</param>
    /// <returns>The words, or <c>null</c> for at most one control.</returns>
    private static string? Combination(PolicySide? side)
        => side is null || (side.Controls.Count < 2 && side.Controls.TrueForAll(control => control.Gap == StateGap.None)) ? null : side.Operator switch
        {
            { Gap: StateGap.Sensitive } => "All or one of (sensitive)",
            { Gap: StateGap.Unknown } => "All or one of (known after apply)",
            { Text: "AND" } => "All of",
            { Text: "OR" } => "One of",
            _ => "All or one of (not in the plan)",
        };

    /// <summary>Writes the state and what it means.</summary>
    private void WriteState()
    {
        var html = _context.Writer;
        var state = _flow.State.Marked();
        html.Element("p", "State").Start("ul").Start("li");
        for (var index = 0; index < state.Count; index++)
        {
            html.Text(index == 0 ? string.Empty : " → ");
            var edit = state[index].Mark switch
            {
                PolicyMark.Removed => "del",
                PolicyMark.Added => "ins",
                _ => "span",
            };
            html.Start(edit);
            WriteItem(state[index]);
            html.End();
        }

        html.Text(state.Count == 0 ? "Not set" : string.Empty).End();
        var effect = _flow.CurrentState switch
        {
            PolicyState.ReportOnly => "Report-only: this policy does not block anything.",
            PolicyState.Off => "This policy is off and has no effect.",
            _ => null,
        };
        if (effect is not null)
        {
            html.Element("li", effect);
        }

        html.End();
    }
}
