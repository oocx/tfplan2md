namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Represents the result of the conditions of one configuration object: a <c>check</c> block, a resource, an output or
/// a variable.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).
/// </summary>
/// <param name="Address">The checked object.</param>
/// <param name="Status">The combined result: <c>pass</c>, <c>fail</c>, <c>error</c> or <c>unknown</c>.</param>
/// <param name="Instances">The results per instance; missing when Terraform could not expand the object.</param>
public record CheckResult(
    CheckAddress? Address = null,
    string? Status = null,
    IReadOnlyList<CheckInstance>? Instances = null
);

/// <summary>
/// Represents the address of a checked object or of one of its instances.
/// </summary>
/// <param name="ToDisplay">The address as Terraform shows it.</param>
public record CheckAddress(string? ToDisplay = null);

/// <summary>
/// Represents the result of the conditions of one instance.
/// </summary>
/// <param name="Address">The instance.</param>
/// <param name="Status">The result.</param>
/// <param name="Problems">The failed conditions. Terraform leaves out those whose message is sensitive or ephemeral.</param>
public record CheckInstance(
    CheckAddress? Address = null,
    string? Status = null,
    IReadOnlyList<CheckProblem>? Problems = null
);

/// <summary>
/// Represents a failed condition.
/// </summary>
/// <param name="Message">The error message from the configuration.</param>
public record CheckProblem(string? Message = null);
