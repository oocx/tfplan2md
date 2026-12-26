using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.Providers.AzureRM.Html.Explanations;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the value explanations: every kind before and after a change, values that only look similar, and that a hidden
/// value is neither explained nor compared with (R7).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </summary>
public partial class HtmlValueExplanationTests
{
    [Test]
    [Arguments("10.0.1.0/24", "10.0.1.0 – 10.0.1.255, 256 addresses")]
    [Arguments("10.0.1.7/24", "10.0.1.0 – 10.0.1.255, 256 addresses")]
    [Arguments("0.0.0.0/0", "0.0.0.0 – 255.255.255.255, 4,294,967,296 addresses")]
    [Arguments("192.168.0.0/31", "192.168.0.0 – 192.168.0.1, 2 addresses")]
    [Arguments("203.0.113.9/32", "1 address")]
    [Arguments("10.0.1.0", null)]
    [Arguments("10.0.1.0/33", null)]
    [Arguments("10.0.1.0/024", null)]
    [Arguments("10.0.1.0/", null)]
    [Arguments("10.0.256.0/24", null)]
    [Arguments("10.0.1/24", null)]
    [Arguments("10.0.01.0/24", null)]
    [Arguments("10.0.1.0/24 ", null)]
    [Arguments("2001:db8::/32", null)]
    [Arguments("text/plain", null)]
    public void Ipv4Range_IsExplained_OnlyInItsPlainForm(string value, string? expected)
        => new Ipv4RangeExplainer().Describe("azurerm_firewall", "source_addresses", value)?.Text.Should().Be(expected);

    [Test]
    [Arguments("address_space", true)]
    [Arguments("security_rule[0].source_address_prefixes", true)]
    [Arguments("cidr_block", true)]
    [Arguments("ip_rules", true)]
    [Arguments("description", false)]
    [Arguments("ipsum", false)]
    [Arguments("version", false)]
    public void Ipv4Range_IsExplained_OnlyInAddressAttributes(string path, bool expected)
        => (new Ipv4RangeExplainer().Describe("t", path, "10.0.0.0/8") is not null).Should().Be(expected);

    [Test]
    [Arguments("10.0.0.0/32", "10.0.0.0/31", "1 more address.")]
    [Arguments("10.0.0.0/31", "10.0.0.0/32", "1 fewer address.")]
    [Arguments("10.0.0.0/30", "10.0.0.0/32", "3 fewer addresses.")]
    [Arguments("10.0.0.0/24", "10.0.1.0/24", "The number of addresses stays the same.")]
    public void Ipv4Range_ComparesTheNumberOfAddresses(string before, string after, string expected)
        => new Ipv4RangeExplainer().Compare(before, after).Should().Be(expected);

    [Test]
    [Arguments("schedule_trigger_config[0].cron_expression", true)]
    [Arguments("cron_expression", true)]
    [Arguments("tags.my_cron_expression", false)]
    public void Schedule_IsExplained_OnlyInItsAttribute(string path, bool expected)
        => (new ContainerAppJobScheduleExplainer().Describe("azurerm_container_app_job", path, "0 2 * * *") is not null).Should().Be(expected);

    [Test]
    [Arguments("P14D", "14 days")]
    [Arguments("P1D", "1 day")]
    [Arguments("P2W", "2 weeks")]
    [Arguments("P1Y2M10DT2H30M", "1 year 2 months 10 days 2 hours 30 minutes")]
    [Arguments("PT1M", "1 minute")]
    [Arguments("P1M", "1 month")]
    [Arguments("PT0S", "0 seconds")]
    [Arguments("P1DT0H", "1 day")]
    [Arguments("P10675199DT2H48M5.4775807S", "10,675,199 days 2 hours 48 minutes 5.4775807 seconds")]
    [Arguments("P", null)]
    [Arguments("PT", null)]
    [Arguments("P1DT", null)]
    [Arguments("P1", null)]
    [Arguments("PD", null)]
    [Arguments("p14d", null)]
    [Arguments("P1W2D", null)]
    [Arguments("P1D1D", null)]
    [Arguments("PT1M1H", null)]
    [Arguments("P1.5D", null)]
    [Arguments("PT1.S", null)]
    [Arguments("P1H", null)]
    [Arguments("P14D ", null)]
    [Arguments("P1v3", null)]
    [Arguments("PREMIUM", null)]
    [Arguments("P12345678901D", null)]
    public void Duration_IsExplained_OnlyWhenTheWholeValueIsOne(string value, string? expected)
        => IsoDuration.TryParse(value)?.Text.Should().Be(expected);

    [Test]
    [Arguments("P90D", "P14D", "76 days shorter.")]
    [Arguments("PT1M", "PT1M30S", "30 seconds longer.")]
    [Arguments("P1W", "P7D", "The length stays the same.")]
    [Arguments("P1Y", "P18M", "6 months longer.")]
    [Arguments("P1M", "P30D", null)]
    [Arguments("P10675199DT2H48M5.4775807S", "P14D", null)]
    public void Duration_ComparesBothSides_ExceptMonthsWithDays(string before, string after, string? expected)
        => new DurationExplainer().Compare(before, after).Should().Be(expected);

