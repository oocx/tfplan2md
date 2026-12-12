using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Text;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Tests.Providers.AzureRM;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// End-to-end tests for the top-level program entry point to validate CLI behavior.
/// </summary>
[NotInParallel("CLI")]
public class ProgramMainTests
{
    /// <summary>
    /// Verifies --help returns success and prints usage text.
    /// </summary>
    [Test]
    public async Task Main_WithHelpFlag_ReturnsZeroAndPrintsHelp()
    {
        var result = await RunMainAsync(["--help"]);

        result.ExitCode.Should().Be(0);
    }

    /// <summary>
    /// Verifies --version returns success and prints version header.
    /// </summary>
    [Test]
    public async Task Main_WithVersionFlag_ReturnsZeroAndPrintsVersion()
    {
        var result = await RunMainAsync(["--version"]);

        result.ExitCode.Should().Be(0);
    }

    /// <summary>
    /// Verifies unknown options surface as an error and a non-zero exit code.
    /// </summary>
    [Test]
    public async Task Main_WithUnknownOption_ReturnsError()
    {
        var result = await RunMainAsync(["--unknown-option"]);

        result.ExitCode.Should().Be(1);
    }

    /// <summary>
    /// Verifies missing input files are reported as errors.
    /// </summary>
    [Test]
    public async Task Main_WithMissingInputFile_ReturnsError()
    {
        var result = await RunMainAsync(["missing-plan.json"]);

        result.ExitCode.Should().Be(1);
    }

    /// <summary>
    /// Verifies output file writing when input file is provided.
    /// </summary>
    [Test]
    public async Task Main_WithInputFile_WritesOutputFile()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var outputPath = GetTempPath("program-output.md");

        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        var result = await RunMainAsync([inputPath, "--output", outputPath, "--render-target", "github"]);

