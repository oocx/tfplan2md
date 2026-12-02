using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Writes element names in Terraform's key form, for example <c>["app-private-http"]</c>, so a name-matched list
/// element can be identified in an attribute path.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 1),
/// docs/adr-012-name-keyed-attribute-paths.md.
/// </summary>
internal static class TerraformKeyPath
{
    /// <summary>
    /// Formats an element name as a Terraform key segment. Quotes, backslashes, control characters and template
    /// sequences are escaped, so the key cannot end early or be confused with another segment.
    /// </summary>
    /// <param name="name">The raw element name.</param>
    /// <returns>The key segment including brackets and quotes.</returns>
    internal static string FormatKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var builder = new StringBuilder(name.Length + 4);
        builder.Append("[\"");
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            var next = index + 1 < name.Length ? name[index + 1] : '\0';
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '$' when next == '{':
                    builder.Append("$$");
                    break;
                case '%' when next == '{':
                    builder.Append("%%");
                    break;
                default:
                    if (char.IsControl(character) && character < ' ')
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append("\"]");
        return builder.ToString();
    }
}
