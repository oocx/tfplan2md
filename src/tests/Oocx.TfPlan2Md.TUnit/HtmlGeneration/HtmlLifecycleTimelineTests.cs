using AwesomeAssertions;
using Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the timeline of the rules of a storage management policy and its review notes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </summary>
public class HtmlLifecycleTimelineTests
{
    private const string Address = "azurerm_storage_management_policy.p";

    private const string Changed = "modification";

    private const string Accessed = "last_access_time";

    private const string Created = "creation";

    [Test]
    public void NarrowBar_HasItsTextAsTitle()
    {
        var html = Render(null, Rule(Days(Created, cool: 1, delete: 3650)));

        InsightPlans.ViewMarkup(html, Address).Should().Contain("<title>Start: day 0 to 1</title>").And.NotContain(">Start</text>").And.Contain(">Cool</text>")
            .And.Contain("<details open><summary>Show as table", because: "a drawing does not show its tooltips by keyboard or on paper, so the table must show what the drawing cannot name");
        View(html).Should().Contain("Current data: cool tier | creation | - | 1 day");
    }

    [Test]
    public void EarlierDeletion_IsDrawnAndNoted()
    {
        var html = Render(Rule(Days(Changed, cool: 30, archive: 90, delete: 365)), Rule(Days(Changed, cool: 30, delete: 180)));

        InsightPlans.Notes(html).Should().Equal("⚠️ Rule r deletes current data earlier: 180 days after the last change instead of 365 days. This affects data that is more than 180 and up to 365 days old.");
        Bars(html).Should().Equal("start 0 to 30", "cool 30 to 90", "archive 90 to 365", "start 0 to 30", "cool 30 to 180");
        html.Should().Contain("<details><summary>Show as table").And.NotContain("<title>Cool", because: "the label of the bar and the scale say the same");
        View(html).Should().Contain("❌ Deleted after 365 days").And.Contain("❌ Deleted after 180 days")
            .And.Contain("Current data: archive tier | last change | 90 days | -").And.Contain("Current data: delete | last change | 365 days | 180 days");
        html.Should().Contain("<del>365 days</del>").And.Contain("<ins>180 days</ins>");
    }

    /// <summary>
    /// Azure takes the cheapest action that applies: delete, then archive, cold and cool.
    /// </summary>
    [Test]
    [Arguments(30, 60, 90, 365, "Start 0-30, Cool 30-60, Cold 60-90, Archive 90-365")]
    [Arguments(30, null, null, null, "Start 0-30, Cool 30-")]
    [Arguments(null, null, null, 10, "Start 0-10")]
    [Arguments(90, null, 30, 365, "Start 0-30, Archive 30-365")]
    [Arguments(30, null, 365, 180, "Start 0-30, Cool 30-180")]
    [Arguments(30, 30, 30, 40, "Start 0-30, Archive 30-40")]
    [Arguments(30, null, 40, 40, "Start 0-30, Cool 30-40")]
    [Arguments(0, 5, null, null, "Cool 0-5, Cold 5-")]
    [Arguments(5, 5, 5, 0, "")]
    public void Stays_FollowTheCheapestAction(int? cool, int? cold, int? archive, int? delete, string expected)
    {
        var limits = Limits(cool, cold, archive, delete);

        string.Join(", ", limits.Stays().Select(stay => $"{LifecycleTerms.Tier(stay.Tier)} {stay.From}-{stay.To}")).Should().Be(expected);
    }

    /// <summary>
    /// Compares the stays with the action that a simple search finds for each single day.
    /// </summary>
    [Test]
    public void Stays_EqualTheActionOfEachDay()
    {
        var random = new Random(171);
        for (var run = 0; run < 2_000; run++)
        {
            int? Next() => random.Next(3) == 0 ? null : random.Next(12);
            int?[] days = [Next(), Next(), Next(), Next()];
            var limits = Limits(days[0], days[1], days[2], days[3]);
            for (var day = 0; day < 14; day++)
            {
                var expected = (LifecycleAction)(Array.FindLastIndex(days, limit => limit <= day) + 1);
                var stay = limits.Stays().Find(stay => stay.From <= day && (stay.To is null || day < stay.To));
                (stay?.Tier ?? LifecycleAction.Delete).Should().Be(expected, because: $"{string.Join(", ", days)} on day {day}");
            }
        }
    }

