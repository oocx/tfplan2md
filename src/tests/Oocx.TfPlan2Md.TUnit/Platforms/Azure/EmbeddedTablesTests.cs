using System.Text.Json;
using System.Xml.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Providers.AzApi;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure;

/// <summary>
/// The embedded lookup tables have the same content as their source files.
/// Related feature: docs/features/170-reduce-binary-size/specification.md (Embedded lookup tables).
/// </summary>
public class EmbeddedTablesTests
{
    /// <summary>Source folder of the application project.</summary>
    private static readonly string ProjectFolder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Oocx.TfPlan2Md"));

    [Test]
    public void Utf8_EveryEmbeddedTable_EqualsSourceFile()
    {
        var files = XDocument.Load(Path.Combine(ProjectFolder, "Oocx.TfPlan2Md.csproj"))
            .Descendants("AdditionalFiles")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(include => include?.EndsWith(".json", StringComparison.Ordinal) == true)
            .ToList();

        files.Should().HaveCount(8, "a new table needs an entry in GetEmbedded");
        foreach (var file in files)
        {
            GetEmbedded(Path.GetFileName(file!)).Should().Equal(File.ReadAllBytes(Path.Combine(ProjectFolder, file!)), "{0} is embedded unchanged", file);
        }
    }

    [Test]
    public void Load_EveryTable_HasAllSourceEntries()
    {
        AzureRoleDefinitionsRegistry.Load().Should().BeEquivalentTo(ReadMap("Platforms/Azure/AzureRoleDefinitions.json"));
        MicrosoftGraphAppRolesRegistry.Load().Should().BeEquivalentTo(ReadMap("Platforms/Azure/MicrosoftGraphAppRoles.json"));
        EntraIdentityCatalogs.RoleTemplates.Should().BeEquivalentTo(ReadMap("Platforms/Azure/Identity/Data/EntraRoleTemplates.json", "entries"));
        EntraIdentityCatalogs.FirstPartyApplications.Should().BeEquivalentTo(ReadMap("Platforms/Azure/Identity/Data/FirstPartyApplications.json", "entries"));

        using var documentation = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(ProjectFolder, "Providers/AzApi/Data/AzureApiDocumentationMappings.json")));
        var mappings = documentation.RootElement.GetProperty("mappings").EnumerateObject().ToList();
        mappings.Should().NotBeEmpty();
        foreach (var mapping in mappings)
        {
            AzureApiDocumentationMapper.GetDocumentationUrl(mapping.Name).Should().Be(mapping.Value.GetProperty("url").GetString());
        }

        AssertIconRules("Shared", "Providers/Shared/Icons/azure-common-icons.json");
        AssertIconRules("AzureAD", "Providers/AzureAD/Icons/azuread-icons.json");
        AssertIconRules("AzureDevOps", "Providers/AzureDevOps/Icons/azuredevops-icons.json");
    }

    /// <summary>Compares the icon rules that are read from the embedded table with the source file.</summary>
    private static void AssertIconRules(string provider, string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(ProjectFolder, file)));
        var expected = document.RootElement.GetProperty("rules").EnumerateArray().Select(rule => new IconRule
        {
            ProviderPattern = GetText(rule, "providerPattern"),
            ResourceTypePattern = GetText(rule, "resourceTypePattern"),
            AttributeNamePattern = GetText(rule, "attributeNamePattern"),
            ValuePattern = GetText(rule, "valuePattern"),
            Icon = GetText(rule, "icon"),
        }).ToList();

        expected.Should().NotBeEmpty();
        IconRulesReader.Read(GetIcons(provider, Path.GetFileName(file)))!.Rules.Should().Equal(expected);
    }

    /// <summary>Reads an optional text from a source file.</summary>
    private static string? GetText(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) ? value.GetString() : null;

    /// <summary>Reads a string map from a source file, independent of the code under test.</summary>
    private static Dictionary<string, string> ReadMap(string file, string? property = null)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(ProjectFolder, file)));
        var root = property is null ? document.RootElement : document.RootElement.GetProperty(property);
        var map = root.EnumerateObject().ToDictionary(entry => entry.Name, entry => entry.Value.GetString()!, StringComparer.OrdinalIgnoreCase);
        map.Should().NotBeEmpty();
        return map;
    }

    /// <summary>Gets the embedded bytes of a source file.</summary>
    private static byte[] GetEmbedded(string fileName) => fileName switch
    {
        "AzureRoleDefinitions.json" => EmbeddedJsonPayloads.AzureRoleDefinitions.ToArray(),
        "MicrosoftGraphAppRoles.json" => EmbeddedJsonPayloads.MicrosoftGraphAppRoles.ToArray(),
        "EntraRoleTemplates.json" => EmbeddedJsonPayloads.EntraRoleTemplates.ToArray(),
        "FirstPartyApplications.json" => EmbeddedJsonPayloads.FirstPartyApplications.ToArray(),
        "AzureApiDocumentationMappings.json" => EmbeddedJsonPayloads.AzureApiDocumentationMappings.ToArray(),
        "azure-common-icons.json" => GetIcons("Shared", fileName),
        "azuread-icons.json" => GetIcons("AzureAD", fileName),
        "azuredevops-icons.json" => GetIcons("AzureDevOps", fileName),
        _ => throw new ArgumentOutOfRangeException(nameof(fileName), fileName, "Unknown table."),
    };

    /// <summary>Gets the embedded bytes of an icon rule file.</summary>
    private static byte[] GetIcons(string provider, string fileName)
        => EmbeddedJsonPayloads.TryGetIconRulesPayload($"Oocx.TfPlan2Md.Providers.{provider}.Icons.{fileName}", out var payload)
            ? payload.ToArray()
            : throw new InvalidOperationException($"{fileName} is not mapped.");
}
