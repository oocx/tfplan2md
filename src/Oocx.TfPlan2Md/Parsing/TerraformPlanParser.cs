using System.Text;
using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Parses Terraform plan JSON into strongly-typed objects.
/// </summary>
public class TerraformPlanParser
{
    /// <summary>
    /// Parses a Terraform plan from a JSON string.
    /// </summary>
    /// <param name="json">The JSON string representing the Terraform plan.</param>
    /// <returns>The parsed Terraform plan.</returns>
    /// <exception cref="TerraformPlanParseException">Thrown when parsing fails.</exception>
    public TerraformPlan Parse(string json)
    {
        if (json is null)
        {
            throw new TerraformPlanParseException("Input JSON string cannot be null.");
        }

        return Parse(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>
    /// Parses a Terraform plan from a stream asynchronously.
    /// </summary>
    /// <param name="stream">The stream containing the Terraform plan JSON.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The parsed Terraform plan.</returns>
    /// <exception cref="TerraformPlanParseException">Thrown when parsing fails.</exception>
    public async Task<TerraformPlan> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        if (stream is null)
        {
            throw new TerraformPlanParseException("Input stream cannot be null.");
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var json = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        return Parse(json.StartsWith(Encoding.UTF8.Preamble) ? json[Encoding.UTF8.Preamble.Length..] : json);
    }

    /// <summary>
    /// Parses a Terraform plan from UTF-8 text.
    /// </summary>
    /// <param name="json">The text without a byte order mark.</param>
    /// <returns>The parsed Terraform plan.</returns>
    /// <exception cref="TerraformPlanParseException">Thrown when parsing fails.</exception>
    private static TerraformPlan Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var plan = TerraformPlanReader.Read(json) ?? throw new TerraformPlanParseException("Deserialization returned null.");
            return TerraformPlanRecognizer.EnsureResourceChanges(plan);
        }
        catch (JsonException ex)
        {
            throw new TerraformPlanParseException($"Failed to parse Terraform plan JSON: {ex.Message}", ex);
        }
    }
}
