using System.Linq;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure;

/// <summary>
/// Tests for PrincipalMappingFile deserialization including Azure DevOps entity mappings.
/// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
/// </summary>
public class PrincipalMappingFileTests
{
    /// <summary>
    /// TC-01: Verifies that the PrincipalMappingFile class correctly deserializes the azdoUsers JSON section.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeAzdoUsers_PopulatesProperty()
    {
        var json = """
        {
          "azdoUsers": {
            "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith",
            "7f8e9d0c-1b2a-3c4d-5e6f-7a8b9c0d1e2f": "Alice Johnson"
          }
        }
        """;

        var mappingFile = JsonSerializer.Deserialize<PrincipalMappingFile>(json);

        mappingFile.Should().NotBeNull();
        mappingFile!.AzdoUsers.Should().NotBeNull();
        mappingFile.AzdoUsers.Should().ContainKey("4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b")
            .WhoseValue.Should().Be("John Smith");
        mappingFile.AzdoUsers.Should().ContainKey("7f8e9d0c-1b2a-3c4d-5e6f-7a8b9c0d1e2f")
            .WhoseValue.Should().Be("Alice Johnson");
        mappingFile.AzdoUsers.Count.Should().Be(2);
    }

    /// <summary>
    /// TC-02: Verifies that the PrincipalMappingFile class correctly deserializes all three azdo sections simultaneously.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeAllAzdoSections_PopulatesAllProperties()
    {
        var json = """
        {
          "azdoUsers": {
            "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith"
          },
          "azdoGroups": {
            "vssgp.Uy0xLTktMTU1MTM...": "Platform Team"
          },
          "azdoProjects": {
            "8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f": "Infrastructure Project"
          }
        }
        """;

        var mappingFile = JsonSerializer.Deserialize<PrincipalMappingFile>(json);

        mappingFile.Should().NotBeNull();
        mappingFile!.AzdoUsers.Should().ContainKey("4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b");
        mappingFile.AzdoGroups.Should().ContainKey("vssgp.Uy0xLTktMTU1MTM...");
        mappingFile.AzdoProjects.Should().ContainKey("8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f");
    }

    /// <summary>
    /// TC-03: Verifies that the PrincipalMappingFile class correctly deserializes the azdoRepositories JSON section.
    /// Related feature: docs/features/096-azdo-repo-mapping-and-icons/specification.md.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeAzdoRepositories_PopulatesProperty()
    {
        var json = """
        {
          "azdoRepositories": {
            "a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d": "Infrastructure Repo",
            "f9e8d7c6-b5a4-3210-fedc-ba9876543210": "Web Application Repo"
          }
        }
        """;

        var mappingFile = JsonSerializer.Deserialize<PrincipalMappingFile>(json);

        mappingFile.Should().NotBeNull();
        mappingFile!.AzdoRepositories.Should().NotBeNull();
        mappingFile.AzdoRepositories.Should().ContainKey("a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d")
            .WhoseValue.Should().Be("Infrastructure Repo");
        mappingFile.AzdoRepositories.Should().ContainKey("f9e8d7c6-b5a4-3210-fedc-ba9876543210")
            .WhoseValue.Should().Be("Web Application Repo");
        mappingFile.AzdoRepositories.Count.Should().Be(2);
    }

    /// <summary>
    /// TC-04: Verifies that the PrincipalMappingFile class correctly deserializes all four azdo sections including repositories.
    /// Related feature: docs/features/096-azdo-repo-mapping-and-icons/specification.md.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeAllAzdoSectionsIncludingRepositories_PopulatesAllProperties()
    {
        var json = """
        {
          "azdoUsers": {
            "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith"
          },
          "azdoGroups": {
            "vssgp.Uy0xLTktMTU1MTM...": "Platform Team"
          },
          "azdoProjects": {
            "8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f": "Infrastructure Project"
          },
          "azdoRepositories": {
            "a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d": "Infrastructure Repo"
          }
        }
        """;

        var mappingFile = JsonSerializer.Deserialize<PrincipalMappingFile>(json);

        mappingFile.Should().NotBeNull();
        mappingFile!.AzdoUsers.Should().ContainKey("4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b");
        mappingFile.AzdoGroups.Should().ContainKey("vssgp.Uy0xLTktMTU1MTM...");
        mappingFile.AzdoProjects.Should().ContainKey("8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f");
        mappingFile.AzdoRepositories.Should().ContainKey("a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d");
    }

