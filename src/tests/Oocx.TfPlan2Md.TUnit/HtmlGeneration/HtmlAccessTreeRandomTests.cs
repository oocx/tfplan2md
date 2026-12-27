using System.Text.Json.Nodes;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Compares the access trees of random plans with a simple check that compares the texts of the IDs, and renders damaged plans.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7, success criteria).
/// </summary>
public class HtmlAccessTreeRandomTests
{
    private const string Groups = "/providers/Microsoft.Management/managementGroups/";
    private const string Vaults = "/providers/Microsoft.KeyVault/vaults/";
    private static readonly string[] Roles = ["Reader", "Contributor", "Owner"];

    /// <summary>
    /// In random plans, the tree marks exactly the scopes whose ID starts with that of an assignment, says what they
    /// inherit, and adds a note exactly for new access with a privileged role or at a wider scope.
    /// </summary>
    /// <param name="seed">The start value of the random numbers.</param>
    /// <returns>The task.</returns>
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    public async Task RandomAssignments_ReachWhatTheirIdsContain(int seed)
    {
        var random = new Random(seed);
        var errors = new List<string>();
        for (var plan = 0; plan < 60; plan++)
        {
            // One subscription is in a management group that the plan knows, the other one is not.
            string[] subscriptions = ["/subscriptions/s-1", "/subscriptions/s-1-2"];
            string[] resourceGroups = [.. subscriptions.SelectMany((subscription, index) => new[] { $"{subscription}/resourceGroups/rg{index}", $"{subscription}/resourceGroups/rg{index}-2" })];
            string[] scopes = [Groups + "mg", Groups + "mg-2", .. subscriptions, .. resourceGroups, .. resourceGroups.Select(group => group + Vaults + "kv-" + group.Split('/')[^1])];
            var pairs = Enumerable.Range(0, 8).Select(index => Pair(index % 3 == 0)).ToList();
            var old = pairs.Select(pair => pair.Before).OfType<(string Scope, string Identity, string Role)>().ToList();
            var current = pairs.Select(pair => pair.After).OfType<(string Scope, string Identity, string Role)>().ToList();
            var changes = pairs.Select((pair, index) => HtmlAccessTreeTests.Grant($"a{index}", pair.Before, OtherCase(pair.After))).ToList();
            changes.Add(InsightPlans.Change("azurerm_management_group.known", "no-op", null, null));
            changes[^1]["change"]!["before"] = new JsonObject { ["id"] = Groups + "mg", ["subscription_ids"] = new JsonArray("s-1") };
            changes[^1]["change"]!["after"] = changes[^1]["change"]!["before"]!.DeepClone();
            var html = InsightPlans.Render(changes);
            var page = new AccessTreePage(html);
            foreach (var identity in page.Identities.Skip(1))
            {
                foreach (var scope in page.Scopes)
                {
                    var id = scopes.Single(known => string.Equals(known.Split('/')[^1], scope.Name.Split(' ')[^1], StringComparison.OrdinalIgnoreCase));
                    var own = current.Where(grant => grant.Identity == identity).ToList();
                    var lines = page.Inherited(scope, identity);
                    Compare(scope.Places.Contains(page.Identities.IndexOf(identity).ToString(System.Globalization.CultureInfo.InvariantCulture)), own.Exists(grant => Contains(grant.Scope, id)), $"{identity} at {id} is marked");
                    Compare(lines.Exists(line => line.StartsWith("Inherited", StringComparison.Ordinal)), own.Exists(grant => grant.Scope != id && Contains(grant.Scope, id)), $"{identity} at {id} inherits");
                    Compare(lines.Exists(line => line.StartsWith("May", StringComparison.Ordinal)), own.Exists(grant => grant.Scope.StartsWith(Groups, StringComparison.Ordinal) && !Contains(grant.Scope, id)), $"{identity} at {id} may inherit");
                }
            }

            var gained = current.Where(grant => !old.Exists(other => other.Identity == grant.Identity && other.Role == grant.Role && Contains(other.Scope, grant.Scope))).ToList();
            var notes = InsightPlans.Notes(html);
            foreach (var grant in gained.Where(grant => grant.Role == "Owner"))
            {
                Compare(notes.Exists(note => note.Contains($"{grant.Identity} gets 🛡️ Owner at ", StringComparison.Ordinal) && note.Contains(grant.Scope.Split('/')[^1] + ". This role", StringComparison.OrdinalIgnoreCase)), true, $"note about Owner of {grant.Identity} at {grant.Scope}");
            }

            Compare(notes.Count(note => note.Contains("This role can", StringComparison.Ordinal)) == gained.Count(grant => grant.Role == "Owner"), true, "number of notes about roles");
            foreach (var note in notes.Where(note => note.Contains("wider scope", StringComparison.Ordinal)))
            {
                Compare(gained.Exists(grant => note.Contains($"{grant.Identity} gets 🛡️ {grant.Role} at a wider scope: ", StringComparison.Ordinal) && note.Contains(grant.Scope.Split('/')[^1] + " instead", StringComparison.OrdinalIgnoreCase)), true, note);
            }

            void Compare(bool shown, bool expected, string what)
            {
                if (shown != expected)
                {
                    errors.Add($"plan {plan}: {what}: shown {shown}, expected {expected}");
                }
            }

            ((string Scope, string Identity, string Role)? Before, (string Scope, string Identity, string Role)? After) Pair(bool isNew)
            {
                var grant = Grant();
                var change = random.Next(4);
                if (isNew || change == 0)
                {
                    return (isNew ? null : grant, grant);
                }

                return (grant, change switch { 1 => (scopes[random.Next(scopes.Length)], grant.Identity, grant.Role), 2 => Grant(), _ => null });
            }

            (string Scope, string Identity, string Role)? OtherCase((string Scope, string Identity, string Role)? grant)
                => grant is { } known && random.Next(3) == 0 ? (known.Scope.ToUpperInvariant(), known.Identity, known.Role) : grant;

            (string Scope, string Identity, string Role) Grant() => (scopes[random.Next(scopes.Length)], $"id-{random.Next(4)}", Roles[random.Next(Roles.Length)]);
        }

        await Assert.That(string.Join('\n', errors.Take(10))).IsEqualTo(string.Empty);

        static bool Contains(string outer, string inner)
            => inner == outer || inner.StartsWith(outer + "/", StringComparison.Ordinal) || (outer == Groups + "mg" && (inner == "/subscriptions/s-1" || inner.StartsWith("/subscriptions/s-1/", StringComparison.Ordinal)));
    }
}
