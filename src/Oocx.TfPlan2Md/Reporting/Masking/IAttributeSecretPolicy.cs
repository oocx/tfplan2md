namespace Oocx.TfPlan2Md.Reporting.Masking;

/// <summary>
/// Says which attribute values a provider always hides, even when Terraform does not mark them sensitive, such as the
/// value of an Azure DevOps secret variable.
/// </summary>
/// <remarks>
/// The markdown report applies these rules inside its provider views. The HTML report has no provider views yet, so it
/// asks this policy for every attribute row it shows; a value the policy names never reaches the document (R7).
/// Related feature: docs/features/171-html-output/specification.md (R7).
/// </remarks>
internal interface IAttributeSecretPolicy
{
    /// <summary>
    /// Returns whether the value of <paramref name="attribute"/> must be hidden.
    /// </summary>
    /// <param name="change">The resource the attribute belongs to.</param>
    /// <param name="attribute">The attribute row.</param>
    /// <returns><c>true</c> when the value must show as <c>(sensitive)</c>.</returns>
    bool IsSecret(ResourceChangeModel change, AttributeChangeModel attribute);
}