    /// <summary>
    /// Verifies that users, groups and servicePrincipals accept the array-of-objects shape that the README documents
    /// and that <c>az ad … list</c> produces, through the source-generated (NativeAOT) context.
    /// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 5).
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializePrincipalSectionsAsArrays_PopulatesProperties()
    {
        var json = """
        {
          "users": [
            { "id": "00000000-0000-0000-0000-000000000001", "displayName": "Jane Doe", "userPrincipalName": "jane@example.com" }
          ],
          "groups": [
            { "id": "00000000-0000-0000-0000-000000000002", "displayName": "DevOps Team" }
          ],
          "servicePrincipals": [
            { "id": "00000000-0000-0000-0000-000000000003", "displayName": "Deployment Pipeline" },
            { "id": "00000000-0000-0000-0000-000000000005", "displayName": "Legacy App" }
          ]
        }
        """;

        var mappingFile = JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        mappingFile.Should().NotBeNull();
        mappingFile!.Users.Should().ContainKey("00000000-0000-0000-0000-000000000001").WhoseValue.Should().Be("Jane Doe");
        mappingFile.Groups.Should().ContainKey("00000000-0000-0000-0000-000000000002").WhoseValue.Should().Be("DevOps Team");
        mappingFile.ServicePrincipals.Should().HaveCount(2);
        mappingFile.ServicePrincipals.Should().ContainKey("00000000-0000-0000-0000-000000000005").WhoseValue.Should().Be("Legacy App");
    }

    /// <summary>
    /// Verifies that object-map and array shapes can be mixed in one file, and the object-map shape still works.
    /// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 5).
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeMixedPrincipalSectionShapes_PopulatesProperties()
    {
        var json = """
        {
          "users": [ { "id": "user-1", "displayName": "Jane Doe" } ],
          "groups": { "group-1": "DevOps Team" },
          "servicePrincipals": { "sp-1": "terraform-spn" },
          "subscriptions": [ { "id": "sub-1", "displayName": "Production" } ]
        }
        """;

        var mappingFile = JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        mappingFile.Should().NotBeNull();
        mappingFile!.Users.Should().ContainKey("user-1").WhoseValue.Should().Be("Jane Doe");
        mappingFile.Groups.Should().ContainKey("group-1").WhoseValue.Should().Be("DevOps Team");
        mappingFile.ServicePrincipals.Should().ContainKey("sp-1").WhoseValue.Should().Be("terraform-spn");
        mappingFile.Subscriptions.Should().ContainSingle(entry => entry.Id == "sub-1");
    }

    /// <summary>
    /// Verifies that array entries without an id or a display name are skipped instead of dropping the file.
    /// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 5).
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializeArrayEntriesWithMissingValues_SkipsThoseEntries()
    {
        var json = """
        {
          "servicePrincipals": [
            { "id": "sp-1", "displayName": null },
            { "displayName": "No id" },
            { "id": "sp-2", "displayName": "Kept" }
          ]
        }
        """;

        var mappingFile = JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        mappingFile!.ServicePrincipals.Should().ContainSingle().Which.Key.Should().Be("sp-2");
    }

    /// <summary>
    /// Verifies that a principal section with an unsupported shape is still rejected.
    /// </summary>
    [Test]
    public void PrincipalMappingFile_DeserializePrincipalSectionAsString_Throws()
    {
        var json = """{ "users": "not a mapping" }""";

        var act = () => JsonSerializer.Deserialize(json, TfPlanJsonContext.Default.PrincipalMappingFile);

        act.Should().Throw<JsonException>();
    }

    /// <summary>
    /// Verifies that the parser keeps the principal type of array-shaped sections and the other sections of the file.
    /// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 5).
    /// </summary>
    [Test]
    public void TryParse_PrincipalSectionsAsArrays_KeepsTypesAndOtherSections()
    {
        var json = """
        {
          "users": [ { "id": "user-1", "displayName": "Jane Doe" } ],
          "groups": [ { "id": "group-1", "displayName": "DevOps Team" } ],
          "servicePrincipals": [ { "id": "sp-1", "displayName": "terraform-spn" } ],
          "subscriptions": [ { "id": "sub-1", "displayName": "Production" } ]
        }
        """;

        var result = AzureMappingFileParser.TryParse(json, null);

        result.Should().NotBeNull();
        result!.Principals.Should().ContainKey("user-1").WhoseValue.Should().Be("Jane Doe");
        result.PrincipalTypes.Should().ContainKey("user-1").WhoseValue.Should().Be("User");
        result.PrincipalTypes.Should().ContainKey("group-1").WhoseValue.Should().Be("Group");
        result.PrincipalTypes.Should().ContainKey("sp-1").WhoseValue.Should().Be("ServicePrincipal");
        result.Subscriptions.Should().ContainSingle(entry => entry.Id == "sub-1" && entry.DisplayName == "Production");
    }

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
}