    [Test]
    public void LimitThatIsNeverReached_IsSaid()
        => View(Render(null, Rule(Days(Changed, cool: 90, archive: 30, delete: 365)))).Should().Contain("Current data: cool tier | last change | - | 90 days, never reached").And.Contain("archive tier | last change | - | 30 days\n");

    [Test]
    public void DifferentEvents_AreNeverCompared()
    {
        var html = Render(Rule(Days(Changed, delete: 365)), Rule(Days(Accessed, delete: 30)));

        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().NotContain("earlier: ").And.NotContain("This affects data");
        View(html).Should().Contain("Current data, days since the last change").And.Contain("Current data, days since the last access")
            .And.Contain("The days for current data count from another event than before, so they cannot be compared.");
    }

    [Test]
    public void EachEvent_HasItsOwnDrawing()
        => View(Render(null, Rule(Days(Changed, cool: 1) + Days(Accessed, cool: 2) + Days(Created, delete: 3), Snapshot("\"delete_after_days_since_creation_greater_than\": 4"), Snapshot("\"delete_after_days_since_creation\": 5"))))
            .Should().Contain("Current data, days since the last change").And.Contain("Current data, days since the last access").And.Contain("Current data, days since creation")
            .And.Contain("Snapshots, days since creation").And.Contain("Earlier versions, days since creation").And.Contain("❌ Deleted after 5 days");

    [Test]
    [Arguments(null, 100, "⚠️ Rule r now deletes current data 100 days after the last change. This affects data that is more than 100 days old.")]
    [Arguments(100, 200, "")]
    [Arguments(100, 100, "")]
    [Arguments(100, null, "")]
    public void Deletion_IsNotedOnlyIfItIsNewOrEarlier(int? before, int? after, string note)
        => string.Join('\n', InsightPlans.Notes(Render(Rule(Days(Changed, cool: 40, delete: before)), Rule(Days(Changed, cool: 41, delete: after))))).Should().Be(note);

    [Test]
    public void SnapshotsAndVersions_AreNoted()
        => InsightPlans.Notes(Render(
            Rule(Days(Changed, cool: 30), Snapshot("\"delete_after_days_since_creation_greater_than\": 90")),
            Rule(Days(Changed, cool: 30), Snapshot("\"delete_after_days_since_creation_greater_than\": 1"), Snapshot("\"change_tier_to_archive_after_days_since_creation\": 10, \"delete_after_days_since_creation\": 100"))))
            .Should().Equal(
                "⚠️ Rule r deletes snapshots earlier: 1 day after creation instead of 90 days. This affects data that is more than 1 and up to 90 days old.",
                "⚠️ Rule r now deletes earlier versions 100 days after creation. This affects data that is more than 100 days old.",
                "⚠️ Rule r keeps earlier versions in the archive tier for only 90 days. Leaving this tier before 180 days can cost a fee.");

    [Test]
    [Arguments(30, 59, null, null, "cool tier for only 29 days. Leaving this tier before 30 days")]
    [Arguments(30, 60, null, null, "")]
    [Arguments(null, 30, 119, null, "cold tier for only 89 days. Leaving this tier before 90 days")]
    [Arguments(null, null, 30, 209, "archive tier for only 179 days. Leaving this tier before 180 days")]
    [Arguments(null, null, 30, 210, "")]
    public void TierBelowItsMinimum_IsNoted(int? cool, int? cold, int? archive, int? delete, string expected)
    {
        var notes = InsightPlans.Notes(Render(Rule(Days(Changed, delete: 100)), Rule(Days(Changed, cool, cold, archive, delete))));

        notes.Count(note => note.Contains("for only", StringComparison.Ordinal)).Should().Be(expected.Length == 0 ? 0 : 1);
        notes.Exists(note => note.Contains(expected, StringComparison.Ordinal)).Should().Be(expected.Length > 0 || notes.Count > 0);
    }

    [Test]
    public void TierThatWasAlreadyBelowItsMinimum_IsNotNotedAgain()
    {
        InsightPlans.Notes(Render(Rule(Days(Changed, cool: 30, archive: 40)), Rule(Days(Changed, cool: 50, archive: 60)))).Should().BeEmpty();
        InsightPlans.Notes(Render(Rule(Days(Changed, cool: 30, archive: 40)), Rule(Days(Changed, cool: 50, archive: 55)))).Should().ContainSingle();
    }

