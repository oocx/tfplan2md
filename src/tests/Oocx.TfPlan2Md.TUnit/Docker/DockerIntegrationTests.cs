using Oocx.TfPlan2Md.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.Docker;

/// <summary>
/// Integration tests that verify the Docker image works correctly.
/// Requires Docker to be running. Tests are skipped if Docker is unavailable.
/// </summary>
/// <remarks>
/// These tests assume the Docker image has been pre-built using
/// scripts/prepare-test-image.sh. If the image doesn't exist, the fixture
/// will attempt to build it automatically. The timeout is set to 5 minutes
/// to allow for image build time if needed.
/// </remarks>
[NotInParallel("Docker")]
[Timeout(300_000)] // 5 minutes - allows time for Docker image build if not pre-built
[Category("Docker")]
public class DockerIntegrationTests
{
    private readonly DockerFixture _fixture = DockerFixture.Instance;
    private const string TestDataPath = "TestData/azurerm-azuredevops-plan.json";

    private async Task<bool> SkipIfDockerNotAvailableAsync()
    {
        await DockerFixture.EnsureInitializedAsync();
        return !_fixture.IsDockerAvailable || !_fixture.ImageBuilt;
    }

    [Test]
    public async Task Docker_WithFileInput_ProducesMarkdownOutput(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var (exitCode, stdout, stderr) = await _fixture.RunContainerAsync(TestDataPath, cancellationToken: cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(stderr).IsEmpty();
        await Assert.That(stdout).Contains("# Terraform Plan");
        await Assert.That(stdout).Contains("azurerm_resource_group <b><code>main</code></b>");
    }

    [Test]
    public async Task Docker_WithStdinInput_ProducesMarkdownOutput(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var json = await File.ReadAllTextAsync(TestDataPath, cancellationToken);
        var (exitCode, stdout, stderr) = await _fixture.RunContainerWithStdinAsync(json, cancellationToken: cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(stderr).IsEmpty();
        await Assert.That(stdout).Contains("# Terraform Plan");
        await Assert.That(stdout).Contains("azurerm_resource_group <b><code>main</code></b>");
    }

    [Test]
    public async Task Docker_WithHelpFlag_DisplaysHelp(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var (exitCode, stdout, stderr) = await _fixture.RunContainerWithStdinAsync("", ["--help"], cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(stderr).IsEmpty();
        await Assert.That(stdout).Contains("tfplan2md");
        await Assert.That(stdout).Contains("--help");
    }

    [Test]
    public async Task Docker_WithVersionFlag_DisplaysVersion(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var (exitCode, stdout, stderr) = await _fixture.RunContainerWithStdinAsync("", ["--version"], cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(stderr).IsEmpty();
        await Assert.That(stdout).Contains("tfplan2md");
    }

    [Test]
    public async Task Docker_WithInvalidInput_ReturnsNonZeroExitCode(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var (exitCode, _, stderr) = await _fixture.RunContainerWithStdinAsync("{ invalid json }", cancellationToken: cancellationToken);

        await Assert.That(exitCode).IsNotEqualTo(0);
        await Assert.That(stderr).Contains("Error");
    }

    [Test]
    public async Task Docker_ParsesAllResourceChanges(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        var (exitCode, stdout, stderr) = await _fixture.RunContainerAsync(TestDataPath, cancellationToken: cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(stderr).IsEmpty();
        // Verify expected resources from the test data are in the output (type <b><code>name</code></b> format)
        await Assert.That(stdout).Contains("azurerm_resource_group <b><code>main</code></b>");
        await Assert.That(stdout).Contains("azurerm_key_vault <b><code>main</code></b>");
        await Assert.That(stdout).Contains("azurerm_virtual_network <b><code>old</code></b>");
        await Assert.That(stdout).Contains("azuredevops_project <b><code>main</code></b>");
        await Assert.That(stdout).Contains("azuredevops_git_repository <b><code>main</code></b>");
    }

    /// <summary>
    /// Regression test for #715: the musl NativeAOT binary computed its stack guard from
    /// the main thread's mapped stack, so <c>JsonElement.DeepEquals</c> failed on about 80%
    /// of runs of a tiny build definition update. Repeating the run makes a false pass
    /// very unlikely (about 1e-7 at that failure rate).
    /// </summary>
    [Test]
    public async Task Docker_BuildDefinitionUpdate_RendersOnEveryRun(CancellationToken cancellationToken)
    {
        if (await SkipIfDockerNotAvailableAsync())
        {
            // Skip if Docker not available
            return;
        }

        for (var run = 0; run < 10; run++)
        {
            var (exitCode, stdout, stderr) = await _fixture.RunContainerAsync(
                "TestData/azuredevops-build-definition-update-plan.json",
                cancellationToken: cancellationToken);

            await Assert.That(stderr).DoesNotContain("InsufficientExecutionStack");
            await Assert.That(exitCode).IsEqualTo(0);
            await Assert.That(stdout).Contains("azuredevops_build_definition <b><code>example</code></b>");
        }
    }
}
