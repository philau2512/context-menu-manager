namespace ContextHub.Domain;

/// <summary>
/// The command a static registry menu entry invokes. Raw strings are treated as
/// data only and are never executed by scan or preview code.
/// </summary>
public sealed record MenuCommand
{
    /// <summary>Raw command line as stored in the registry (may contain %1, %V, etc.).</summary>
    public required string RawCommandLine { get; init; }

    /// <summary>Best-effort parsed executable path. Null if the command could not be parsed.</summary>
    public string? Executable { get; init; }

    /// <summary>Best-effort parsed argument string.</summary>
    public string? Arguments { get; init; }

    /// <summary>Shell verb, e.g. "open", "runas".</summary>
    public string? Verb { get; init; }
}