    [Test]
    [Arguments("0 2 * * 1-5", "02:00 UTC, Monday to Friday")]
    [Arguments("30 2,14 * * *", "02:30, 14:30 UTC, every day")]
    [Arguments("*/15 * * * *", "every 15 minutes, every day")]
    [Arguments("* * * * *", "every minute, every day")]
    [Arguments("0 * * * *", "every hour, every day")]
    [Arguments("5 * * * *", "every hour from 00:05 to 23:05 UTC, every day")]
    [Arguments("*/15 8-17 * * 1-5", "every 15 minutes from 08:00 to 17:45 UTC, Monday to Friday")]
    [Arguments("0,10 8-17 * * *", "20 times a day from 08:00 to 17:10 UTC, every day")]
    [Arguments("0 6 * * 0,6", "06:00 UTC, Saturday, Sunday")]
    [Arguments("0 6 * * 0,5,6", "06:00 UTC, Friday to Sunday")]
    [Arguments("0 6 1,15 * *", "06:00 UTC, on day 1, 15 of the month")]
    [Arguments("0 6 * 1,7 *", "06:00 UTC, every day, in January, July")]
    [Arguments("0 6 1 * 1", null)]
    [Arguments("0 6 1 * 0-6", null)]
    [Arguments("0 6 * * MON", null)]
    [Arguments("0 6 * * 7", null)]
    [Arguments("0 24 * * *", null)]
    [Arguments("60 1 * * *", null)]
    [Arguments("5/15 * * * *", null)]
    [Arguments("*/0 * * * *", null)]
    [Arguments("5-1 * * * *", null)]
    [Arguments("0 0 6 * * *", null)]
    [Arguments("@daily", null)]
    [Arguments("", null)]
    public void Schedule_IsExplained_OnlyWhenItsMeaningIsCertain(string value, string? expected)
        => CronSchedule.TryParse(value)?.Describe("UTC").Should().Be(expected);

    [Test]
    public void KnownValues_CoverEveryReplicationType_AndTheCurrentPlanSizes()
    {
        foreach (var type in new[] { "LRS", "ZRS", "GRS", "RAGRS", "GZRS", "RAGZRS" })
        {
            KnownValueExplainer.StorageReplication.Describe("azurerm_storage_account", "account_replication_type", type)!.Text.Should().Contain("survives");
        }

        var sizes = KnownValueExplainer.AppServicePlanSize;
        sizes.Describe("azurerm_service_plan", "sku_name", "P1v3")!.Text.Should().Be("2 vCPU, 8 GB memory");
        sizes.Describe("azurerm_service_plan", "sku_name", "B1")!.Text.Should().Be("1 vCPU, 1.75 GB memory");
        sizes.Describe("azurerm_service_plan", "sku_name", "Y1").Should().BeNull(because: "no page states its cores and memory");
        sizes.Describe("azurerm_key_vault", "sku_name", "B1").Should().BeNull(because: "the size belongs to App Service plans");
    }

    [Test]
    [Arguments("azurerm_subnet", "address_prefixes", "10.0.1.0/24", "251 usable in Azure")]
    [Arguments("azurerm_virtual_network", "subnet[0].address_prefixes", "10.0.1.0/29", "3 usable in Azure")]
    [Arguments("azurerm_virtual_network", "address_space", "10.0.0.0/16", null)]
    [Arguments("azurerm_subnet", "address_prefixes", "10.0.1.0/30", null)]
    [Arguments("azurerm_route", "address_prefix", "10.0.1.0/24", null)]
    public void Subnet_AddsTheUsableAddresses(string type, string path, string value, string? expected)
        => new SubnetExplainer().Describe(type, path, value)?.Text.Should().Be(expected);

    [Test]
    public void ChangedValues_ShareOnePopover_ThatComparesBothSides()
    {
        var html = InsightPlans.Render([Queue("a", "P90D", "P14D"), Queue("b", "P90D", "P14D")]);

        Popovers(html).Should().Equal("Before: P90D 90 days|After: P14D 14 days|76 days shorter.");
        ExplanationButtonRegex().Count(html).Should().Be(4, because: "both sides in both resources open it");
    }

    [Test]
    public void SubnetPrefix_CombinesBothExplanations()
        => Popovers(InsightPlans.Render([InsightPlans.Change("azurerm_subnet.a", "update", """{"address_prefixes":["10.0.1.0/24"]}""", """{"address_prefixes":["10.0.1.0/25"]}""")]))
            .Should().Equal("Before: 10.0.1.0/24 10.0.1.0 – 10.0.1.255, 256 addresses, 251 usable in Azure|After: 10.0.1.0/25 10.0.1.0 – 10.0.1.127, 128 addresses, 123 usable in Azure|128 fewer addresses.");

