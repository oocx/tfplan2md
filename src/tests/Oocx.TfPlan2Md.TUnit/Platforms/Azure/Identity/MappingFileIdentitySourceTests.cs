using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.Identity;

/// <summary>
/// Tests mapping file sections as identity sources.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (New mapping sections).
/// </summary>
public class MappingFileIdentitySourceTests
{
    [Test]
    public void Find_DirectoryRolesApplicationsNamedLocations_Resolve()
    {
        var json = """
        {
          "directoryRoles": { "11111111-1111-4111-8111-111111111111": "Tier-0 Helpdesk" },
          "applications": [ { "id": "22222222-2222-4222-8222-222222222222", "displayName": "Payroll" } ],
          "namedLocations": { "33333333-3333-4333-8333-333333333333": "Corporate egress" }
        }
        """;
        var sources = MappingFileIdentitySource.Create(AzureMappingFileParser.TryParse(json, null)!);

        var role = sources.SelectMany(source => source.Find("11111111-1111-4111-8111-111111111111")).Single();
        var app = sources.SelectMany(source => source.Find("22222222-2222-4222-8222-222222222222")).Single();
        var location = sources.SelectMany(source => source.Find("33333333-3333-4333-8333-333333333333")).Single();

        role.Should().Be(new IdentityCandidate("Tier-0 Helpdesk", "🛡️", "mapping: directoryRoles", IdentityCategory.DirectoryRoles));
        app.Should().Be(new IdentityCandidate("Payroll", "💻", "mapping: applications", IdentityCategory.Applications));
        location.Should().Be(new IdentityCandidate("Corporate egress", "📍", "mapping: namedLocations", IdentityCategory.NamedLocations));
    }

    [Test]
    public void Find_FlatFile_UsesPrincipalsSection()
    {
        var json = """{ "6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b": "Jane Doe" }""";
        var sources = MappingFileIdentitySource.Create(AzureMappingFileParser.TryParse(json, null)!);

        var candidate = sources.SelectMany(source => source.Find("6C1F2A3B-4D5E-4F60-8A7B-9C0D1E2F3A4B")).Single();

        candidate.Source.Should().Be("mapping: principals");
        candidate.Category.Should().Be(IdentityCategory.Users | IdentityCategory.Groups);
    }
}
