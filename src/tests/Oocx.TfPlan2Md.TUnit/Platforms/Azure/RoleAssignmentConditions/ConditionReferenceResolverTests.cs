using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions.ConditionFixtures;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Tests for resolving GUIDs referenced by a condition (spec R1–R7, P4).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 5).
/// </summary>
public class ConditionReferenceResolverTests
{
    /// <summary>Resource address used for diagnostics.</summary>
    private const string Address = "azurerm_role_assignment.test";

    /// <summary>A custom role GUID present only in the mapping.</summary>
    private const string CustomRole = "dddddddd-0000-0000-0000-000000000001";

    /// <summary>A mapped user GUID that a condition compares with no known attribute.</summary>
    private const string OtherUser = "5c5c5c5c-5c5c-4c5c-8c5c-5c5c5c5c5c5c";

    /// <summary>
    /// Verifies a built-in role GUID resolves without a mapping file.
    /// </summary>
    [Test]
    public void Resolve_BuiltInRoleGuid_ReturnsRoleNameWithIcon()
    {
        var references = Resolve(WriteClause(Roles("Request", StorageBlobDataReader)));

        var reference = references.Find(StorageBlobDataReader)!;
        reference.Kind.Should().Be(ConditionReferenceKind.Role);
        reference.DisplayName.Should().Be("🛡️ Storage Blob Data Reader");
    }

    /// <summary>
    /// Verifies a custom role resolves through the mapping.
    /// </summary>
    [Test]
    public void Resolve_CustomRoleGuidWithMapping_ReturnsMappedName()
    {
        var references = Resolve(WriteClause(Roles("Request", CustomRole)));

        references.Find(CustomRole)!.DisplayName.Should().Be("🛡️ Custom Deployer");
    }

    /// <summary>
    /// Verifies a principal resolves with its type icon.
    /// </summary>
    [Test]
    public void Resolve_PrincipalGuidWithMapping_ReturnsNameWithTypeIcon()
    {
        var references = Resolve(WriteClause(Principals("Request", MarketingGroup)));

        var reference = references.Find(MarketingGroup)!;
        reference.Kind.Should().Be(ConditionReferenceKind.Principal);
        reference.DisplayName.Should().Be("👥 Marketing");
    }

    /// <summary>
    /// Verifies GUIDs are matched case-insensitively.
    /// </summary>
    [Test]
    public void Resolve_UppercaseGuid_MatchesCaseInsensitively()
    {
        var references = Resolve(WriteClause(Roles("Request", StorageBlobDataReader.ToUpperInvariant())));

        references.Find(StorageBlobDataReader)!.DisplayName.Should().Be("🛡️ Storage Blob Data Reader");
    }

    /// <summary>
    /// Verifies an unknown role is not resolved and is recorded for --debug.
    /// </summary>
    [Test]
    public void Resolve_UnknownRoleGuid_NotResolvedAndRecordedForDebug()
    {
        const string unknown = "eeeeeeee-0000-0000-0000-000000000001";
        var diagnostics = new DiagnosticContext();

        var references = Resolve(WriteClause(Roles("Request", unknown)), diagnostics: diagnostics);

        references.Find(unknown)!.DisplayName.Should().BeNull();
        diagnostics.FailedResolutions.Should().ContainSingle(failure => failure.Id == unknown && failure.ResourceAddress == Address && failure.Type == FailedResolutionType.RoleDefinition);
    }

    /// <summary>
    /// Verifies an unknown principal is not resolved and is recorded for --debug.
    /// </summary>
    [Test]
    public void Resolve_UnknownPrincipalGuid_NotResolvedAndRecordedForDebug()
    {
        var diagnostics = new DiagnosticContext();

        var references = Resolve(WriteClause(Principals("Request", DaraUser)), diagnostics: diagnostics);

        references.Find(DaraUser)!.DisplayName.Should().BeNull();
        diagnostics.FailedResolutions.Should().ContainSingle(failure => failure.Id == DaraUser && failure.ResourceAddress == Address);
    }

    /// <summary>
    /// Verifies a GUID used on both sides and both clauses is resolved and recorded once.
    /// </summary>
    [Test]
    public void Resolve_SameGuidTwice_RecordedOnce()
    {
        const string unknown = "eeeeeeee-0000-0000-0000-000000000002";
        var diagnostics = new DiagnosticContext();
        var text = $"{WriteClause(Roles("Request", unknown))} AND {DeleteClause(Roles("Resource", unknown.ToUpperInvariant()))}";

        var references = Resolve(text, text, diagnostics);

        references.All.Should().ContainSingle();
        diagnostics.FailedResolutions.Should().ContainSingle();
    }

