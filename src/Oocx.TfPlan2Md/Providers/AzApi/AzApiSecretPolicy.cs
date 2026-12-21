using System;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzApi;

/// <summary>
/// Hides every value of the AzAPI attributes that exist only to hold secrets, <c>sensitive_body</c> and
/// <c>sensitive_output</c>, also where a plan lacks Terraform's own mark.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (R7).
/// </remarks>
internal sealed class AzApiSecretPolicy : IAttributeSecretPolicy
{
    /// <summary>The attribute with the write-only part of the request body.</summary>
    internal const string SensitiveBody = "sensitive_body";

    /// <summary>The attribute with the sensitive part of the response.</summary>
    internal const string SensitiveOutput = "sensitive_output";

    /// <inheritdoc />
    public bool IsSecret(ResourceChangeModel change, AttributeChangeModel attribute)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(attribute);
        return change.Type.StartsWith("azapi_", StringComparison.Ordinal)
            && (AzApiAttributeOwnership.MatchesPathPrefix(attribute.SourcePath, SensitiveBody)
                || AzApiAttributeOwnership.MatchesPathPrefix(attribute.SourcePath, SensitiveOutput));
    }
}
