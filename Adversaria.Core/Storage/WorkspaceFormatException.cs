namespace Adversaria.Core.Storage;

/// <summary>Thrown when a file is not a readable <c>.adversaria</c> workspace.</summary>
public sealed class WorkspaceFormatException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    public WorkspaceFormatException(string message)
        : base(message) { }

    /// <summary>Creates the exception with a message and the underlying error.</summary>
    public WorkspaceFormatException(string message, Exception inner)
        : base(message, inner) { }
}