    /// <summary>
    /// Verifies GUIDs without role or principal context are listed but not resolved (R4 default).
    /// </summary>
    [Test]
    public void Resolve_GuidWithoutRoleOrPrincipalContext_NotResolved()
    {
        var references = Resolve($"@Resource[Microsoft.Storage/x:tenant] GuidEquals {StorageBlobDataReader}");

        var reference = references.Find(StorageBlobDataReader)!;
        reference.Kind.Should().Be(ConditionReferenceKind.Other);
        reference.DisplayName.Should().BeNull();
    }

    /// <summary>
    /// Verifies a malformed condition still lists its GUIDs, unresolved.
    /// </summary>
    [Test]
    public void Resolve_MalformedCondition_GuidsListedNotResolved()
    {
        var references = Resolve(WriteClause(Roles("Request", StorageBlobDataReader)) + ")");

        references.All.Should().ContainSingle(reference => reference.Id == StorageBlobDataReader && reference.DisplayName == null);
    }

    /// <summary>
    /// Verifies the order is the order of first appearance, before side first.
    /// </summary>
    [Test]
    public void Resolve_BothSides_BeforeSideFirstInOrderOfAppearance()
    {
        var before = WriteClause(Roles("Request", BackupReader, BackupContributor));
        var after = WriteClause(Roles("Request", StorageBlobDataReader, BackupReader));

        var references = Resolve(before, after);

        references.All.Select(reference => reference.Id).Should().Equal(BackupReader, BackupContributor, StorageBlobDataReader);
    }

    /// <summary>
    /// Verifies the role context wins when a GUID appears in a role and a principal comparison.
    /// </summary>
    [Test]
    public void Resolve_GuidInRoleAndPrincipalComparison_RoleWins()
    {
        var references = Resolve(WriteClause($"{Principals("Request", Owner)} AND {Roles("Request", Owner)}"));

        references.Find(Owner)!.Kind.Should().Be(ConditionReferenceKind.Role);
    }

    /// <summary>
    /// Verifies a GUID without role or principal context resolves through the generic identity resolver by default
    /// (feature 147).
    /// </summary>
    [Test]
    public void Resolve_OtherGuidMappedUser_Resolved()
    {
        var references = ResolveWithIdentity(enabled: true);

        var reference = references.Find(OtherUser)!;
        reference.Kind.Should().Be(ConditionReferenceKind.Other);
        reference.DisplayName.Should().Be("👤\u00A0Dara Okafor");
    }

    /// <summary>
    /// Verifies <c>--no-resolve-guids</c> leaves other GUIDs unresolved (feature 147).
    /// </summary>
    [Test]
    public void Resolve_OtherGuidWithResolutionDisabled_NotResolved()
    {
        var references = ResolveWithIdentity(enabled: false);

        references.Find(OtherUser)!.DisplayName.Should().BeNull();
    }

    private static ConditionReferences ResolveWithIdentity(bool enabled)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"tfplan2md-147-{System.Guid.NewGuid():N}.json");
        System.IO.File.WriteAllText(path, $$"""{"users":{"{{OtherUser}}":"Dara Okafor"} }""");
        try
        {
            var identity = Oocx.TfPlan2Md.Platforms.Azure.Identity.AzureIdentityServicesFactory.Create(
                AzureMappingFileLoader.Load(path, diagnosticContext: null),
                enabled);
            var roleResolver = new AzureRoleDefinitionResolver([], null);
            var principalMapper = new PrincipalMapper(new Dictionary<string, string>(), new Dictionary<string, string>(), null);
            return ConditionReferenceResolver.Resolve(
                $"@Resource[Microsoft.Storage/x:owner] GuidEquals {OtherUser}", null, roleResolver, principalMapper, Address, identity);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    /// <summary>
    /// Resolves references with a mapping for one custom role and the Marketing group.
    /// </summary>
    /// <param name="before">Before text.</param>
    /// <param name="after">After text.</param>
    /// <param name="diagnostics">Optional diagnostics sink.</param>
    /// <returns>The resolved references.</returns>
    private static ConditionReferences Resolve(string? before, string? after = null, IDiagnosticSink? diagnostics = null)
    {
        var roleResolver = new AzureRoleDefinitionResolver([new MappingEntry(CustomRole, "Custom Deployer")], diagnostics);
        var principalMapper = new PrincipalMapper(
            new Dictionary<string, string> { [MarketingGroup] = "Marketing" },
            new Dictionary<string, string> { [MarketingGroup] = "Group" },
            diagnostics);
        return ConditionReferenceResolver.Resolve(before, after, roleResolver, principalMapper, Address);
    }
}
