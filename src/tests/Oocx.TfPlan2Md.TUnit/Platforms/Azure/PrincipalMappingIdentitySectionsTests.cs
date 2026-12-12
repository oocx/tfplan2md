using System.Linq;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure;

/// <summary>
/// Tests the mapping file sections that identity resolution reads: the new Entra sections, the per-section view and
/// keys that differ only by case.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
/// </summary>
public class PrincipalMappingIdentitySectionsTests
{
    /// <summary>
    /// Verifies that the new identity sections accept both shapes and that PascalCase array properties are matched.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (New mapping sections).
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeNewIdentitySections_AcceptsBothShapes()
    {
        var json = """
        {
          "directoryRoles": { "11111111-1111-4111-8111-111111111111": "Custom Helpdesk" },
          "applications": [ { "Id": "22222222-2222-4222-8222-222222222222", "DisplayName": "Payroll" } ],
          "namedLocations": [ { "id": "33333333-3333-4333-8333-333333333333", "displayName": "Corporate egress" } ]
        }
        """;

        var mappingFile = JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        mappingFile!.DirectoryRoles.Should().ContainKey("11111111-1111-4111-8111-111111111111").WhoseValue.Should().Be("Custom Helpdesk");
        mappingFile.Applications.Should().ContainKey("22222222-2222-4222-8222-222222222222").WhoseValue.Should().Be("Payroll");
        mappingFile.NamedLocations.Should().ContainKey("33333333-3333-4333-8333-333333333333").WhoseValue.Should().Be("Corporate egress");
    }

    /// <summary>
    /// Verifies that a null name in the object-map shape skips the entry instead of dropping the whole file.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeObjectMapWithNullName_SkipsEntry()
    {
        var json = """{ "users": { "user-1": null, "user-2": "Jane Doe" } }""";

        var mappingFile = JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        mappingFile!.Users.Should().ContainSingle().Which.Key.Should().Be("user-2");
    }

    /// <summary>
    /// Verifies that the parser exposes every section separately, keeping cross-section duplicates.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
    /// </summary>
    [Test]
    public void TryParse_NestedFile_ExposesSectionsSeparately()
    {
        var json = """
        {
          "users": { "44444444-4444-4444-8444-444444444444": "Jane Doe" },
          "groups": { "44444444-4444-4444-8444-444444444444": "Platform Team" },
          "namedLocations": { "33333333-3333-4333-8333-333333333333": "Corporate egress" },
          "subscriptions": [ { "id": "sub-1", "displayName": "Production" } ]
        }
        """;

        var result = AzureMappingFileParser.TryParse(json, null);

        result!.Sections.Select(section => section.Name).Should().Equal("users", "groups", "subscriptions", "namedLocations");
        result.Sections[0].Entries["44444444-4444-4444-8444-444444444444"].Should().Be("Jane Doe");
        result.Sections[1].Entries["44444444-4444-4444-8444-444444444444"].Should().Be("Platform Team");
    }

    /// <summary>
    /// Verifies that a file with only a new section is recognized as the nested format.
    /// </summary>
    [Test]
    public void TryParse_OnlyNewSection_IsNestedFormat()
    {
        var json = """{ "applications": { "22222222-2222-4222-8222-222222222222": "Payroll" } }""";

        var result = AzureMappingFileParser.TryParse(json, null);

        result!.Principals.Should().BeEmpty();
        result.Sections.Should().ContainSingle().Which.Name.Should().Be("applications");
    }

    /// <summary>
    /// Verifies that the flat format is exposed as one <c>principals</c> section.
    /// </summary>
    [Test]
    public void TryParse_FlatFile_ExposesPrincipalsSection()
    {
        var json = """{ "44444444-4444-4444-8444-444444444444": "Jane Doe" }""";

        var result = AzureMappingFileParser.TryParse(json, null);

        result!.Sections.Should().ContainSingle().Which.Name.Should().Be("principals");
    }

    /// <summary>
    /// Verifies that IDs differing only by case never stop the run: GUID sections stay case-insensitive and the last
    /// entry wins, in every section and in the flat format.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
    /// </summary>
    [Test]
    [Arguments("users", """{ "users": { "aaaaaaaa-4444-4444-8444-444444444444": "First", "AAAAAAAA-4444-4444-8444-444444444444": "Last" } }""")]
    [Arguments("users", """{ "users": [ { "id": "aaaaaaaa-4444-4444-8444-444444444444", "displayName": "First" }, { "id": "AAAAAAAA-4444-4444-8444-444444444444", "displayName": "Last" } ] }""")]
    [Arguments("applications", """{ "applications": { "AAAAAAAA-4444-4444-8444-444444444444": "First", "aaaaaaaa-4444-4444-8444-444444444444": "Last" } }""")]
    [Arguments("azdoRepositories", """{ "azdoRepositories": { "aaaaaaaa-4444-4444-8444-444444444444": "First", "AAAAAAAA-4444-4444-8444-444444444444": "Last" } }""")]
    [Arguments("subscriptions", """{ "subscriptions": [ { "id": "aaaaaaaa-4444-4444-8444-444444444444", "displayName": "First" }, { "id": "AAAAAAAA-4444-4444-8444-444444444444", "displayName": "Last" } ] }""")]
    [Arguments("principals", """{ "aaaaaaaa-4444-4444-8444-444444444444": "First", "AAAAAAAA-4444-4444-8444-444444444444": "Last" }""")]
    public void TryParse_GuidsDifferingOnlyByCase_LastEntryWins(string section, string json)
    {
        var result = AzureMappingFileParser.TryParse(json, null);

        var entries = result!.Sections.Should().ContainSingle(candidate => candidate.Name == section).Which.Entries;
        entries.Should().ContainSingle();
        entries["aaaaaaaa-4444-4444-8444-444444444444"].Should().Be("Last");
        entries["AAAAAAAA-4444-4444-8444-444444444444"].Should().Be("Last");
    }

    /// <summary>
    /// Verifies that Azure DevOps descriptors, whose base64 part is case-sensitive, stay separate entries when they
    /// differ only by case, while GUIDs in the same sections match in any case.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
    /// </summary>
    [Test]
    [Arguments("azdoUsers")]
    [Arguments("azdoGroups")]
    public void TryParse_AzdoDescriptorsDifferingOnlyByCase_StaySeparate(string section)
    {
        var json = $$"""
        { "{{section}}": { "vssgp.Uy0xLTk": "Platform Team", "vssgp.UY0XLTK": "Security Team", "aaaaaaaa-4444-4444-8444-444444444444": "By GUID" } }
        """;

        var result = AzureMappingFileParser.TryParse(json, null);

        var entries = result!.Sections.Should().ContainSingle().Which.Entries;
        entries["vssgp.Uy0xLTk"].Should().Be("Platform Team");
        entries["vssgp.UY0XLTK"].Should().Be("Security Team");
        entries.ContainsKey("vssgp.uy0xltk").Should().BeFalse();
        entries["AAAAAAAA-4444-4444-8444-444444444444"].Should().Be("By GUID");
    }
}