    [Test]
    public void WaitAfterTheLastMove_CountsForTheMinimum()
    {
        string With(int wait) => Rule(Days(Changed, cool: 30, archive: 40) + $"\"tier_to_archive_after_days_since_last_tier_change_greater_than\": {wait},");

        InsightPlans.Notes(Render(Rule(Days(Changed, cool: 30)), With(30))).Should().BeEmpty();
        InsightPlans.Notes(Render(Rule(Days(Changed, cool: 30)), With(12))).Should().ContainSingle().Which.Should().Contain("for only 12 days");
        View(Render(null, With(12))).Should().Contain("Current data: archive tier, at the earliest | last move | - | 12 days").And.Contain("this can be later than drawn");
    }

    [Test]
    public void DisabledRule_DoesNothing()
    {
        var on = Rule(Days(Changed, delete: 100));
        var off = Rule(Days(Changed, delete: 10), enabled: "false");

        var html = Render(on, off);
        View(html).Should().Contain("rule is off").And.Contain("This rule is off and does nothing.").And.Contain("Rule is on | - | yes | no").And.NotContain("Deleted after 10 days");
        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.Notes(Render(off, on)).Should().Equal("⚠️ Rule r is switched on and deletes current data 100 days after the last change. This affects data that is more than 100 days old.");
    }

    [Test]
    public void RenamedRule_IsComparedWithItsOldName()
    {
        var html = Render(Rule(Days(Changed, delete: 100), name: "old"), Rule(Days(Changed, delete: 50), name: "new"));

        html.Should().Contain("<del><code>old</code></del> → <ins><code>new</code></ins>");
        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().StartWith("⚠️ Rule new deletes current data earlier: 50 days");
    }

    /// <summary>
    /// With the same filters twice, nothing says which rule got a new name.
    /// </summary>
    [Test]
    public void UnclearRename_IsNotCompared()
    {
        var html = Render(
            Rule(Days(Changed, delete: 100), name: "a") + "," + Rule(Days(Changed, delete: 200), name: "b"),
            Rule(Days(Changed, delete: 50), name: "c"));

        View(html).Should().Contain("New rule c").And.Contain("Removed rule a").And.Contain("Removed rule b");
        InsightPlans.Notes(html).Should().Equal("⚠️ Rule c is new and deletes current data 50 days after the last change. This affects data that is more than 50 days old.");
    }

    [Test]
    public void SeveralRules_KeepTheirFilters_AndUnchangedOnesAreCounted()
    {
        var same = Rule(Days(Changed, cool: 5), name: "same", prefix: "x/");
        var html = Render(
            Rule(Days(Changed, delete: 100), name: "a", prefix: "a/") + "," + same + "," + Rule(Days(Changed, delete: 7), name: "gone", prefix: "g/"),
            same + "," + Rule(Days(Changed, delete: 100), name: "a", prefix: "b/") + "," + Rule(Days(Changed, cool: 7), name: "added", prefix: "n/"));

        View(html).Should().Contain("Rule a applies to blockBlob, prefix a/, prefix b/").And.Contain("New rule added applies to blockBlob, prefix n/").And.Contain("Removed rule gone")
            .And.Contain("1 other rule has no visible change.").And.NotContain("Rule same");
        html.Should().Contain("<del>prefix a/</del>").And.Contain("<ins>prefix b/</ins>");
        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().StartWith("⚠️ Rule a now applies to more data than before");
    }

    [Test]
    public void NewPolicy_IsNoted_UnlessItsAccountIsNewToo()
    {
        var state = Policy(Rule(Days(Changed, delete: 30)));

        InsightPlans.Notes(InsightPlans.Render([InsightPlans.Change(Address, "create", null, state)])).Should().ContainSingle().Which.Should().Contain("is new and deletes current data 30 days");
        InsightPlans.Notes(InsightPlans.Render([InsightPlans.Change(Address, "create", null, state.Replace("\"storage_account_id\": \"x\",", string.Empty, StringComparison.Ordinal), "{\"storage_account_id\": true}")])).Should().BeEmpty();
    }

    [Test]
    [Arguments("-1", "")]
    [Arguments("null", "")]
    [Arguments("0", "Current data: archive tier | last change | - | 0 days")]
    public void ValueThatMeansNotSet_IsNoLimit(string value, string expected)
    {
        var html = Render(null, Rule($"\"tier_to_cold_after_days_since_modification_greater_than\": -1, \"tier_to_cool_after_days_since_modification_greater_than\": 9, \"tier_to_archive_after_days_since_modification_greater_than\": {value},"));

        View(html).Contains("archive tier", StringComparison.Ordinal).Should().Be(expected.Length > 0);
        View(html).Should().Contain("cool tier").And.Contain(expected.Length == 0 ? "9 days" : expected);
    }

