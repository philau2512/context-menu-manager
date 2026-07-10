namespace ContextHub.Application;

/// <summary>
/// Best-effort splitter for a Windows shell command line into an executable and
/// its arguments. Handles a leading quoted path and a leading bare path. This is
/// display/analysis only; the raw command is never executed.
/// </summary>
public static class CommandLineParser
{
    public static (string? Executable, string? Arguments) Parse(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return (null, null);

        var text = commandLine.Trim();

        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
                return (null, null); // unterminated quote -> unparseable
            var exe = text.Substring(1, end - 1);
            var args = text[(end + 1)..].Trim();
            return (NullIfEmpty(exe), NullIfEmpty(args));
        }

        var firstSpace = text.IndexOf(' ');
        if (firstSpace < 0)
            return (NullIfEmpty(text), null);

        var executable = text[..firstSpace];
        var arguments = text[(firstSpace + 1)..].Trim();
        return (NullIfEmpty(executable), NullIfEmpty(arguments));
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
