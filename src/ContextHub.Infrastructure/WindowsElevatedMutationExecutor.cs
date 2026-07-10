using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Text.Json;
using ContextHub.Application;
using ContextHub.Domain;

namespace ContextHub.Infrastructure;

/// <summary>
/// A registry mutation executor that supports elevation.
/// If changes only touch HKCU or the current process is already elevated, it runs
/// them directly via the direct executor. Otherwise, it delegates the change set to
/// ContextHub.ElevatedHelper.exe running with elevated privileges (UAC prompt).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsElevatedMutationExecutor : IRegistryMutationExecutor
{
    private readonly ISystemInfoProvider _systemInfo;
    private readonly IRegistryMutationExecutor _directExecutor;
    private readonly string _helperExePath;

    public WindowsElevatedMutationExecutor(
        ISystemInfoProvider systemInfo,
        IRegistryMutationExecutor directExecutor,
        string? helperExePath = null)
    {
        _systemInfo = systemInfo;
        _directExecutor = directExecutor;
        _helperExePath = helperExePath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ContextHub.ElevatedHelper.exe");
    }

    public async Task ApplyAsync(
        IReadOnlyList<RegistryValueChange> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        // 1. Check if we need elevation (i.e. we are not elevated AND any changes touch HKLM or HKCR).
        bool requiresElevation = changes.Any(c => c.Location.Hive is RegistryHive.LocalMachine or RegistryHive.ClassesRoot);
        if (_systemInfo.IsElevated || !requiresElevation)
        {
            await _directExecutor.ApplyAsync(changes, cancellationToken);
            return;
        }

        // 2. Delegate to the elevated helper via out-of-process execution.
        var operationId = Guid.NewGuid().ToString("N");
        var request = new ElevatedRequest
        {
            OperationId = operationId,
            Changes = changes
        };

        var tempDir = Path.Combine(Path.GetTempPath(), "ContextHub");
        Directory.CreateDirectory(tempDir);

        var requestFile = Path.Combine(tempDir, $"{operationId}_req.json");
        var responseFile = Path.Combine(tempDir, $"{operationId}_resp.json");

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var requestBytes = JsonSerializer.SerializeToUtf8Bytes(request, options);
            await File.WriteAllBytesAsync(requestFile, requestBytes, cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = _helperExePath,
                Arguments = $"\"{requestFile}\" \"{responseFile}\"",
                Verb = "runas", // Triggers Windows UAC prompt
                UseShellExecute = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            using var process = Process.Start(startInfo);
            if (process is null)
                throw new InvalidOperationException("Failed to launch the elevated helper process (UAC might have been cancelled).");

            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                string? error = null;
                if (File.Exists(responseFile))
                {
                    try
                    {
                        var responseBytes = await File.ReadAllBytesAsync(responseFile, cancellationToken);
                        var response = JsonSerializer.Deserialize<ElevatedResponse>(responseBytes, options);
                        error = response?.Error;
                    }
                    catch { /* ignore parsing errors on failure */ }
                }
                throw new InvalidOperationException(error ?? $"Elevated helper exited with code {process.ExitCode}.");
            }

            if (!File.Exists(responseFile))
                throw new FileNotFoundException("Elevated helper did not produce a response file.");

            var responseBytesRead = await File.ReadAllBytesAsync(responseFile, cancellationToken);
            var responseObj = JsonSerializer.Deserialize<ElevatedResponse>(responseBytesRead, options)
                ?? throw new InvalidOperationException("Elevated helper response could not be parsed.");

            if (!responseObj.Success)
                throw new InvalidOperationException(responseObj.Error ?? "Elevated helper failed to apply changes.");
        }
        finally
        {
            // Clean up temporary request and response files.
            try { if (File.Exists(requestFile)) File.Delete(requestFile); } catch { }
            try { if (File.Exists(responseFile)) File.Delete(responseFile); } catch { }
        }
    }

    public Task<string?> ReadValueAsync(
        SourceLocation location,
        string valueName,
        CancellationToken cancellationToken = default)
    {
        // Read operations do not require elevation.
        return _directExecutor.ReadValueAsync(location, valueName, cancellationToken);
    }
}
