using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>Persists opaque backup blobs. Implemented by the filesystem in production.</summary>
public interface IBlobStore
{
    Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken = default);
    Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken = default);
    bool Exists(string path);
    string Combine(string relativeName);
}

/// <summary>One captured registry value inside a backup manifest.</summary>
public sealed record BackupEntry
{
    public required RegistryHive Hive { get; init; }
    public required RegistryViewKind View { get; init; }
    public required string KeyPath { get; init; }
    public required string ValueName { get; init; }
    public required bool Existed { get; init; }
    public string? Value { get; init; }
}

/// <summary>Serializable backup document with an integrity hash over its entries.</summary>
public sealed record BackupManifest
{
    public required string OperationId { get; init; }
    public required DateTimeOffset CapturedAt { get; init; }
    public required IReadOnlyList<BackupEntry> Entries { get; init; }
    public required string ContentHash { get; init; }
}

/// <summary>
/// Captures the exact before-state of every value a mutation will touch, persists it
/// with an integrity hash, and can restore it byte-for-byte. Capture reads live values
/// through the gateway, so the backup reflects reality at capture time, not the plan's
/// assumptions.
/// </summary>
public sealed class RegistryBackupStore : IBackupStore
{
    private readonly IRegistryGateway _registry;
    private readonly IBlobStore _blobs;
    private readonly IClock _clock;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public RegistryBackupStore(IRegistryGateway registry, IBlobStore blobs, IClock clock)
    {
        _registry = registry;
        _blobs = blobs;
        _clock = clock;
    }

    public async Task<string> CaptureAsync(
        string operationId,
        IReadOnlyList<RegistryValueChange> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var entries = new List<BackupEntry>(changes.Count);
        foreach (var change in changes)
        {
            var live = _registry.ReadValue(
                change.Location.Hive, change.Location.View, change.Location.KeyPath, change.ValueName);
            entries.Add(new BackupEntry
            {
                Hive = change.Location.Hive,
                View = change.Location.View,
                KeyPath = change.Location.KeyPath,
                ValueName = change.ValueName,
                Existed = live is not null,
                Value = live
            });
        }

        var hash = ComputeHash(entries);
        var manifest = new BackupManifest
        {
            OperationId = operationId,
            CapturedAt = _clock.UtcNow,
            Entries = entries,
            ContentHash = hash
        };

        var path = _blobs.Combine($"{operationId}.backup.json");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);
        await _blobs.WriteAsync(path, bytes, cancellationToken);
        return path;
    }

    public async Task<bool> VerifyAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        if (!_blobs.Exists(backupPath))
            return false;

        var manifest = await LoadAsync(backupPath, cancellationToken);
        if (manifest is null)
            return false;

        var recomputed = ComputeHash(manifest.Entries);
        return string.Equals(recomputed, manifest.ContentHash, StringComparison.Ordinal);
    }

    public async Task RestoreAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        var manifest = await LoadAsync(backupPath, cancellationToken)
            ?? throw new InvalidOperationException($"Backup not found or unreadable: {backupPath}");

        var recomputed = ComputeHash(manifest.Entries);
        if (!string.Equals(recomputed, manifest.ContentHash, StringComparison.Ordinal))
            throw new InvalidOperationException("Backup integrity hash mismatch; refusing to restore.");

        foreach (var entry in manifest.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Existed)
                _registry.WriteValue(entry.Hive, entry.View, entry.KeyPath, entry.ValueName, entry.Value ?? string.Empty);
            else
                _registry.DeleteValue(entry.Hive, entry.View, entry.KeyPath, entry.ValueName);
        }
    }

    private async Task<BackupManifest?> LoadAsync(string backupPath, CancellationToken ct)
    {
        var bytes = await _blobs.ReadAsync(backupPath, ct);
        if (bytes is null || bytes.Length == 0)
            return null;
        try
        {
            return JsonSerializer.Deserialize<BackupManifest>(bytes, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ComputeHash(IReadOnlyList<BackupEntry> entries)
    {
        var sb = new StringBuilder();
        foreach (var e in entries.OrderBy(e => e.KeyPath, StringComparer.Ordinal)
                                  .ThenBy(e => e.ValueName, StringComparer.Ordinal)
                                  .ThenBy(e => e.View))
        {
            sb.Append(e.Hive).Append('|')
              .Append(e.View).Append('|')
              .Append(e.KeyPath).Append('|')
              .Append(e.ValueName).Append('|')
              .Append(e.Existed ? "1" : "0").Append('|')
              .Append(e.Value ?? "").Append('\n');
        }
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
