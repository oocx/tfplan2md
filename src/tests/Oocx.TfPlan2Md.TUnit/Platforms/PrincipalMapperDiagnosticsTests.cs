using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.Azure;

/// <summary>
/// Integration tests for PrincipalMapper with diagnostic context.
/// Related feature: docs/features/038-debug-output/.
/// </summary>
[Category("Integration")]
public class PrincipalMapperDiagnosticsTests
{
    private const string PrincipalMappingPath = "TestData/principal-mapping.json";
    private const string PartialMappingPath = "TestData/partial-principal-mapping.json";
    private const string MissingMappingPath = "TestData/nonexistent.json";
    private const string PrincipalsKey = "principals";
    private const string MissingPrincipalId = "00000000-0000-0000-0000-000000000099";
    private const string RoleAssignmentExample = "azurerm_role_assignment.example";
    private const string TestDataDirectory = "TestData";
    /// <summary>
    /// TC-05: Successful principal mapping file load records diagnostics.
    /// </summary>
    [Test]
    public void PrincipalMapper_WithValidFile_RecordsSuccessfulLoad()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PrincipalMappingPath;

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile, context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeTrue();
        context.PrincipalMappingLoadedSuccessfully.Should().BeTrue();
        context.PrincipalMappingFilePath.Should().Be(mappingFile);
        context.PrincipalTypeCount.Should().ContainKey(PrincipalsKey);
        context.PrincipalTypeCount[PrincipalsKey].Should().Be(3);
    }

    /// <summary>
    /// TC-06: Failed principal mapping file load records diagnostics.
    /// </summary>
    [Test]
    [NotInParallel("CLI")]
    public void PrincipalMapper_WithMissingFile_RecordsFailedLoad()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = MissingMappingPath;

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile, context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeTrue();
        context.PrincipalMappingLoadedSuccessfully.Should().BeFalse();
        context.PrincipalMappingFilePath.Should().Be(mappingFile);
        context.PrincipalTypeCount.Should().BeEmpty();
    }

    /// <summary>
    /// TC-07: Type counts match actual principals in mapping file.
    /// </summary>
    [Test]
    public void PrincipalMapper_TypeCounts_MatchActualData()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PrincipalMappingPath;

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile, context);

        // Assert
        // The mapping file has 3 principals, so count should be 3
        context.PrincipalTypeCount[PrincipalsKey].Should().Be(3);
    }

    /// <summary>
    /// TC-12: Failed principal resolutions record resource context.
    /// </summary>
    [Test]
    public void PrincipalMapper_FailedResolution_RecordsResourceContext()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PartialMappingPath;
        var mapper = PrincipalMapperFactory.Create(mappingFile, context);
        var missingPrincipalId = MissingPrincipalId;
        var resourceAddress = RoleAssignmentExample;

        // Act
        var name = mapper.GetName(missingPrincipalId, principalType: null, resourceAddress);

        // Assert
        name.Should().BeNull(); // Principal not found
        context.FailedResolutions.Should().HaveCount(1);
        context.FailedResolutions[0].Type.Should().Be(FailedResolutionType.Principal);
        context.FailedResolutions[0].Id.Should().Be(missingPrincipalId);
        context.FailedResolutions[0].ResourceAddress.Should().Be(resourceAddress);
    }

    /// <summary>
    /// TC-13: PrincipalMapper works normally with null context (backward compatibility).
    /// </summary>
    [Test]
    public void PrincipalMapper_WithNullContext_WorksNormally()
    {
        // Arrange
        var mappingFile = PrincipalMappingPath;

        // Act
        var mapper = PrincipalMapperFactory.Create(mappingFile, diagnosticContext: null);
        var name = mapper.GetName("00000000-0000-0000-0000-000000000001");

        // Assert - Should work normally without diagnostic context
        name.Should().Be("Jane Doe");
    }

    /// <summary>
    /// TC-19: Same failed ID referenced by multiple resources records all references.
    /// </summary>
    [Test]
    public void PrincipalMapper_SameFailedIdMultipleResources_RecordsAllReferences()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PartialMappingPath;
        var mapper = PrincipalMapperFactory.Create(mappingFile, context);
        var missingPrincipalId = MissingPrincipalId;

        // Act - Same principal ID referenced by multiple resources
        mapper.GetName(missingPrincipalId, null, RoleAssignmentExample);
        mapper.GetName(missingPrincipalId, null, "azurerm_role_assignment.reader");
        mapper.GetName(missingPrincipalId, null, "azurerm_role_assignment.contributor");

        // Assert - Should have 3 entries for the same principal ID
        context.FailedResolutions.Should().HaveCount(3);
        context.FailedResolutions.Should().AllSatisfy(f =>
        {
            f.Type.Should().Be(FailedResolutionType.Principal);
            f.Id.Should().Be(missingPrincipalId);
        });
        context.FailedResolutions.Select(f => f.ResourceAddress).Should().BeEquivalentTo(
            RoleAssignmentExample,
            "azurerm_role_assignment.reader",
            "azurerm_role_assignment.contributor");
    }

    /// <summary>
    /// Test that successful resolution does not record in FailedResolutions.
    /// </summary>
    [Test]
    public void PrincipalMapper_SuccessfulResolution_DoesNotRecordFailure()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PrincipalMappingPath;
        var mapper = PrincipalMapperFactory.Create(mappingFile, context);

        // Act
        var name = mapper.GetName("00000000-0000-0000-0000-000000000001", null, RoleAssignmentExample);

        // Assert
        name.Should().Be("Jane Doe");
        context.FailedResolutions.Should().BeEmpty();
    }

    /// <summary>
    /// Test that resolution without resource address doesn't record failure even when principal not found.
    /// </summary>
    [Test]
    public void PrincipalMapper_FailedResolutionWithoutResourceAddress_DoesNotRecord()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PartialMappingPath;
        var mapper = PrincipalMapperFactory.Create(mappingFile, context);
        var missingPrincipalId = MissingPrincipalId;

        // Act - No resource address provided (resourceAddress parameter is null)
        var name = mapper.GetName(missingPrincipalId, principalType: null, resourceAddress: null);

        // Assert
        name.Should().BeNull();
        context.FailedResolutions.Should().BeEmpty(); // Not recorded because no resource address
    }

    /// <summary>
    /// Test that no mapping file provided doesn't set diagnostic properties.
    /// </summary>
    [Test]
    public void PrincipalMapper_NoMappingFile_DoesNotSetDiagnostics()
    {
        // Arrange
        var context = new DiagnosticContext();

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile: null, diagnosticContext: context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeFalse();
        context.PrincipalMappingFilePath.Should().BeNull();
    }

    /// <summary>
    /// Test that empty string mapping file is treated same as null.
    /// </summary>
    [Test]
    public void PrincipalMapper_EmptyStringMappingFile_DoesNotSetDiagnostics()
    {
        // Arrange
        var context = new DiagnosticContext();

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile: string.Empty, diagnosticContext: context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeFalse();
        context.PrincipalMappingFilePath.Should().BeNull();
    }

    /// <summary>
    /// Test GetPrincipalName method with resource context.
    /// </summary>
    [Test]
    public void PrincipalMapper_GetPrincipalName_WithResourceContext_RecordsFailure()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = PartialMappingPath;
        var mapper = PrincipalMapperFactory.Create(mappingFile, context);
        var missingPrincipalId = MissingPrincipalId;
        var resourceAddress = RoleAssignmentExample;

        // Act
        var displayName = mapper.GetPrincipalName(missingPrincipalId, principalType: null, resourceAddress);

        // Assert
        displayName.Should().Be(missingPrincipalId); // Returns ID unchanged when not found
        context.FailedResolutions.Should().HaveCount(1);
        context.FailedResolutions[0].Type.Should().Be(FailedResolutionType.Principal);
        context.FailedResolutions[0].Id.Should().Be(missingPrincipalId);
    }

    /// <summary>
    /// Test that file not found error populates enhanced diagnostics.
    /// Related to issue 042: Enhanced principal loading debug context.
    /// </summary>
    [Test]
    [NotInParallel("CLI")]
    public void PrincipalMapper_FileNotFound_RecordsEnhancedDiagnostics()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = MissingMappingPath;

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile, context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeTrue();
        context.PrincipalMappingLoadedSuccessfully.Should().BeFalse();
        context.PrincipalMappingFilePath.Should().Be(mappingFile);
        context.PrincipalMappingFileExists.Should().BeFalse();
        context.PrincipalMappingDirectoryExists.Should().BeTrue(); // TestData directory exists
        context.PrincipalMappingErrorType.Should().Be(PrincipalLoadError.FileNotFound);
        context.PrincipalMappingErrorMessage.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Test that directory not found error populates enhanced diagnostics.
    /// Related to issue 042: Enhanced principal loading debug context.
    /// </summary>
    [Test]
    [NotInParallel("CLI")]
    public void PrincipalMapper_DirectoryNotFound_RecordsEnhancedDiagnostics()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = "/nonexistent/directory/principals.json";

        // Act
        _ = PrincipalMapperFactory.Create(mappingFile, context);

        // Assert
        context.PrincipalMappingFileProvided.Should().BeTrue();
        context.PrincipalMappingLoadedSuccessfully.Should().BeFalse();
        context.PrincipalMappingFilePath.Should().Be(mappingFile);
        context.PrincipalMappingFileExists.Should().BeFalse();
        context.PrincipalMappingDirectoryExists.Should().BeFalse();
        context.PrincipalMappingErrorType.Should().Be(PrincipalLoadError.DirectoryNotFound);
        context.PrincipalMappingErrorMessage.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Test that JSON parse error populates enhanced diagnostics with line/column info.
    /// Related to issue 042: Enhanced principal loading debug context.
    /// </summary>
    [Test]
    [NotInParallel("CLI")]
    public void PrincipalMapper_JsonParseError_RecordsEnhancedDiagnosticsWithLineInfo()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = Path.Combine(TestDataDirectory, "invalid-json-principal-mapping.json");

        // Create a temporary invalid JSON file for testing
        var invalidJson = "{ \"key1\": \"value1\", invalid }";
        Directory.CreateDirectory(TestDataDirectory);
        File.WriteAllText(mappingFile, invalidJson);

        try
        {
            // Act
            _ = PrincipalMapperFactory.Create(mappingFile, context);

            // Assert
            context.PrincipalMappingFileProvided.Should().BeTrue();
            context.PrincipalMappingLoadedSuccessfully.Should().BeFalse();
            context.PrincipalMappingFilePath.Should().Be(mappingFile);
            context.PrincipalMappingFileExists.Should().BeTrue();
            context.PrincipalMappingDirectoryExists.Should().BeTrue();
            context.PrincipalMappingErrorType.Should().Be(PrincipalLoadError.JsonParseError);
            context.PrincipalMappingErrorMessage.Should().NotBeNullOrEmpty();
            context.PrincipalMappingErrorDetails.Should().NotBeNullOrEmpty();
        }
        finally
        {
            // Cleanup
            if (File.Exists(mappingFile))
            {
                File.Delete(mappingFile);
            }
        }
    }

    /// <summary>
    /// Test that empty file (valid JSON but no principals) populates enhanced diagnostics.
    /// Related to issue 042: Enhanced principal loading debug context.
    /// </summary>
    [Test]
    public void PrincipalMapper_EmptyJsonFile_RecordsEnhancedDiagnostics()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = Path.Combine(TestDataDirectory, "empty-principal-mapping.json");

        // Create a temporary empty JSON file for testing
        var emptyJson = "{}";
        Directory.CreateDirectory(TestDataDirectory);
        File.WriteAllText(mappingFile, emptyJson);

        try
        {
            // Act
            _ = PrincipalMapperFactory.Create(mappingFile, context);

            // Assert
            context.PrincipalMappingFileProvided.Should().BeTrue();
            context.PrincipalMappingLoadedSuccessfully.Should().BeTrue(); // Empty is technically successful
            context.PrincipalMappingFilePath.Should().Be(mappingFile);
            context.PrincipalTypeCount.Should().NotContainKey(PrincipalsKey);
        }
        finally
        {
            // Cleanup
            if (File.Exists(mappingFile))
            {
                File.Delete(mappingFile);
            }
        }
    }

    /// <summary>
    /// Test that nested format records principal type counts by category.
    /// </summary>
    [Test]
    public void PrincipalMapper_NestedFormat_RecordsTypeCounts()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = Path.Combine(TestDataDirectory, "nested-principal-mapping.json");

        // Create a nested format JSON file
        var nestedJson = """
        {
          "users": {
            "user-1": "Jane Doe",
            "user-2": "John Smith"
          },
          "groups": {
            "group-1": "Platform Team",
            "group-2": "Security Team",
            "group-3": "DevOps Team"
          },
          "servicePrincipals": {
            "spn-1": "terraform-spn"
          }
        }
        """;
        Directory.CreateDirectory(TestDataDirectory);
        File.WriteAllText(mappingFile, nestedJson);

        try
        {
            // Act
            _ = PrincipalMapperFactory.Create(mappingFile, context);

            // Assert
            context.PrincipalMappingFileProvided.Should().BeTrue();
            context.PrincipalMappingLoadedSuccessfully.Should().BeTrue();
            context.PrincipalMappingFilePath.Should().Be(mappingFile);
            context.PrincipalTypeCount["users"].Should().Be(2);
            context.PrincipalTypeCount["groups"].Should().Be(3);
            context.PrincipalTypeCount["servicePrincipals"].Should().Be(1);
        }
        finally
        {
            // Cleanup
            if (File.Exists(mappingFile))
            {
                File.Delete(mappingFile);
            }
        }
    }

    /// <summary>
    /// Test that nested format with only users section records only users count.
    /// </summary>
    [Test]
    public void PrincipalMapper_NestedFormatUsersOnly_RecordsOnlyUserCount()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = Path.Combine(TestDataDirectory, "nested-users-only.json");

        // Create a nested format JSON file with only users
        var nestedJson = """
        {
          "users": {
            "user-1": "Jane Doe",
            "user-2": "John Smith"
          }
        }
        """;
        Directory.CreateDirectory(TestDataDirectory);
        File.WriteAllText(mappingFile, nestedJson);

        try
        {
            // Act
            _ = PrincipalMapperFactory.Create(mappingFile, context);

            // Assert
            context.PrincipalMappingFileProvided.Should().BeTrue();
            context.PrincipalMappingLoadedSuccessfully.Should().BeTrue();
            context.PrincipalTypeCount["users"].Should().Be(2);
            context.PrincipalTypeCount.Should().NotContainKey("groups");
            context.PrincipalTypeCount.Should().NotContainKey("servicePrincipals");
        }
        finally
        {
            // Cleanup
            if (File.Exists(mappingFile))
            {
                File.Delete(mappingFile);
            }
        }
    }

    /// <summary>
    /// Test that flat format still works and records "principals" count (backward compatibility).
    /// </summary>
    [Test]
    public void PrincipalMapper_FlatFormat_RecordsPrincipalsCount()
    {
        // Arrange
        var context = new DiagnosticContext();
        var mappingFile = Path.Combine(TestDataDirectory, "flat-principal-mapping.json");

        // Create a flat format JSON file
        var flatJson = """
        {
          "00000000-0000-0000-0000-000000000001": "Jane Doe (User)",
          "00000000-0000-0000-0000-000000000002": "DevOps Team (Group)",
          "00000000-0000-0000-0000-000000000003": "terraform-spn (Service Principal)"
        }
        """;
        Directory.CreateDirectory(TestDataDirectory);
        File.WriteAllText(mappingFile, flatJson);

        try
        {
            // Act
            _ = PrincipalMapperFactory.Create(mappingFile, context);

            // Assert
            context.PrincipalMappingFileProvided.Should().BeTrue();
            context.PrincipalMappingLoadedSuccessfully.Should().BeTrue();
            context.PrincipalTypeCount[PrincipalsKey].Should().Be(3);
            context.PrincipalTypeCount.Should().NotContainKey("users");
            context.PrincipalTypeCount.Should().NotContainKey("groups");
            context.PrincipalTypeCount.Should().NotContainKey("servicePrincipals");
        }
        finally
        {
            // Cleanup
            if (File.Exists(mappingFile))
            {
                File.Delete(mappingFile);
            }
        }
    }

    /// <summary>
    /// Verifies that <c>--debug</c> diagnostics count the entries of each new identity section.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md.
    /// </summary>
    [Test]
    public void Load_NewSections_RecordsCountPerSection()
    {
        var json = """
        {
          "directoryRoles": { "11111111-1111-4111-8111-111111111111": "Custom Helpdesk" },
          "applications": [
            { "id": "22222222-2222-4222-8222-222222222222", "displayName": "Payroll" },
            { "id": "22222222-2222-4222-8222-222222222223", "displayName": "Travel" }
          ],
          "namedLocations": { "33333333-3333-4333-8333-333333333333": "Corporate egress" }
        }
        """;
        var context = new DiagnosticContext();

        _ = AzureMappingFileParser.TryParse(json, context);

        context.PrincipalTypeCount["directoryRoles"].Should().Be(1);
        context.PrincipalTypeCount["applications"].Should().Be(2);
        context.PrincipalTypeCount["namedLocations"].Should().Be(1);
    }
}
