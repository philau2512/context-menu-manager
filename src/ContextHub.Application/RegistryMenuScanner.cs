using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Discovers classic static shell verbs by walking the configured scan roots via
/// <see cref="IRegistryGateway"/>. Pure with respect to I/O: it never loads shell
/// DLLs and never executes commands. A malformed key produces a low-confidence
/// entry with warnings rather than crashing the scan.
/// </summary>
public sealed class RegistryMenuScanner : IMenuSourceScanner
{
    private readonly IRegistryGateway _registry;
    private readonly ISystemInfoProvider _system;
    private readonly IClock _clock;
    private readonly IReadOnlyList<ScanRoot> _roots;
    private readonly IIndirectStringResolver? _indirectStrings;

    public RegistryMenuScanner(
        IRegistryGateway registry,
        ISystemInfoProvider system,
        IClock clock,
        IReadOnlyList<ScanRoot>? roots = null,
        IIndirectStringResolver? indirectStrings = null)
    {
        _registry = registry;
        _system = system;
        _clock = clock;
        _roots = roots ?? ScanRoots.Default();
        _indirectStrings = indirectStrings;
    }

    public Task<RegistrySnapshot> ScanAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<ContextMenuItem>();
        var warnings = new List<string>();
        var partial = false;

        foreach (var root in _roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!_registry.KeyExists(root.Hive, root.View, root.ShellKeyPath))
                    continue;

                foreach (var verb in _registry.GetSubKeyNames(root.Hive, root.View, root.ShellKeyPath))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var discovered = ReadVerb(root, verb, warnings);
                    if (discovered is not null)
                        items.Add(MenuItemNormalizer.Normalize(discovered));
                }
            }
            catch (UnauthorizedAccessException)
            {
                partial = true;
                warnings.Add($"Access denied reading {root.Hive}\\{root.ShellKeyPath}; results are partial.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                partial = true;
                warnings.Add($"Error reading {root.Hive}\\{root.ShellKeyPath}: {ex.Message}");
            }
        }

        var snapshot = new RegistrySnapshot
        {
            CapturedAt = _clock.UtcNow,
            OsBuild = _system.OsBuild,
            Architecture = _system.Architecture,
            Items = items,
            IsPartial = partial,
            ScanWarnings = warnings
        };
        return Task.FromResult(snapshot);
    }

    private DiscoveredSource? ReadVerb(ScanRoot root, string verb, List<string> warnings)
    {
        var verbKey = $"{root.ShellKeyPath}\\{verb}";
        var commandKey = $"{verbKey}\\command";
        var localWarnings = new List<string>();
        var confidence = ParseConfidence.High;

        // Display name: prefer MUIVerb, then default value, then the key name.
        var muiVerb = _registry.ReadValue(root.Hive, root.View, verbKey, "MUIVerb");
        var defaultLabel = _registry.ReadValue(root.Hive, root.View, verbKey, string.Empty);
        var rawDisplay = FirstNonEmpty(muiVerb, defaultLabel) ?? verb;

        // Labels are often localized indirect strings like "@shell32.dll,-8506".
        // Resolve them to real text; fall back to the raw value, then the key name.
        var display = rawDisplay;
        if (rawDisplay.StartsWith('@') && _indirectStrings is not null)
        {
            var resolved = _indirectStrings.Resolve(rawDisplay);
            if (!string.IsNullOrWhiteSpace(resolved))
                display = resolved;
            else if (rawDisplay == (muiVerb ?? defaultLabel))
                display = verb; // unresolved indirect string: show the key name instead of "@dll,-id"
        }

        var icon = _registry.ReadValue(root.Hive, root.View, verbKey, "Icon");
        var position = _registry.ReadValue(root.Hive, root.View, verbKey, "Position");

        // Explorer draws dividers from SeparatorBefore/After values or CommandFlags bits
        // ECF_SEPARATORBEFORE (0x20) / ECF_SEPARATORAFTER (0x40).
        var sepBeforeVal = _registry.ReadValue(root.Hive, root.View, verbKey, "SeparatorBefore");
        var sepAfterVal = _registry.ReadValue(root.Hive, root.View, verbKey, "SeparatorAfter");
        var commandFlags = ParseCommandFlags(_registry.ReadValue(root.Hive, root.View, verbKey, "CommandFlags"));
        var separatorBefore = sepBeforeVal is not null || (commandFlags & 0x20) != 0;
        var separatorAfter = sepAfterVal is not null || (commandFlags & 0x40) != 0;

        // Disabled if the reversible LegacyDisable marker is present.
        var disableMarker = _registry.ReadValue(root.Hive, root.View, verbKey, MutationPlanner.DisableMarkerValue);
        var state = disableMarker is null ? MenuState.Enabled : MenuState.Disabled;

        MenuCommand? command = null;
        var rawCommand = _registry.KeyExists(root.Hive, root.View, commandKey)
            ? _registry.ReadValue(root.Hive, root.View, commandKey, string.Empty)
            : null;

        if (!string.IsNullOrWhiteSpace(rawCommand))
        {
            var (exe, args) = CommandLineParser.Parse(rawCommand);
            if (exe is null)
            {
                confidence = ParseConfidence.Low;
                localWarnings.Add("Command line could not be parsed into an executable.");
            }
            command = new MenuCommand
            {
                RawCommandLine = rawCommand,
                Executable = exe,
                Arguments = args,
                Verb = verb
            };
        }
        else
        {
            // No direct command: could be a submenu/ExtendedSubCommandsKey or delegate.
            // We still surface it, but with medium confidence and mutation still allowed
            // only via the standard disable marker.
            confidence = ParseConfidence.Medium;
            localWarnings.Add("No command subkey found; entry may be a submenu or delegate.");
        }

        if (localWarnings.Count > 0)
            warnings.AddRange(localWarnings.Select(w => $"{root.Hive}\\{verbKey}: {w}"));

        return new DiscoveredSource
        {
            DisplayName = display,
            Targets = root.Target,
            Kind = SourceKind.StaticRegistryCommand,
            Location = new SourceLocation
            {
                Hive = root.Hive,
                View = root.View,
                KeyPath = verbKey
            },
            Command = command,
            State = state,
            Trust = TrustLevel.Unknown,
            IconReference = icon,
            SeparatorBefore = separatorBefore,
            SeparatorAfter = separatorAfter,
            Position = position,
            Confidence = confidence,
            Warnings = localWarnings
        };
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    /// <summary>Parses a CommandFlags value which may be decimal or 0x-prefixed hex.</summary>
    private static long ParseCommandFlags(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return 0;
        raw = raw.Trim();
        try
        {
            if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return Convert.ToInt64(raw[2..], 16);
            return long.TryParse(raw, out var dec) ? dec : 0;
        }
        catch
        {
            return 0;
        }
    }
}
