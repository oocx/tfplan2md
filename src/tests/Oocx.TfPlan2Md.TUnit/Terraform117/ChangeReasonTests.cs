using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Terraform117.Terraform117TestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Verifies the reasons for replacements and deletions in both formats.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 3).
/// </summary>
public class ChangeReasonTests
{
    /// <summary>Verifies each reason with a plan of Terraform 1.17.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="name">The name of the resource in its markdown summary.</param>
    /// <param name="id">The id of its card in HTML.</param>
    /// <param name="note">The expected note in markdown.</param>
    [Test]
    [Arguments("reasons", "cannot_update", "r-terraform_data-cannot_update", "♻️ Replacement forced by `triggers_replace`")]
    [Arguments("reasons", "keep_old", "r-terraform_data-keep_old", "♻️ Replacement forced by `triggers_replace`")]
    [Arguments("reasons", "tainted", "r-terraform_data-tainted", "♻️ Replaced because the resource is tainted")]
    [Arguments("reasons", "requested", "r-terraform_data-requested", "♻️ Replaced on request (`-replace`)")]
    [Arguments("reasons", "triggered", "r-terraform_data-triggered", "♻️ Replaced because of `replace_triggered_by`")]
    [Arguments("reasons", "no_config", "r-terraform_data-no_config", "❌ Destroyed because the resource is no longer in the configuration")]
    [Arguments("reasons", "repetition[0]", "r-terraform_data-repetition-0-", "❌ Destroyed because the resource now uses, or no longer uses, `count` or `for_each`")]
    [Arguments("reasons", "worker[2]", "r-terraform_data-worker-2-", "❌ Destroyed because index `[2]` is outside the range of `count`")]
    [Arguments("reasons", "app[\"blue\"]", "r-terraform_data-app--blue--", "❌ Destroyed because key `[\"blue\"]` is not in `for_each`")]
    [Arguments("reasons", "after_move", "r-terraform_data-after_move", "❌ Destroyed because it was moved to an address that is not in the configuration")]
    [Arguments("leftovers", "inside", "r-module-network--spoke---terraform_data-inside", "❌ Destroyed because `module.network[\"spoke\"]` is no longer in the configuration")]
    [Arguments("leftovers", "leftover", "r-terraform_data-leftover-deposed-4f1a2b3c", "❌ Destroyed because it is left over from a replacement that failed partway")]
    [Arguments("leftovers", "kept_worker[1]", "r-terraform_data-kept_worker-1-", "⏏️ No longer managed because index `[1]` is outside the range of `count`")]
    [Arguments("leftovers", "kept_worker[0]", "r-terraform_data-kept_worker-0--deposed-5e6f7a8b", "⏏️ No longer managed because it is left over from a replacement that failed partway")]
    public void Reason_IsShownInTheDetails(string plan, string name, string id, string note)
    {
        var (markdown, html) = RenderFile(plan);

        markdown.Split("<details").Single(block => block.Contains($"<b><code>{name}</code></b>", StringComparison.Ordinal))
            .Should().Contain($"\n> {note}\n");
        Card(html, id).Should().Contain($"<p class=\"note\" role=\"note\">{ToHtml(note)}</p>");
    }

    /// <summary>Verifies that a reason tfplan2md does not know, or that belongs to another action, changes nothing.</summary>
    /// <param name="actions">The actions.</param>
    /// <param name="reason">The JSON of the reason.</param>
    [Test]
    [Arguments("""["delete","create"]""", "\"replace_because_of_a_new_rule\"")]
    [Arguments("""["delete","create"]""", "\"delete_because_no_module\"")]
    [Arguments("""["delete"]""", "\"delete_because_of_a_new_rule\"")]
    [Arguments("""["update"]""", "\"replace_because_tainted\"")]
    [Arguments("""["delete"]""", "null")]
    public void UnknownReason_ChangesNothing(string actions, string reason)
        => WithoutTime(RenderJson(PlanWith(actions, $"\"action_reason\": {reason},"), "--hide-metadata"))
            .Should().Be(WithoutTime(RenderJson(PlanWith(actions), "--hide-metadata")));

    /// <summary>Verifies the text when a hand-made plan lacks the index or the module that the reason refers to.</summary>
    /// <param name="reason">The reason.</param>
    /// <param name="text">The expected text.</param>
    [Test]
    [Arguments("delete_because_count_index", "its index is outside the range of `count`")]
    [Arguments("delete_because_each_key", "its key is not in `for_each`")]
    [Arguments("delete_because_no_module", "its module is no longer in the configuration")]
    public void MissingDetail_KeepsTheReason(string reason, string text)
    {
        var (markdown, html) = RenderJson(PlanWith("""["delete"]""", $"\"action_reason\": \"{reason}\","));

        markdown.Should().Contain($"> ❌ Destroyed because {text}\n");
        html.Should().Contain($">❌ Destroyed because {ToHtml(text)}</p>");
    }

