using System.Text;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.Diagnostics;

/// <summary>
/// Pins the markdown text of the common solutions to the text the debug section wrote before the solutions became shared
/// with the HTML report (feature 171): the markdown output must not change.
/// </summary>
internal sealed class PrincipalMappingSolutionsMarkdownTests
{
    [Test]
    [Arguments(PrincipalLoadError.FileNotFound, "\n**Common Solutions:**\n1. Verify the file path is correct\n2. If using Docker, ensure the file is mounted:\n   ```bash\n   docker run -v $(pwd):/data oocx/tfplan2md \\\n     --principal-mapping /data/principals.json \\\n     /data/plan.json\n   ```\n3. Check the file exists on your host system\n")]
    [Arguments(PrincipalLoadError.DirectoryNotFound, "\n**Common Solutions:**\n1. Verify the directory path exists\n2. If using Docker, the directory must be mounted:\n   ```bash\n   docker run -v /host/path:/data oocx/tfplan2md \\\n     --principal-mapping /data/principals.json \\\n     /data/plan.json\n   ```\n3. Check directory permissions and accessibility\n")]
    [Arguments(PrincipalLoadError.JsonParseError, "\n**Common Solutions:**\n1. Validate JSON syntax using `jq` or an online validator\n2. Check for trailing commas (not allowed in JSON)\n3. Ensure all strings are properly quoted\n\n**Expected Format:**\n```json\n{\n  \"00000000-0000-0000-0000-000000000001\": \"Jane Doe (User)\",\n  \"11111111-1111-1111-1111-111111111111\": \"DevOps Team (Group)\"\n}\n```\n")]
    [Arguments(PrincipalLoadError.AccessDenied, "\n**Common Solutions:**\n1. Check file permissions: `ls -l <file>`\n2. Ensure the file is readable: `chmod +r <file>`\n3. If using Docker, check container user permissions\n")]
    [Arguments(PrincipalLoadError.EmptyFile, "\n**Common Solutions:**\n1. Verify the file contains principal mappings\n2. Use Azure CLI to generate principal mappings:\n   ```bash\n   az ad user list --query \"[].{id:id, name:displayName}\" -o json\n   ```\n")]
    [Arguments(PrincipalLoadError.UnknownError, "\n**Common Solutions:**\n1. Check the error details above\n2. Verify file accessibility and format\n3. Check system logs for additional information\n")]
    public void Append_WritesTheSameTextAsBefore(PrincipalLoadError error, string expected)
    {
        var text = new StringBuilder();

        PrincipalMappingSolutionsMarkdown.Append(text, error);

        text.ToString().Should().Be(expected.Replace("\n", System.Environment.NewLine, System.StringComparison.Ordinal));
    }
}
