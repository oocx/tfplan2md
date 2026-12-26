namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Exception thrown when CLI parsing fails.
/// </summary>
public class CliParseException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class.
    /// </summary>
    public CliParseException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public CliParseException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CliParseException"/> class with a specified error message and inner exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of this exception.</param>
    public CliParseException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