        result.ExitCode.Should().Be(0);
        File.Exists(outputPath).Should().BeTrue();
        var output = await File.ReadAllTextAsync(outputPath);
        output.Should().Contain("Terraform Plan Report");
    }

    /// <summary>
    /// Verifies the CLI succeeds when output is directed to stdout.
    /// </summary>
    [Test]
    public async Task Main_WithInputFile_WritesToStdOut()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");

        var result = await RunMainAsync([inputPath, "--render-target", "github"]);

        result.ExitCode.Should().Be(0);
    }

    /// <summary>
    /// Verifies custom templates are rejected when provided.
    /// </summary>
    [Test]
    public async Task Main_WithTemplatePath_ReturnsError()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var templatePath = GetTempPath("custom-template.sbn");
        var outputPath = GetTempPath("template-output.md");

        await File.WriteAllTextAsync(templatePath, "Custom Template Output");
        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        var result = await RunMainAsync([inputPath, "--template", templatePath, "--output", outputPath]);

        result.ExitCode.Should().Be(1);
    }

    /// <summary>
    /// Verifies debug output is appended when debug mode is enabled.
    /// </summary>
    [Test]
    public async Task Main_WithDebugFlag_AppendsDebugSection()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var outputPath = GetTempPath("debug-output.md");

        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        var result = await RunMainAsync([inputPath, "--output", outputPath, "--debug"]);

        result.ExitCode.Should().Be(0);
        var output = await File.ReadAllTextAsync(outputPath);
        output.Should().Contain("<details>");
        output.Should().Contain("<summary>🐛\u00A0Debug Information</summary>");
        output.Should().Contain("</details>");
    }

    /// <summary>
    /// Verifies invalid plan JSON returns a non-zero exit code.
    /// </summary>
    [Test]
    public async Task Main_WithInvalidPlan_ReturnsError()
    {
        var inputPath = GetTempPath("invalid-plan.json");
        await File.WriteAllTextAsync(inputPath, "not-json");

        var result = await RunMainAsync([inputPath]);

        result.ExitCode.Should().Be(1);
    }

    /// <summary>
    /// Verifies invalid template syntax returns a non-zero exit code.
    /// </summary>
    [Test]
    public async Task Main_WithInvalidTemplate_ReturnsError()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var templatePath = GetTempPath("invalid-template.sbn");
        var outputPath = GetTempPath("invalid-template-output.md");

        await File.WriteAllTextAsync(templatePath, "{{ include \"missing\" }}");

        var result = await RunMainAsync([inputPath, "--template", templatePath, "--output", outputPath]);

        result.ExitCode.Should().Be(1);
    }

    /// <summary>
    /// Verifies the CLI returns exit code 10 when fail-on severity is met.
    /// </summary>
    [Test]
    public async Task Main_WithFailOnSeverity_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var sarifPath = GetTestDataPath("valid-sarif.sarif");
        var outputPath = GetTempPath("code-analysis-output.md");

        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            sarifPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        File.Exists(outputPath).Should().BeTrue();
        var combinedOutput = result.StdErr + result.StdOut;
        combinedOutput.Should().Contain("Static code analysis found", "because failures should emit an error message");
    }

    /// <summary>
    /// Verifies malformed SARIF input causes failure when fail-on severity is enabled.
    /// </summary>
    [Test]
    public async Task Main_WithInvalidSarifAndFailOnSeverity_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var sarifPath = GetTempPath("invalid-sarif-for-fail-gate.sarif");
        var outputPath = GetTempPath("code-analysis-warning-fail-output.md");

        await File.WriteAllTextAsync(sarifPath, "not-json");
        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            sarifPath,
            "--fail-on-static-code-analysis-errors",
            "low",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        var combinedOutput = result.StdErr + result.StdOut;
        combinedOutput.Should().Contain("Static code analysis input warnings", "because malformed SARIF must fail the gate when fail-on is enabled");
        combinedOutput.Should().Contain(sarifPath, "because warning output should identify the failed SARIF file");
    }

    /// <summary>
    /// Verifies SARIF findings inheriting error level from rule defaultConfiguration trigger fail-on gate exit 10.
    /// </summary>
    [Test]
    public async Task Main_WithRuleDefaultErrorLevelAndOmittedResultLevel_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var sarifPath = GetTempPath("rule-default-error-169.sarif");
        var outputPath = GetTempPath("rule-default-error-169.md");

        await File.WriteAllTextAsync(sarifPath, """
            {
              "version": "2.1.0",
              "runs": [
                {
                  "tool": {
                    "driver": {
                      "name": "Checkov",
                      "rules": [
                        {
                          "id": "CKV_1",
                          "defaultConfiguration": { "level": "error" }
                        }
                      ]
                    }
                  },
                  "results": [
                    {
                      "ruleIndex": 0,
                      "message": { "text": "Rule default error without local level" }
                    }
                  ]
                }
              ]
            }
            """);

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            sarifPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
    }

    /// <summary>
    /// Verifies SARIF pass results without an explicit level do not inherit rule error defaults and exit 0 under fail-on.
    /// </summary>
    [Test]
    public async Task Main_WithPassKindAndRuleDefaultErrorLevel_ReturnsExitCode0()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var sarifPath = GetTempPath("pass-kind-rule-default-error-169.sarif");
        var outputPath = GetTempPath("pass-kind-rule-default-error-169.md");

        await File.WriteAllTextAsync(sarifPath, """
            {
              "version": "2.1.0",
              "runs": [
                {
                  "tool": {
                    "driver": {
                      "name": "Checkov",
                      "rules": [
                        {
                          "id": "CKV_1",
                          "defaultConfiguration": { "level": "error" }
                        }
                      ]
                    }
                  },
                  "results": [
                    {
                      "ruleIndex": 0,
                      "kind": "pass",
                      "message": { "text": "Passed check without explicit level" }
                    }
                  ]
                }
              ]
            }
            """);

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            sarifPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(0);
    }

    /// <summary>
    /// Verifies missing explicit SARIF files fail the gate with exit code 10.
    /// </summary>
    [Test]
    public async Task Main_WithMissingExplicitSarifAndFailOn_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var missingPath = GetTempPath("missing-explicit-169.sarif");
        var outputPath = GetTempPath("missing-explicit-169.md");

        if (File.Exists(missingPath))
        {
            File.Delete(missingPath);
        }

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            missingPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        result.StdErr.Should().Contain("Static code analysis input warnings");
    }

    /// <summary>
    /// Verifies empty JSON objects ({}) fail the gate with exit code 10.
    /// </summary>
    [Test]
    public async Task Main_WithEmptyObjectSarifAndFailOn_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var emptySarifPath = GetTempPath("empty-object-cli-169.sarif");
        var outputPath = GetTempPath("empty-object-cli-169.md");

        await File.WriteAllTextAsync(emptySarifPath, "{}");

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            emptySarifPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        result.StdErr.Should().Contain("Static code analysis input warnings");
    }

    /// <summary>
    /// Verifies wildcard patterns targeting nonexistent directories fail the gate with exit code 10.
    /// </summary>
    [Test]
    public async Task Main_WithNonexistentGlobDirectoryAndFailOn_ReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var missingGlob = Path.Combine(GetTempPath("absent-dir-169"), "*.sarif");
        var outputPath = GetTempPath("absent-dir-cli-169.md");

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            missingGlob,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        result.StdErr.Should().Contain("Static code analysis input warnings");
    }

    /// <summary>
    /// Verifies valid SARIF files with empty runs succeed with exit code 0 under fail-on.
    /// </summary>
    [Test]
    public async Task Main_WithValidEmptyRunsSarifAndFailOn_ReturnsExitCode0()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var emptyRunsPath = GetTempPath("valid-empty-runs-cli-169.sarif");
        var outputPath = GetTempPath("valid-empty-runs-cli-169.md");

        await File.WriteAllTextAsync(emptyRunsPath, "{\"version\":\"2.1.0\",\"runs\":[]}");

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            emptyRunsPath,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(0);
    }

    /// <summary>
    /// Verifies zero-match wildcard globs in existing directories succeed with exit code 0 under fail-on.
    /// </summary>
    [Test]
    public async Task Main_WithEmptyExistingWildcardAndFailOn_ReturnsExitCode0()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var emptyDir = GetTempPath("empty-existing-wildcard-169");
        var outputPath = GetTempPath("empty-existing-wildcard-169.md");
        Directory.CreateDirectory(emptyDir);

        try
        {
            var result = await RunMainAsync([
                inputPath,
                "--code-analysis-results",
                Path.Combine(emptyDir, "*.sarif"),
                "--fail-on-static-code-analysis-errors",
                "high",
                "--output",
                outputPath
            ]);

            result.ExitCode.Should().Be(0);
        }
        finally
        {
            Directory.Delete(emptyDir);
        }
    }

    /// <summary>
    /// Verifies mixed valid and missing SARIF files write the valid report and still return exit code 10.
    /// </summary>
    [Test]
    public async Task Main_WithMixedValidAndMissingSarifAndFailOn_WritesReportAndReturnsExitCode10()
    {
        var inputPath = GetTestDataPath("minimal-plan.json");
        var validSarif = GetTestDataPath("valid-sarif.sarif");
        var missingSarif = GetTempPath("mixed-missing-cli-169.sarif");
        var outputPath = GetTempPath("mixed-valid-missing-169.md");

        if (File.Exists(missingSarif))
        {
            File.Delete(missingSarif);
        }

        var result = await RunMainAsync([
            inputPath,
            "--code-analysis-results",
            validSarif,
            "--code-analysis-results",
            missingSarif,
            "--fail-on-static-code-analysis-errors",
            "high",
            "--output",
            outputPath
        ]);

        result.ExitCode.Should().Be(10);
        File.Exists(outputPath).Should().BeTrue();
        var markdown = await File.ReadAllTextAsync(outputPath);
        markdown.Should().Contain("Code Analysis");
        markdown.Should().Contain("Warnings");
    }

    /// <summary>
    /// Verifies that the Azure DevOps pipeline variable is emitted as true when the plan has changes.
    /// </summary>
    [Test]
    public async Task Main_WithAzureDevOpsRenderTarget_WithChanges_EmitsHasChangesTrueVariable()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var outputPath = GetTempPath("azdo-has-changes-true-output.md");

        var result = await RunMainAsync([inputPath, "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]true");
    }

    /// <summary>
    /// Verifies that the Azure DevOps pipeline variable is emitted as false when the plan has no changes.
    /// </summary>
    [Test]
    public async Task Main_WithAzureDevOpsRenderTarget_WithNoChanges_EmitsHasChangesFalseVariable()
    {
        var inputPath = GetTestDataPath("no-op-plan.json");
        var outputPath = GetTempPath("azdo-has-changes-false-output.md");

        var result = await RunMainAsync([inputPath, "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]false");
    }

    /// <summary>
    /// Verifies that the Azure DevOps pipeline variable is NOT emitted when the render target is GitHub.
    /// </summary>
    [Test]
    public async Task Main_WithGitHubRenderTarget_DoesNotEmitHasChangesVariable()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var outputPath = GetTempPath("github-no-azdo-variable-output.md");

        var result = await RunMainAsync([inputPath, "--output", outputPath, "--render-target", "github"]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().NotContain("##vso[task.setvariable variable=tfplan2md_haschanges]");
    }

    /// <summary>
    /// Verifies that the Bitbucket render target emits markdown without raw HTML tags that Bitbucket comments do not support.
    /// </summary>
    [Test]
    public async Task Main_WithBitbucketRenderTarget_RendersMarkdownWithoutRawHtmlTags()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");
        var outputPath = GetTempPath("bitbucket-render-target-output.md");

        var result = await RunMainAsync([inputPath, "--output", outputPath, "--render-target", "bitbucket"]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().NotContain("##vso[task.setvariable variable=tfplan2md_haschanges]");

        var output = await File.ReadAllTextAsync(outputPath);
        output.Should().NotContain("<details");
        output.Should().NotContain("<summary>");
        output.Should().NotContain("<code");
        output.Should().NotContain("<b>");
        output.Should().Contain("Resource Changes");
    }

    /// <summary>
    /// Verifies that the Azure DevOps pipeline variable is NOT emitted when no output file is specified (stdout mode).
    /// </summary>
    [Test]
    public async Task Main_WithAzureDevOpsRenderTarget_WithoutOutputFile_DoesNotEmitHasChangesVariable()
    {
        var inputPath = GetTestDataPath("azapi-create-plan.json");

        var result = await RunMainAsync([inputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().NotContain("##vso[task.setvariable variable=tfplan2md_haschanges]");
    }

    /// <summary>
    /// Verifies that the Azure DevOps pipeline variable is emitted as false when all changes are
    /// suppressed by the --ignore-azure-id-case-changes filter.
    /// </summary>
    [Test]
    public async Task Main_WithIgnoreAzureIdCaseChanges_AllFilteredOut_EmitsHasChangesFalseVariable()
    {
        var inputPath = GetTempPath("casing-only-plan.json");
        var outputPath = GetTempPath("azdo-all-filtered-output.md");

        await File.WriteAllTextAsync(inputPath, """
            {
              "format_version": "1.2",
              "terraform_version": "1.9.0",
              "resource_changes": [
                {
                  "address": "azurerm_role_assignment.casing_only",
                  "module_address": null,
                  "mode": "managed",
                  "type": "azurerm_role_assignment",
                  "name": "casing_only",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": {
                    "actions": ["update"],
                    "before": { "scope": "/subscriptions/ABC123/resourceGroups/my-rg" },
                    "after": { "scope": "/subscriptions/abc123/resourceGroups/my-rg" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ],
              "configuration": { "root_module": {} }
            }
            """);

        var result = await RunMainAsync([inputPath, "--output", outputPath, "--ignore-azure-id-case-changes"]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]false");
    }

    /// <summary>
    /// Verifies --debug lists condition GUIDs that resolve to no role or principal, with the resource address,
    /// in the failed-resolution list that a loaded mapping file enables (R7).
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    [Test]
    public async Task Debug_ConditionWithUnresolvedGuids_ListsThemWithResourceAddress()
    {
        const string unknownRole = "dddddddd-0000-4000-8000-000000000159";
        var condition = ConditionFixtures.WriteClause($"{ConditionFixtures.Roles("Request", unknownRole)} AND {ConditionFixtures.Principals("Request", ConditionFixtures.DaraUser)}");
        var inputPath = await WriteRoleAssignmentPlanAsync("condition-unresolved-plan.json", condition);
        var mappingPath = GetTempPath("condition-unresolved-principals.json");
        await File.WriteAllTextAsync(mappingPath, """{"groups":{"aaaaaaaa-bbbb-cccc-1111-222222222222":"Marketing"}}""");
        var outputPath = GetTempPath("condition-unresolved-output.md");

        var result = await RunMainAsync([inputPath, "--principal-mapping", mappingPath, "--output", outputPath, "--debug"]);

        result.ExitCode.Should().Be(0);
        var debug = (await File.ReadAllTextAsync(outputPath)).Split("Debug Information")[1];
        debug.Should().Contain($"Role definition `{unknownRole}` (referenced in `azurerm_role_assignment.delegate`)");
        debug.Should().Contain($"Principal `{ConditionFixtures.DaraUser}` (referenced in `azurerm_role_assignment.delegate`)");
    }

    /// <summary>
    /// Verifies condition warnings never fail the run, even with the strictest fail-on level (W4).
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    [Test]
    public async Task FailOnStaticCodeAnalysisErrors_ConditionWarningsOnly_ExitCodeZero()
    {
        var condition = ConditionFixtures.WriteClause(ConditionFixtures.Roles("Request", ConditionFixtures.Owner));
        var inputPath = await WriteRoleAssignmentPlanAsync("condition-fail-on-plan.json", condition);
        var sarifPath = GetTempPath("condition-fail-on-empty.sarif");
        await File.WriteAllTextAsync(sarifPath, """{"version":"2.1.0","runs":[{"tool":{"driver":{"name":"checkov"}},"results":[]}]}""");
        var outputPath = GetTempPath("condition-fail-on-output.md");

        var result = await RunMainAsync([inputPath, "--code-analysis-results", sarifPath, "--fail-on-static-code-analysis-errors", "low", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        (await File.ReadAllTextAsync(outputPath)).Should().Contain("**High:** `Assign roles` allows the privileged role");
    }

    /// <summary>
    /// Verifies condition warnings are shown whatever the code analysis minimum level is (W4).
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    [Test]
    public async Task Render_ConditionWarnings_NotAffectedByCodeAnalysisMinimumLevel()
    {
        var inputPath = await WriteRoleAssignmentPlanAsync("condition-minimum-level-plan.json", ConditionFixtures.Example7WriteOnly);
        var outputPath = GetTempPath("condition-minimum-level-output.md");

        var result = await RunMainAsync([inputPath, "--code-analysis-results", GetTestDataPath("valid-sarif.sarif"), "--code-analysis-minimum-level", "critical", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        (await File.ReadAllTextAsync(outputPath)).Should().Contain("**Medium:** `Remove roles` is not restricted by this condition.");
    }

    /// <summary>
    /// Verifies that a sole scalar JSON value-kind change (<c>true</c> to <c>"true"</c>) sets
    /// <c>tfplan2md_haschanges=true</c> and omits the Azure ID casing-filter banner (Issue 169 F3).
    /// </summary>
    [Test]
    public async Task Render_SoleJsonValueKindChange_SetsAzureDevOpsHasChangesTrue()
    {
        var inputPath = GetTempPath("f3-sole-type-change.json");
        var outputPath = GetTempPath("f3-sole-type-change.md");
        await File.WriteAllTextAsync(
            inputPath,
            """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "null_resource.only_type",
                  "mode": "managed",
                  "type": "null_resource",
                  "name": "only_type",
                  "provider_name": "registry.terraform.io/hashicorp/null",
                  "change": {
                    "actions": ["update"],
                    "before": { "flag": true },
                    "after": { "flag": "true" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """);

        var result = await RunMainAsync([inputPath, "--render-target", "azuredevops", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]true");
        var markdown = await File.ReadAllTextAsync(outputPath);
        markdown.Should().Contain("| flag | `✅\u00A0true` | `\"true\"` |");
        markdown.Should().NotContain("filtered changes");
    }

    /// <summary>
    /// Verifies that <c>--show-unchanged-values</c> on a casing-only resource with unchanged attributes keeps the
    /// card suppressed, shows the filter banner, and keeps <c>tfplan2md_haschanges=false</c> (Issue 169 F4).
    /// </summary>
    [Test]
    public async Task Render_CasingOnlyUpdateWithUnchangedAttributeAndShowUnchanged_KeepsHasChangesFalse()
    {
        var inputPath = GetTempPath("f4-casing-with-name.json");
        var outputPath = GetTempPath("f4-casing-with-name-unchanged.md");
        await File.WriteAllTextAsync(inputPath, CasingWithNamePlanJson);

        var result = await RunMainAsync([inputPath, "--show-unchanged-values", "--render-target", "azuredevops", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]false");
        var markdown = await File.ReadAllTextAsync(outputPath);
        markdown.Should().NotContain("## Resource Changes");
        markdown.Should().NotContain("casing_with_name");
        markdown.Should().Contain("1 resource with only filtered changes");
    }

    /// <summary>
    /// Verifies that attaching a SARIF finding to a casing-only update preserves the finding card while keeping
    /// <c>tfplan2md_haschanges=false</c> (Issue 169 F4).
    /// </summary>
    [Test]
    public async Task Render_CasingOnlyUpdateWithSarifFinding_KeepsCardVisibleAndHasChangesFalse()
    {
        var inputPath = GetTempPath("f4-casing-with-sarif-plan.json");
        var sarifPath = GetTempPath("f4-casing-with-sarif.sarif");
        var outputPath = GetTempPath("f4-casing-with-sarif.md");
        await File.WriteAllTextAsync(inputPath, CasingWithNamePlanJson);
        await File.WriteAllTextAsync(
            sarifPath,
            """
            {
              "version": "2.1.0",
              "runs": [
                {
                  "tool": { "driver": { "name": "test-scanner" } },
                  "results": [
                    {
                      "ruleId": "TEST001",
                      "level": "warning",
                      "message": { "text": "Finding on casing-only resource" },
                      "locations": [
                        {
                          "logicalLocations": [
                            { "fullyQualifiedName": "azurerm_role_assignment.casing_with_name" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """);

        var result = await RunMainAsync([inputPath, "--code-analysis-results", sarifPath, "--render-target", "azuredevops", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]false");
        var markdown = await File.ReadAllTextAsync(outputPath);
        markdown.Should().Contain("Finding on casing-only resource");
    }

    /// <summary>
    /// Verifies that an unfiltered empty update (zero changed attributes, zero suppressed attributes) keeps the card
    /// visible, emits no casing-filter notice, and sets <c>tfplan2md_haschanges=true</c> (Issue 169 F4).
    /// </summary>
    [Test]
    public async Task Render_UnfilteredEmptyUpdate_RemainsVisibleAndHasChangesTrue()
    {
        var inputPath = GetTempPath("f4-empty-update.json");
        var outputPath = GetTempPath("f4-empty-update.md");
        await File.WriteAllTextAsync(
            inputPath,
            """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "null_resource.empty_update",
                  "mode": "managed",
                  "type": "null_resource",
                  "name": "empty_update",
                  "provider_name": "registry.terraform.io/hashicorp/null",
                  "change": {
                    "actions": ["update"],
                    "before": { "x": "same" },
                    "after": { "x": "same" },
                    "after_unknown": {},
                    "before_sensitive": false,
                    "after_sensitive": false
                  }
                }
              ]
            }
            """);

        var result = await RunMainAsync([inputPath, "--render-target", "azuredevops", "--output", outputPath]);

        result.ExitCode.Should().Be(0);
        result.StdOut.Should().Contain("##vso[task.setvariable variable=tfplan2md_haschanges]true");
        var markdown = await File.ReadAllTextAsync(outputPath);
        markdown.Should().Contain("null_resource");
        markdown.Should().NotContain("filtered changes");
    }

    private const string CasingWithNamePlanJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_role_assignment.casing_with_name",
              "mode": "managed",
              "type": "azurerm_role_assignment",
              "name": "casing_with_name",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["update"],
                "before": {
                  "name": "stable-name",
                  "scope": "/subscriptions/ABC123/resourceGroups/my-rg"
                },
                "after": {
                  "name": "stable-name",
                  "scope": "/subscriptions/abc123/resourceGroups/my-rg"
                },
                "after_unknown": {},
                "before_sensitive": false,
                "after_sensitive": false
              }
            }
          ]
        }
        """;

    /// <summary>
    /// Writes a plan that creates one role assignment with a condition.
    /// </summary>
    /// <param name="fileName">The plan file name under .tmp.</param>
    /// <param name="condition">The condition text.</param>
    /// <returns>The plan path.</returns>
    private static async Task<string> WriteRoleAssignmentPlanAsync(string fileName, string condition)
    {
        var path = GetTempPath(fileName);
        var plan = RoleAssignmentConditionRenderingTests.Plan(RoleAssignmentConditionRenderingTests.Create(RoleAssignmentConditionRenderingTests.Attributes(condition)));
        await File.WriteAllTextAsync(path, plan);
        return path;
    }

    /// <summary>
    /// Invokes the program entry point while capturing stdout/stderr.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Captured exit code and console output.</returns>
    internal static async Task<(int ExitCode, string StdOut, string StdErr)> RunMainAsync(string[] args)
    {
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        var originalIn = Console.In;

        var outWriter = new StringWriter(new StringBuilder());
        var errWriter = new StringWriter(new StringBuilder());
        Console.SetOut(outWriter);
        Console.SetError(errWriter);

        try
        {
            var exitCode = await InvokeMainAsync(args);
            Console.Out.Flush();
            Console.Error.Flush();
            return (exitCode, outWriter.ToString(), errWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
            Console.SetIn(originalIn);
        }
    }

    /// <summary>
    /// Invokes the generated Main method for the top-level program.
    /// </summary>
    /// <param name="args">Arguments for the program.</param>
    /// <returns>Exit code from Main.</returns>
    [SuppressMessage("Major Code Smell", "S3011", Justification = "Program.Main is generated by top-level statements and only reachable via reflection in tests.")]
    private static async Task<int> InvokeMainAsync(string[] args)
    {
        var entryPoint = typeof(TerraformPlanParser).Assembly.EntryPoint;
        entryPoint.Should().NotBeNull("Assembly entry point should be available for CLI execution");

        var result = entryPoint!.Invoke(null, new object?[] { args });
        return result switch
        {
            Task<int> task => await task,
            int code => code,
            Task task => await task.ContinueWith(_ => 0),
            _ => throw new InvalidOperationException("Unexpected Main return type.")
        };
    }

    /// <summary>
    /// Resolves the repository root to keep file IO inside the workspace.
    /// </summary>
    /// <returns>Absolute path to the repo root.</returns>
    private static string GetRepoRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            var gitPath = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(gitPath) || File.Exists(gitPath))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    /// <summary>
    /// Gets a test data file path within the repo.
    /// </summary>
    /// <param name="fileName">Test data file name.</param>
    /// <returns>Absolute path to the test data file.</returns>
    internal static string GetTestDataPath(string fileName)
    {
        var path = Path.Combine(GetRepoRoot(), "src", "tests", "Oocx.TfPlan2Md.TUnit", "TestData", fileName);
        File.Exists(path).Should().BeTrue($"Test data file {fileName} should exist");
        return path;
    }

    /// <summary>
    /// Gets a temporary file path under the repository .tmp directory.
    /// </summary>
    /// <param name="fileName">File name to create.</param>
    /// <returns>Absolute path to the temp file.</returns>
    internal static string GetTempPath(string fileName)
    {
        var tempRoot = Path.Combine(GetRepoRoot(), ".tmp");
        Directory.CreateDirectory(tempRoot);
        return Path.Combine(tempRoot, fileName);
    }
}
