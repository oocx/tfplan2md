namespace Oocx.TfPlan2Md.Reporting.Links;

/// <summary>
/// Reads references of the Terraform configuration, such as <c>module.net.azurerm_subnet.app["a.b"].id</c>.
/// </summary>
internal static class TerraformReference
{
    /// <summary>
    /// Splits a reference at the dots outside index brackets and quotes.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The segments.</returns>
    internal static List<string> Segments(string reference)
    {
        var segments = new List<string>();
        var depth = 0;
        var quoted = false;
        var start = 0;
        for (var index = 0; index < reference.Length; index++)
        {
            var character = reference[index];
            if (character == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && character == '[')
            {
                depth++;
            }
            else if (!quoted && character == ']')
            {
                depth--;
            }
            else if (!quoted && depth == 0 && character == '.')
            {
                segments.Add(reference[start..index]);
                start = index + 1;
            }
        }

        segments.Add(reference[start..]);
        return segments;
    }
}