    /// <summary>
    /// Before version 3.20 of the provider, 0 also meant "not set".
    /// </summary>
    [Test]
    public void ZeroOfAnOldProvider_IsNotUsed()
    {
        var html = Render(
            Rule("\"delete_after_days_since_modification_greater_than\": 100, \"tier_to_cool_after_days_since_modification_greater_than\": 0,"),
            Rule("\"delete_after_days_since_modification_greater_than\": 0, \"tier_to_cool_after_days_since_modification_greater_than\": 0,"));

        View(html).Should().Contain("0 days or not set").And.Contain("not drawn and were not compared");
        InsightPlans.Notes(html).Should().BeEmpty();
        html.Should().NotContain("class=\"scale-drawing\"").And.Contain("<details open><summary>Show as table");
    }

    [Test]
    public void DaysKnownAfterApply_AreNotCompared()
    {
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, delete: 100))), Policy(Rule(Days(Changed, cool: 5))), "{\"rule\": [{\"actions\": [{\"base_blob\": [{\"delete_after_days_since_modification_greater_than\": true}]}]}]}")]);

        View(html).Should().Contain("not readable").And.Contain("Current data: delete | last change | 100 days | ⏳ known after apply").And.Contain("known only after apply are not drawn");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    /// <summary>
    /// The drawing, the table and the notes must not depend on a sensitive number.
    /// </summary>
    [Test]
    [Arguments("{\"rule\": [{\"actions\": [{\"base_blob\": [{\"delete_after_days_since_modification_greater_than\": true}]}]}]}")]
    [Arguments("{\"rule\": [{\"actions\": [{\"base_blob\": true}]}]}")]
    [Arguments("{\"rule\": [{\"actions\": true}]}")]
    [Arguments("{\"rule\": true}")]
    [Arguments("true")]
    public void SensitiveDays_RevealNothing(string marks)
    {
        string Render(int before, int after) => InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, cool: 30, delete: before))), Policy(Rule(Days(Changed, cool: 30, delete: after)) + "," + Rule(Days(Changed, cool: 3), name: "visible")), beforeSensitive: marks, afterSensitive: marks)], "--hide-metadata");

        var html = Render(777, 555);

        Rules(html).Should().Be(Rules(Render(555, 777))).And.Be(Rules(Render(555, 555)));
        html.Should().NotContain("777").And.NotContain("555").And.NotContain("role=\"note\" data-tone=\"warning\"");
    }

    [Test]
    public void SensitivityOfOneSide_KeepsTheOtherVisible_WithoutAComparison()
    {
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, cool: 30, delete: 100))), Policy(Rule(Days(Changed, cool: 31, delete: 50))), afterSensitive: "{\"rule\": [{\"actions\": [{\"base_blob\": [{\"delete_after_days_since_modification_greater_than\": true}]}]}]}")]);

        View(html).Should().Contain("❌ Deleted after 100 days").And.Contain("Current data: delete | last change | 100 days | (sensitive)").And.NotContain("50 days");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    [Arguments("{}")]
    [Arguments("{\"rule\": null}")]
    [Arguments("{\"rule\": [null, 5, \"x\", [], {}]}")]
    [Arguments("{\"rule\": {\"name\": 1, \"enabled\": \"maybe\", \"actions\": \"none\", \"filters\": 3}}")]
    [Arguments("{\"rule\": [{\"name\": \"r\", \"enabled\": true, \"filters\": [{\"match_blob_index_tag\": [1, {\"name\": \"a\"}]}], \"actions\": [{\"base_blob\": [{\"delete_after_days_since_modification_greater_than\": 99999999999, \"tier_to_cool_after_days_since_modification_greater_than\": -5, \"tier_to_archive_after_days_since_modification_greater_than\": 1.5}]}]}]}")]
    [Arguments("{\"rule\": [{\"name\": \"r\"}, {\"name\": \"r\"}]}")]
    public void DamagedPolicies_StillGiveAReport(string state)
    {
        var whole = Policy(Rule(Days(Changed, cool: 30, delete: 100)));

        InsightPlans.Render([InsightPlans.Change(Address, "update", state, whole)]).Should().Contain(Address);
        InsightPlans.Render([InsightPlans.Change(Address, "update", whole, state)]).Should().Contain(Address);
        InsightPlans.Render([InsightPlans.Change(Address, "create", null, state)]).Should().Contain(Address);
    }

    [Test]
    public void DestroyedPolicy_ShowsItsRules_WithoutANote()
    {
        var html = InsightPlans.Render([InsightPlans.Change(Address, "delete", Policy(Rule(Days(Changed, delete: 100))), null)]);

        View(html).Should().Contain("Removed").And.Contain("❌ Deleted after 100 days");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    /// <summary>
    /// A sensitive filter could be any filter, so a new rule is not the renamed form of a removed one (review #19).
    /// </summary>
    [Test]
    [Arguments("{\"rule\": [{\"filters\": true}]}", "{}")]
    [Arguments("{\"rule\": [{\"filters\": [{\"prefix_match\": [true]}]}]}", "{}")]
    [Arguments("{}", "{\"rule\": [{\"filters\": [{\"prefix_match\": [true]}]}]}")]
    public void RuleWithSensitiveFilters_IsNotARenamedOne(string beforeMarks, string afterMarks)
    {
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, delete: 30), name: "old")), Policy(Rule(Days(Changed, delete: 30), name: "new")), beforeSensitive: beforeMarks, afterSensitive: afterMarks)]);

        View(html).Should().Contain("New rule new").And.Contain("Removed rule old");
        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().Contain("Rule new is new and deletes current data 30 days after the last change.");
    }

    [Test]
    [Arguments("{}")]
    [Arguments("[{}]")]
    [Arguments("[]")]
    [Arguments("null")]
    [Arguments("[{\"blob_types\": [[]]}, {}]")]
    public void RenamedRuleWithEmptyFilters_IsOneRule(string filters)
    {
        string Rules(string name) => Policy($$"""{"name": "{{name}}", "enabled": true, "filters": {{filters}}, "actions": [{"base_blob": [{"delete_after_days_since_modification_greater_than": 30}]}]}""");

        var html = InsightPlans.Render([InsightPlans.Change(Address, "update", Rules("old"), Rules("new"))]);

        View(html).Should().Contain("Rule old → new applies to");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void RulesWithFiltersKnownAfterApply_AreNotRenamedOnes()
    {
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, delete: 30), name: "old")), Policy(Rule(Days(Changed, delete: 30), name: "new")), unknown: "{\"rule\": [{\"filters\": true}]}")]);

        View(html).Should().Contain("New rule new").And.Contain("Removed rule old");
    }

    /// <summary>
    /// The days since the last move decide when data goes to the archive tier, so a stay cannot be compared without them.
    /// Deletion does not depend on them (review #19).
    /// </summary>
    [Test]
    public void SensitiveDaysSinceTheLastMove_AreNamed_AndHideNoDeletion()
    {
        const string wait = "\"tier_to_archive_after_days_since_last_tier_change_greater_than\": 60,";
        const string marks = "{\"rule\": [{\"actions\": [{\"base_blob\": [{\"tier_to_archive_after_days_since_last_tier_change_greater_than\": true}]}]}]}";
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, cool: 10, archive: 20, delete: 365) + wait)), Policy(Rule(Days(Changed, cool: 10, archive: 20, delete: 300))), beforeSensitive: marks)]);

        View(html).Should().Contain("Parts that are sensitive are not drawn and were not compared.");
        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().Contain("deletes current data earlier: 300 days");
    }

    [Test]
    public void SensitiveTierLimit_HidesNoEarlierDeletion()
    {
        const string marks = "{\"rule\": [{\"actions\": [{\"base_blob\": [{\"tier_to_cool_after_days_since_modification_greater_than\": true}]}]}]}";
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, cool: 10, delete: 365))), Policy(Rule(Days(Changed, cool: 10, delete: 300))), beforeSensitive: marks, afterSensitive: marks)]);

        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().Contain("deletes current data earlier: 300 days");
    }

    /// <summary>
    /// Days since different events are not compared, but a new limit can delete data earlier than the old one. It cannot if
    /// the old limit counts from an earlier event and has no more days: it was always reached first.
    /// </summary>
    [Test]
    [Arguments(Changed, 365, Created, 10, true)]
    [Arguments(Changed, 10, Created, 365, true)]
    [Arguments(Accessed, 10, Changed, 365, true)]
    [Arguments(Accessed, 10, Created, 365, true)]
    [Arguments(Created, 30, Changed, 29, true)]
    [Arguments(Created, 30, Changed, 30, false)]
    [Arguments(Created, 30, Accessed, 365, false)]
    [Arguments(Changed, 30, Accessed, 30, false)]
    [Arguments(Changed, 30, Accessed, 29, true)]
    public void DeletionWithAnotherStartDate_IsNoted_UnlessTheOldOneAlwaysCameFirst(string oldEvent, int oldDays, string newEvent, int newDays, bool isNoted)
    {
        var switched = Render(Rule(Days(oldEvent, delete: oldDays)), Rule(Days(newEvent, delete: newDays)));
        var added = Render(Rule(Days(oldEvent, delete: oldDays)), Rule(Days(oldEvent, delete: oldDays) + Days(newEvent, delete: newDays)));

        string[] expected = isNoted
            ? [$"⚠️ Rule r now deletes current data {newDays} days after {Event(newEvent)}, before only {oldDays} days after {Event(oldEvent)}. These days count from different events, so some data can be deleted earlier than before."]
            : [];
        InsightPlans.Notes(switched).Should().Equal(expected);
        InsightPlans.Notes(added).Should().Equal(expected);

        static string Event(string name) => name switch { Changed => "the last change", Accessed => "the last access", _ => "creation" };
    }

    [Test]
    public void EarlierDeletion_ThatAnotherLimitAlwaysPrecedes_IsNotNoted()
        => InsightPlans.Notes(Render(Rule(Days(Changed, delete: 365) + Days(Created, delete: 50)), Rule(Days(Changed, delete: 100) + Days(Created, delete: 50)))).Should().BeEmpty();

    [Test]
    [Arguments("delete_after_days_since_modification_greater_than")]
    [Arguments("tier_to_cool_after_days_since_modification_greater_than")]
    public void DeletionWithAnotherStartDate_AfterASensitiveLimit_IsNotNoted(string hidden)
    {
        var marks = $"{{\"rule\": [{{\"actions\": [{{\"base_blob\": [{{\"{hidden}\": true}}]}}]}}]}}";
        var html = InsightPlans.Render([InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, cool: 5, delete: 365))), Policy(Rule(Days(Created, delete: 10))), beforeSensitive: marks)]);

        InsightPlans.Notes(html).Should().BeEmpty();
    }

    /// <summary>
    /// A rule with the same days deletes data for the first time when it applies to more data.
    /// </summary>
    [Test]
    [Arguments("[\"blockBlob\"]|[\"logs/tmp/\"]|[]", "[\"blockBlob\"]|[]|[]", true)]
    [Arguments("[\"blockBlob\"]|[\"logs/tmp/\"]|[]", "[\"blockBlob\"]|[\"\"]|[]", true)]
    [Arguments("[\"blockBlob\"]|[\"logs/tmp/\"]|[]", "[\"blockBlob\"]|[\"logs/\"]|[]", true)]
    [Arguments("[\"blockBlob\"]|[\"logs/\"]|[]", "[\"blockBlob\"]|[\"data/\"]|[]", true)]
    [Arguments("[\"blockBlob\"]|[\"logs/\"]|[]", "[\"blockBlob\"]|[\"Logs/\"]|[]", true)]
    [Arguments("[\"blockBlob\"]|[\"a/\"]|[]", "[\"blockBlob\"]|[\"a/\", \"b/\"]|[]", true)]
    [Arguments("[\"blockBlob\"]|[]|[]", "[\"appendBlob\", \"blockBlob\"]|[]|[]", true)]
    [Arguments("[\"blockBlob\"]|[]|[{\"name\": \"a\", \"value\": \"1\"}]", "[\"blockBlob\"]|[]|[]", true)]
    [Arguments("[\"blockBlob\"]|[]|[{\"name\": \"a\", \"value\": \"1\"}]", "[\"blockBlob\"]|[]|[{\"name\": \"a\", \"value\": \"2\"}]", true)]
    [Arguments("[\"blockBlob\"]|[\"a/\"]|[]", "[\"blockBlob\"]|[\"b/\"]|[{\"name\": \"a\", \"value\": \"1\"}]", true)]
    [Arguments("[\"blockBlob\"]|[]|[]", "[\"blockBlob\"]|[\"a/\"]|[]", false)]
    [Arguments("[\"blockBlob\"]|[\"logs/\"]|[]", "[\"blockBlob\"]|[\"logs/a/\", \"logs/b/\"]|[]", false)]
    [Arguments("[\"blockBlob\", \"appendBlob\"]|[\"a/\", \"b/\"]|[]", "[\"appendBlob\", \"blockBlob\"]|[\"b/\", \"a/\"]|[]", false)]
    [Arguments("[\"blockBlob\"]|[]|[]", "[\"blockBlob\"]|[]|[{\"name\": \"a\", \"value\": \"1\"}]", false)]
    [Arguments("[\"blockBlob\"]|[]|[{\"name\": \"a\", \"value\": \"1\"}]", "[\"blockBlob\"]|[]|[{\"name\": \"b\", \"value\": \"1\"}, {\"name\": \"a\", \"operation\": \"==\", \"value\": \"1\"}]", false)]
    [Arguments("[\"blockBlob\"]|[\"a/\"]|[]", "[\"blockBlob\"]|[[1]]|[]", false)]
    [Arguments("[\"blockBlob\"]|[\"a/\"]|[{\"name\": [1]}]", "[\"blockBlob\"]|[]|[]", false)]
    public void WiderFilter_IsNoted(string before, string after, bool isNoted)
    {
        var limits = Days(Changed, delete: 10);
        string[] expected = isNoted ? ["⚠️ Rule r now applies to more data than before and deletes it too: current data 10 days after the last change."] : [];

        InsightPlans.Notes(Render(Filtered(before, limits), Filtered(after, limits))).Should().Equal(expected);
        InsightPlans.Notes(Render(Filtered(before, Days(Changed, cool: 40)), Filtered(after, Days(Changed, cool: 40)))).Should().BeEmpty(because: "the rule deletes nothing");
    }

    [Test]
    public void WiderFilterWithOtherDays_HasOneNote()
    {
        const string narrow = "[\"blockBlob\"]|[\"a/\"]|[]";
        const string wide = "[\"blockBlob\"]|[\"a/\", \"b/\"]|[]";

        InsightPlans.Notes(Render(Filtered(narrow, Days(Changed, delete: 10)), Filtered(wide, Days(Changed, delete: 5)))).Should().ContainSingle()
            .Which.Should().Contain("deletes current data earlier: 5 days after the last change instead of 10 days.").And.EndWith("The rule also applies to more data than before.");
        InsightPlans.Notes(Render(Filtered(narrow, Days(Changed, delete: 5)), Filtered(wide, Days(Changed, delete: 10)))).Should()
            .Equal("⚠️ Rule r now applies to more data than before and deletes it too: current data 10 days after the last change.");
    }

    /// <summary>
    /// A note, or its absence, must not say anything about a filter that cannot be read.
    /// </summary>
    [Test]
    [Arguments("{\"rule\": [{\"filters\": true}]}", "{}", "{}")]
    [Arguments("{}", "{\"rule\": [{\"filters\": [{\"prefix_match\": [true]}]}]}", "{}")]
    [Arguments("{\"rule\": [{\"filters\": [{\"blob_types\": true}]}]}", "{}", "{}")]
    [Arguments("{}", "{}", "{\"rule\": [{\"filters\": [{\"prefix_match\": true}]}]}")]
    public void WiderFilterThatCannotBeRead_IsNotNoted(string beforeMarks, string afterMarks, string unknown)
    {
        var limits = Days(Changed, delete: 10);
        var html = InsightPlans.Render(
            [InsightPlans.Change(Address, "update", Policy(Filtered("[\"blockBlob\"]|[\"logs/tmp/\"]|[]", limits)), Policy(Filtered("[\"blockBlob\"]|[\"logs/\"]|[]", limits)), unknown, beforeMarks, afterMarks)]);

        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void RemovedFilter_IsNamedAsOpenToAll()
    {
        var limits = Days(Changed, delete: 10);
        const string all = "[\"blockBlob\"]|[]|[]";
        const string some = "[\"blockBlob\"]|[\"a/\"]|[{\"name\": \"t\", \"value\": \"1\"}]";

        InsightPlans.ViewMarkup(Render(Filtered(some, limits), Filtered(all, limits)), Address).Should()
            .Contain("applies to blockBlob, <del>prefix a/</del>, <del>tag t == 1</del>, <ins>all prefixes</ins>, <ins>any tags</ins>");
        InsightPlans.ViewMarkup(Render(Filtered(all, limits), Filtered(some, limits)), Address).Should()
            .Contain("applies to blockBlob, <del>all prefixes</del>, <del>any tags</del>, <ins>prefix a/</ins>, <ins>tag t == 1</ins>");
    }

    [Test]
    public void ChangeOutsideTheRules_HasNoTimeline()
        => InsightPlans.Render([InsightPlans.Change(Address, "update", Policy(Rule(Days(Changed, delete: 100))), Policy(Rule(Days(Changed, delete: 100))).Replace("\"x\"", "\"y\"", StringComparison.Ordinal))])
            .Should().NotContain("class=\"scale-drawing\"");

    private static LifecycleLimits Limits(params int?[] days)
    {
        var limits = new LifecycleLimits();
        for (var index = 0; index < days.Length; index++)
        {
            limits.Add(days[index] is { } value ? new LifecycleLimit(LifecycleAction.Cool + index, value, Oocx.TfPlan2Md.Reporting.States.StateGap.None, string.Empty) : null);
        }

        return limits;
    }

    private static string Days(string since, int? cool = null, int? cold = null, int? archive = null, int? delete = null)
        => $"\"tier_to_cool_after_days_since_{since}_greater_than\": {cool ?? -1}, \"tier_to_cold_after_days_since_{since}_greater_than\": {cold ?? -1}, "
            + $"\"tier_to_archive_after_days_since_{since}_greater_than\": {archive ?? -1}, \"delete_after_days_since_{since}_greater_than\": {delete ?? -1},";

    private static string Snapshot(string limits) => $"{{\"tier_to_cold_after_days_since_creation_greater_than\": -1, {limits}}}";

    private static string Rule(string baseBlob, string snapshot = "", string version = "", string name = "r", string enabled = "true", string prefix = "p/")
        => $$"""{"name": "{{name}}", "enabled": {{enabled}}, "filters": [{"blob_types": ["blockBlob"], "prefix_match": ["{{prefix}}"], "match_blob_index_tag": []}], "actions": [{"base_blob": [{{{baseBlob}} "auto_tier_to_hot_from_cool_enabled": false}], "snapshot": [{{snapshot}}], "version": [{{version}}]}]}""";

    /// <summary>A rule with its own filters: the blob types, the prefixes and the tags, separated by a line.</summary>
    private static string Filtered(string filters, string baseBlob)
        => filters.Split('|') is [var types, var prefixes, var tags]
            ? $$"""{"name": "r", "enabled": true, "filters": [{"blob_types": {{types}}, "prefix_match": {{prefixes}}, "match_blob_index_tag": {{tags}}}], "actions": [{"base_blob": [{{{baseBlob}} "auto_tier_to_hot_from_cool_enabled": false}]}]}"""
            : throw new ArgumentException("Three parts are needed.", nameof(filters));

    private static string Policy(string rules) => $$"""{"id": "i", "storage_account_id": "x", "rule": [{{rules}}]}""";

    private static string Render(string? before, string? after)
    {
        var action = before is null ? "create" : "update";
        var change = InsightPlans.Change(Address, action, before is null ? null : Policy(before), Policy(after!));
        return InsightPlans.Render([change]);
    }

    private static string View(string html) => InsightPlans.Text(InsightPlans.ViewMarkup(html, Address));

    /// <summary>The view without the header of the card, which counts the changed attributes.</summary>
    private static string Rules(string html)
    {
        var view = InsightPlans.ViewMarkup(html, Address);
        var start = view.IndexOf("</summary>", StringComparison.Ordinal);
        return start < 0 ? string.Empty : view[start..];
    }

    /// <summary>The bars of the first drawing with the days at which they start and end; its last limit is day 365.</summary>
    private static IEnumerable<string> Bars(string html)
        => System.Text.RegularExpressions.Regex.Matches(InsightPlans.ViewMarkup(html, Address), "data-kind=\"(\\w+)\">(?:<title>[^<]*</title>)?<rect x=\"([0-9.]+)\" width=\"([0-9.]+)\"", System.Text.RegularExpressions.RegexOptions.NonBacktracking)
            .Select(bar => (Kind: bar.Groups[1].Value, From: Number(bar.Groups[2].Value) - 150, Width: Number(bar.Groups[3].Value)))
            .Select(bar => $"{bar.Kind} {Math.Round(bar.From * 365 / 800)} to {Math.Round((bar.From + bar.Width) * 365 / 800)}");

    private static double Number(string text) => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
}
