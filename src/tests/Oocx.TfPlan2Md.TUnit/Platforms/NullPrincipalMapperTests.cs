using System.Collections.Generic;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using TUnit.Assertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Azure;

/// <summary>
/// Verifies null principal mapping behavior and serialization context support.
/// Related feature: docs/features/024-azure-principal-mapping/specification.md.
/// </summary>
public class NullPrincipalMapperTests
{
    /// <summary>
    /// Ensures the null mapper returns principal identifiers unchanged and never resolves names.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Null_mapper_passthroughs_and_returns_null()
    {
        var mapper = new NullPrincipalMapper();
        const string principalId = "12345678-1234-1234-1234-123456789abc";

        await Assert.That(mapper.GetPrincipalName(principalId)).IsEqualTo(principalId);
        await Assert.That(mapper.GetPrincipalName(principalId, "User", "/subscriptions/sub/resourceGroups/rg")).IsEqualTo(principalId);
        await Assert.That(mapper.GetName(principalId)).IsNull();
        await Assert.That(mapper.GetName(principalId, "Group", "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Resources/resourceGroups/rg"))
            .IsNull();
    }

    /// <summary>
    /// Validates that the embedded tables' reader reads a role definition dictionary.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Azure_role_definition_json_is_read_into_dictionary()
    {
        var definitions = JsonBindingReader.ReadDocument("""{"reader":"Reader"}"""u8, static (ref reader) => reader.ReadTextMap());

        await Assert.That(definitions).IsNotNull();
        await Assert.That(definitions).ContainsKey("reader");
        await Assert.That(definitions?["reader"]).IsEqualTo("Reader");
    }

    /// <summary>
    /// Ensures the principal info record preserves all provided fields.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Principal_info_exposes_provided_values()
    {
        var info = new PrincipalInfo("Alice", "id-123", "User", "User: Alice (id-123)");

        await Assert.That(info.Name).IsEqualTo("Alice");
        await Assert.That(info.Id).IsEqualTo("id-123");
        await Assert.That(info.Type).IsEqualTo("User");
        await Assert.That(info.FullName).IsEqualTo("User: Alice (id-123)");
    }
}