    [Test]
    public void SeveralChangedElements_AreNotComparedWithEachOther()
    {
        var html = InsightPlans.Render([InsightPlans.Change(
            "azurerm_virtual_network.a", "update", """{"address_space":["10.0.0.0/16","10.1.0.0/16"]}""", """{"address_space":["10.2.0.0/24","10.3.0.0/24"]}""")]);

        Popovers(html).Should().HaveCount(4).And.NotContain(text => text.Contains("Before", StringComparison.Ordinal));
    }

    [Test]
    public void Schedule_DrawsTheWeek_ExceptForDaysOfTheMonth()
    {
        InsightPlans.Render([Job("0 2 * * 1-5")]).Should().Contain("<svg class=\"week\"").And.Contain("02:00 UTC, Monday to Friday");
        InsightPlans.Render([Job("0 2 1 * *")]).Should().NotContain("<svg").And.Contain("on day 1 of the month");
        InsightPlans.Render([InsightPlans.Change("azurerm_other_job.a", "create", null, """{"cron_expression":"0 2 * * 1-5"}""")])
            .Should().NotContain("02:00 UTC", because: "the time zone of another service is not checked");
    }

    [Test]
    public void PortAttribute_KeepsItsExplanation_WhenTheViewIsOff()
    {
        var change = InsightPlans.Change("azurerm_example.a", "create", null, """{"port":443,"address_range":"10.0.0.0/16"}""");

        InsightPlans.Render([change], "--no-html-value-explanations").Should().Contain("id=\"pt-443\"").And.NotContain("id=\"ex-");
        InsightPlans.Render([change.DeepClone().AsObject()]).Should().Contain("id=\"pt-443\"").And.Contain("id=\"ex-0\"");
    }

    [Test]
    [Arguments("""{"default_message_ttl":true}""", "{}", "P14D 14 days")]
    [Arguments("{}", """{"default_message_ttl":true}""", "P90D 90 days")]
    public void HiddenSide_IsNeitherExplainedNorCompared(string beforeSensitive, string afterSensitive, string expected)
    {
        var html = InsightPlans.Render([InsightPlans.Change(
            "azurerm_servicebus_queue.a", "update", """{"default_message_ttl":"P90D"}""", """{"default_message_ttl":"P14D"}""", "{}", beforeSensitive, afterSensitive)]);

        // The report hides a value on both sides when one side marks it, so at most the visible side is explained.
        Popovers(html).Should().BeSubsetOf([expected]);
        html.Should().NotContain("76 days").And.NotContain("shorter");
    }

    [Test]
    public void UnknownMissingAndUnexpectedValues_GetNoExplanation()
    {
        var html = InsightPlans.Render([
            InsightPlans.Change("azurerm_subnet.unknown", "update", """{"address_prefixes":["10.0.1.0/24"]}""", """{}""", """{"address_prefixes":true}"""),
            InsightPlans.Change("azurerm_subnet.number", "update", """{"address_prefixes":5}""", """{"address_prefixes":{"a":"b"}}"""),
            InsightPlans.Change("azurerm_service_plan.odd", "update", """{"sku_name":null}""", """{"sku_name":true}"""),
        ]);

        Popovers(html).Should().Equal("10.0.1.0/24 10.0.1.0 – 10.0.1.255, 256 addresses, 251 usable in Azure");
    }

    /// <summary>
    /// Builds a queue whose message lifetime changes.
    /// </summary>
    private static System.Text.Json.Nodes.JsonObject Queue(string name, string before, string after)
        => InsightPlans.Change("azurerm_servicebus_queue." + name, "update", $$"""{"default_message_ttl":"{{before}}"}""", $$"""{"default_message_ttl":"{{after}}"}""");

    /// <summary>
    /// Builds a job with a schedule.
    /// </summary>
    private static System.Text.Json.Nodes.JsonObject Job(string cron)
        => InsightPlans.Change("azurerm_container_app_job.a", "create", null, $$"""{"schedule_trigger_config":[{"cron_expression":"{{cron}}"}]}""");

    /// <summary>
    /// Returns the text of each explanation, its paragraphs separated by <c>|</c>.
    /// </summary>
    private static List<string> Popovers(string html)
        => ExplanationRegex().Matches(html)
            .Select(match => WebUtility.HtmlDecode(TagRegex().Replace(match.Groups[1].Value.Replace("</p>", "|", StringComparison.Ordinal), string.Empty)).TrimEnd('|'))
            .ToList();

    [GeneratedRegex("id=\"ex-[0-9]+\" role=\"tooltip\">(.*?)</div>", RegexOptions.Singleline, 1000)]
    private static partial Regex ExplanationRegex();

    [GeneratedRegex("<button[^>]* interestfor=\"ex-", RegexOptions.None, 1000)]
    private static partial Regex ExplanationButtonRegex();

    [GeneratedRegex("<[^>]+>", RegexOptions.None, 1000)]
    private static partial Regex TagRegex();
}
