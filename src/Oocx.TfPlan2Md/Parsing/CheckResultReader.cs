using static Oocx.TfPlan2Md.Parsing.JsonTypeNames;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads the check results of a plan for <see cref="TerraformPlanReader"/>.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).
/// </summary>
internal static class CheckResultReader
{
    /// <summary>Reads an address.</summary>
    private static readonly JsonRecordBinding<CheckAddress> AddressBinding = new(
        Namespace + "CheckAddress", new CheckAddress(), StringComparer.OrdinalIgnoreCase)
    {
        ["to_display"] = static (ref reader, address) => address with { ToDisplay = reader.ReadString() },
    };

    /// <summary>Reads a failed condition.</summary>
    private static readonly JsonRecordBinding<CheckProblem> ProblemBinding = new(
        Namespace + "CheckProblem", new CheckProblem(), StringComparer.OrdinalIgnoreCase)
    {
        ["message"] = static (ref reader, problem) => problem with { Message = reader.ReadString() },
    };

    /// <summary>Reads the result of one instance.</summary>
    private static readonly JsonRecordBinding<CheckInstance> InstanceBinding = new(
        Namespace + "CheckInstance", new CheckInstance(), StringComparer.OrdinalIgnoreCase)
    {
        ["address"] = static (ref reader, instance) => instance with { Address = reader.ReadRecord(AddressBinding) },
        ["status"] = static (ref reader, instance) => instance with { Status = reader.ReadString() },
        ["problems"] = static (ref reader, instance) => instance with
        {
            Problems = reader.ReadList(List + "[" + Namespace + "CheckProblem]", static (ref element) => element.ReadRecord(ProblemBinding) ?? new CheckProblem()),
        },
    };

    /// <summary>Reads the result of one configuration object.</summary>
    private static readonly JsonRecordBinding<CheckResult> CheckBinding = new(
        Namespace + "CheckResult", new CheckResult(), StringComparer.OrdinalIgnoreCase)
    {
        ["address"] = static (ref reader, check) => check with { Address = reader.ReadRecord(AddressBinding) },
        ["status"] = static (ref reader, check) => check with { Status = reader.ReadString() },
        ["instances"] = static (ref reader, check) => check with
        {
            Instances = reader.ReadList(List + "[" + Namespace + "CheckInstance]", static (ref element) => element.ReadRecord(InstanceBinding) ?? new CheckInstance()),
        },
    };

    /// <summary>Reads a list of check results.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The list, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static List<CheckResult>? ReadChecks(ref JsonBindingReader reader)
        => reader.ReadList(List + "[" + Namespace + "CheckResult]", static (ref element) => element.ReadRecord(CheckBinding) ?? new CheckResult());
}