    /// <summary>Verifies that all attributes are named, without a reason too, and that a tainted resource shows both notes.</summary>
    /// <param name="reason">More JSON of the resource.</param>
    /// <param name="hasTaintNote">Whether the note about the tainted resource is expected.</param>
    [Test]
    [Arguments("", false)]
    [Arguments("\"action_reason\": \"replace_because_tainted\",", true)]
    public void ReplacePaths_AreAllNamed(string reason, bool hasTaintNote)
    {
        var plan = PlanWith("""["delete","create"]""", reason)
            .Replace("\"after_sensitive\": {}", "\"after_sensitive\": {}, \"replace_paths\": [[\"input\"],[\"rule\",0,\"na`me|\"]]", StringComparison.Ordinal);

        var (markdown, html) = RenderJson(plan);

        markdown.Should().Contain("> ♻️ Replacement forced by `input`, <code>rule&#91;0&#93;.na&#96;me&#124;</code>\n");
        html.Should().Contain(">♻️ Replacement forced by <code>input</code>, <code>rule[0].na`me|</code></p>");
        markdown.Contains("> ♻️ Replaced because the resource is tainted\n>\n", StringComparison.Ordinal).Should().Be(hasTaintNote);
        html.Contains(">♻️ Replaced because the resource is tainted</p>", StringComparison.Ordinal).Should().Be(hasTaintNote);
    }

    /// <summary>
    /// Verifies that a path names the attribute, but no key of a sensitive map and no element of a set, in either format.
    /// </summary>
    /// <param name="sensitivity">The sensitivity marks before the change.</param>
    /// <param name="path">The replace path.</param>
    /// <param name="shown">The expected text.</param>
    [Test]
    [Arguments("""{"input":true}""", """["input","SENTINEL-key"]""", "input")]
    [Arguments("""{"input":{"keys":true}}""", """["input","keys","SENTINEL-key",0]""", "input.keys")]
    [Arguments("""{"input":[{},{"map":true}]}""", """["input",1,"map","SENTINEL-key"]""", "input[1].map")]
    [Arguments("{}", """["rule",{"password":"SENTINEL-value"},"name"]""", "rule")]
    [Arguments("""{"input":{"other":true}}""", """["input","open"]""", "input.open")]
    public void ReplacePath_ShowsNoSensitivePart(string sensitivity, string path, string shown)
    {
        foreach (var side in new[] { "before", "after" })
        {
            var plan = PlanWith("""["delete","create"]""")
                .Replace($"\"{side}_sensitive\": {{}}", $"\"{side}_sensitive\": {sensitivity}, \"replace_paths\": [{path}]", StringComparison.Ordinal);

            var (markdown, html) = RenderJson(plan);

            markdown.Should().Contain($"> ♻️ Replacement forced by `{shown}`\n").And.NotContain("SENTINEL");
            html.Should().Contain($">♻️ Replacement forced by <code>{shown}</code></p>").And.NotContain("SENTINEL");
        }
    }

    /// <summary>Verifies that a key with markup is shown as text.</summary>
    [Test]
    public void KeyWithMarkup_IsShownAsText()
    {
        var (markdown, html) = RenderJson(PlanWith("""["delete"]""", "\"index\": \"<b>`x`\\\"\", \"action_reason\": \"delete_because_each_key\","));

        markdown.Should().Contain("> ❌ Destroyed because key <code>&#91;&#34;&#60;b&#62;&#96;x&#96;&#92;&#34;&#34;&#93;</code> is not in `for_each`");
        html.Should().Contain("<code>[\"&lt;b&gt;`x`\\\"\"]</code>").And.NotContain("[\"<b>");
    }

    /// <summary>Converts the code spans of a note to HTML.</summary>
    /// <param name="note">The markdown note.</param>
    /// <returns>The note as the HTML report writes it.</returns>
    private static string ToHtml(string note)
        => string.Concat(note.Split('`').Select((part, index) => index % 2 == 0 ? part : $"<code>{part}</code>"));

    /// <summary>Joins both reports without the time that HTML shows in its first lines.</summary>
    /// <param name="reports">The reports.</param>
    /// <returns>The markdown report and the HTML from its verdict on.</returns>
    private static string WithoutTime((string Markdown, string Html) reports)
        => reports.Markdown + reports.Html[reports.Html.IndexOf("</header>", StringComparison.Ordinal)..];
}
