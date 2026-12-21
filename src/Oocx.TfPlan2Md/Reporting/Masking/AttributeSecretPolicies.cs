using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Reporting.Masking;

/// <summary>
/// Joins the secret rules of several providers: a value is hidden when any of them names it.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (R7).
/// </remarks>
/// <param name="policies">The provider rules.</param>
internal sealed class AttributeSecretPolicies(IReadOnlyList<IAttributeSecretPolicy> policies) : IAttributeSecretPolicy
{
    /// <inheritdoc />
    public bool IsSecret(ResourceChangeModel change, AttributeChangeModel attribute)
        => policies.Any(policy => policy.IsSecret(change, attribute));
}
