using System.Text;

namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Provides formatted help text for the tfplan2md command-line interface.
/// </summary>
public static class HelpTextProvider
{
    /// <summary>
    /// Number of characters to pad option names to ensure descriptions align.
    /// </summary>
    private const int OptionPadding = 50;

    /// <summary>
    /// Generates the complete help text including usage, options, and examples.
    /// </summary>
    /// <returns>A formatted help text string ready for display.</returns>
    public static string GetHelpText()
    {
        var options = new (string Option, string Description)[]
        {
            ("-o, --output <file>", "Write output to a file instead of stdout."),
            ("--format <markdown|html>", "Output format (default: markdown). html writes a self-contained HTML report."),
            ("--html-output <file>", "Also write the HTML report to this file, next to the markdown output."),
            ("-t, --template <name>", "Use a built-in template by name (default or summary)."),
            ("--report-title <title>", "Override the report title (level-1 heading) with a custom value."),
            ("-p, --principal-mapping <file>", "Map principal IDs to names using a JSON file."),
            ("--network-mapping <file>", "Name networks and IP addresses with a JSON file, in addition to the names from the plan."),
            ("--no-network-names", "Show networks and IP addresses without names."),
            ("--no-resolve-guids", "Turn off identity resolution for generic attributes, drift, summary identities and known-after-apply hints; existing attribute-specific resolutions show their IDs inline as before."),
            ("--unresolved-guids <file>", "Write the GUIDs that could not be named, with their locations, as JSON."),
            ("--render-target <github|azuredevops|bitbucket>", "Target platform for rendering (default: azuredevops). Use bitbucket for markdown-only output in Bitbucket comments. When azuredevops and --output is used, emits ##vso[task.setvariable variable=tfplan2md_haschanges]true/false."),
            ("--details <auto|open|closed>", "Control resource details display (default: auto)."),
            ("--drift <all|relevant|none>", "Control drift display (default: all)."),
            ("--drift-ignore <rule>", "Ignore drift matching <resource type>.<attribute path>; repeatable, e.g. azuredevops_git_repository.size."),
            ("--drift-ignore-file <file>", "Read drift ignore rules from a JSON file; repeatable."),
            ("--code-analysis-results <pattern>", "SARIF file pattern for static analysis findings (repeatable)."),
            ("--code-analysis-minimum-level <level>", "Minimum severity to display (critical, high, medium, low, informational)."),
            ("--fail-on-static-code-analysis-errors <level>", "Exit with code 10 when findings at or above this level exist."),
            ("--show-unchanged-values", "Include unchanged attribute values, named elements and table items."),
            ("--summary-name-attributes <path1,path2,...>", "Replace the generic resource name candidate order for this run."),
            ("--hide-unchanged-outputs", "Opt in to hide outputs whose Terraform action is no-op."),
            ("--ignore-azure-id-case-changes", "Suppress attribute changes where before/after values differ only in casing (default: on). Use --no-ignore-azure-id-case-changes to disable."),
            ("--hide-metadata", "Hide tfplan2md version/commit/timestamp metadata in the header."),
            ("--show-sensitive", "Show sensitive values unmasked (markdown only; rejected with HTML output)."),
            ("--debug", "Append diagnostic information to the report."),
            ("-h, --help", "Display this help message."),
            ("-v, --version", "Display version information."),
        };

        var htmlViews = new (string Option, string Description)[]
        {
            ("--html-change-map", "Map of all resources at the end of the summary, from 50 resources."),
            ("--html-same-changes", "Groups of 5 or more resources with the same change, and the ones that differ."),
            ("--html-replacement-causes", "The edit that starts a chain of replacements, and what it replaces or changes."),
            ("--html-network-map", "Address space and subnets of a virtual network, drawn to scale."),
            ("--html-traffic-matrix", "What a network security group allows and blocks, before and after the change."),
            ("--html-access-tree", "Who gets access to what through Azure role assignments, including inherited access."),
            ("--html-conditional-access-flow", "Conditional Access policy in four steps: who, to what, when, then."),
            ("--html-lifecycle-timeline", "Days that blobs stay in each storage tier until they are deleted."),
            ("--html-resource-previews", "Preview of the resource behind a name or ID."),
            ("--html-value-explanations", "Explanation of address ranges, durations, schedules, storage replication and App Service plan sizes."),
        };

        var examples = new[]
        {
            "# From stdin",
            "terraform show -json plan.tfplan | tfplan2md",
            string.Empty,
            "# From file",
            "tfplan2md plan.json",
            string.Empty,
            "# With principal mapping",
            "tfplan2md --principal-mapping principals.json plan.json",
            string.Empty,
            "# With code analysis (auto-expand resources with findings)",
            "tfplan2md --code-analysis-results checkov.sarif plan.json",
            string.Empty,
            "# Collapse all resources by default",
            "tfplan2md --details closed plan.json",
            string.Empty,
            "# With custom report title",
            "tfplan2md plan.json --report-title \"Drift Detection - repo\"",
            string.Empty,
            "# GitHub-friendly rendering",
            "tfplan2md plan.json --render-target github",
            string.Empty,
            "# Bitbucket-friendly rendering",
            "tfplan2md plan.json --render-target bitbucket",
            string.Empty,
            "# Markdown comment plus HTML report",
            "tfplan2md plan.json --output plan.md --html-output plan.html",
            string.Empty,
            "# HTML report without the change map",
            "tfplan2md plan.json --format html --output plan.html --no-html-change-map",
            string.Empty,
            "# With output file and built-in summary template",
            "tfplan2md plan.json --output plan.md --template summary"
        };

        var sb = new StringBuilder();
        sb.AppendLine("tfplan2md - Convert Terraform plan JSON to Markdown");
        sb.AppendLine();
        sb.AppendLine("Usage:");
        sb.AppendLine("  tfplan2md [options] [input-file]");
        sb.AppendLine("  terraform show -json plan.tfplan | tfplan2md");
        sb.AppendLine();
        sb.AppendLine("Arguments:");
        sb.AppendLine("  input-file           Path to the Terraform plan JSON file.");
        sb.AppendLine("                       If omitted, reads from stdin.");
        sb.AppendLine();
        sb.AppendLine("Options:");
        AppendOptions(sb, options);

        sb.AppendLine();
        sb.AppendLine("Views of the HTML report (all on by default; --no-html-<name> switches one off):");
        AppendOptions(sb, htmlViews);

        sb.AppendLine();
        sb.AppendLine("Built-in templates:");
        sb.AppendLine("  default  Full report with resource changes (default)");
        sb.AppendLine("  summary  Compact summary with counts and resource type breakdown");
        sb.AppendLine();
        sb.AppendLine("Examples:");
        foreach (var example in examples)
        {
            sb.AppendLine(example);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Appends one line per option, with the descriptions aligned.
    /// </summary>
    /// <param name="text">The help text.</param>
    /// <param name="options">The options.</param>
    private static void AppendOptions(StringBuilder text, (string Option, string Description)[] options)
    {
        foreach (var (option, description) in options)
        {
            text.Append("  ");
            text.Append(option.PadRight(OptionPadding));
            text.AppendLine(description);
        }
    }
}
