namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Thrown when a <c>--drift-ignore-file</c> cannot be read or is not a valid rules file. The message names the file
/// and the first problem, and the run fails without writing a report.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Errors).
/// </summary>
public class DriftIgnoreFileException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DriftIgnoreFileException"/> class.
    /// </summary>
    public DriftIgnoreFileException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DriftIgnoreFileException"/> class with a message.
    /// </summary>
    /// <param name="message">The message naming the file and the problem.</param>
    public DriftIgnoreFileException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DriftIgnoreFileException"/> class with a message and the cause.
    /// </summary>
    /// <param name="message">The message naming the file and the problem.</param>
    /// <param name="innerException">The exception that caused the failure.</param>
    public DriftIgnoreFileException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
