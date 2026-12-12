namespace Oocx.TfPlan2Md.Parsing;

/// <summary>Reads one value. The reader is positioned on its first token.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="reader">The reader.</param>
/// <returns>The value.</returns>
internal delegate T JsonValueReader<out T>(ref JsonBindingReader reader);

/// <summary>Reads one property and returns the record with the new value.</summary>
/// <typeparam name="T">The type of the record.</typeparam>
/// <param name="reader">The reader, positioned on the first token of the property value.</param>
/// <param name="record">The record as read so far.</param>
/// <returns>A changed copy of the record.</returns>
internal delegate T JsonPropertyReader<T>(ref JsonBindingReader reader, T record);

/// <summary>
/// Describes how a JSON object becomes a record.
/// </summary>
/// <typeparam name="T">The type of the record.</typeparam>
/// <param name="typeName">
/// The full name of the type, for error messages. It is a text because trimming may remove the name of the type itself.
/// </param>
/// <param name="empty">The result for an object without properties. It is never changed, so one instance is enough.</param>
/// <param name="nameComparer">How property names are compared.</param>
internal sealed class JsonRecordBinding<T>(string typeName, T empty, StringComparer nameComparer)
    where T : class
{
    /// <summary>
    /// The readers by property name. A dictionary of the exact delegate type would add 7 KB per record type to the native
    /// binary (docs/adr-015-size-sensitive-framework-features.md).
    /// </summary>
    private readonly Dictionary<string, Delegate> _properties = new(nameComparer);

    /// <summary>Gets the full name of the type, for error messages.</summary>
    internal string TypeName { get; } = typeName;

    /// <summary>Gets the result for an object without properties.</summary>
    internal T Empty { get; } = empty;

    /// <summary>
    /// Sets the reader of a property. Properties without a reader are ignored.
    /// </summary>
    /// <param name="name">The property name.</param>
    internal JsonPropertyReader<T> this[string name]
    {
        init => _properties[name] = value;
    }

    /// <summary>
    /// Gets the reader of a property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>The reader, or <c>null</c> when the property is ignored.</returns>
    internal JsonPropertyReader<T>? Find(string name)
        => _properties.TryGetValue(name, out var reader) ? (JsonPropertyReader<T>)reader : null;
}
