using System.Collections.Concurrent;
using ContextHub.Application;

namespace ContextHub.Application.Tests.Fakes;

/// <summary>In-memory blob store with an optional write-fault hook.</summary>
public sealed class InMemoryBlobStore : IBlobStore
{
    private readonly ConcurrentDictionary<string, byte[]> _store = new(StringComparer.OrdinalIgnoreCase);

    public Action<string>? BeforeWrite { get; set; }

    public string Combine(string relativeName) => $"mem://{relativeName}";

    public bool Exists(string path) => _store.ContainsKey(path);

    public Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken = default)
    {
        BeforeWrite?.Invoke(path);
        _store[path] = content;
        return Task.CompletedTask;
    }

    public Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken = default) =>
        Task.FromResult(_store.TryGetValue(path, out var bytes) ? bytes : null);

    /// <summary>Corrupt a stored blob to simulate tampering, for verification tests.</summary>
    public void Corrupt(string path, byte[] replacement) => _store[path] = replacement;
}

/// <summary>Fixed clock for deterministic ids and timestamps.</summary>
public sealed class FixedClock : IClock
{
    public FixedClock(DateTimeOffset now) => UtcNow = now;
    public DateTimeOffset UtcNow { get; set; }
}

/// <summary>Resolves indirect strings from a supplied map; unmapped values return null.</summary>
public sealed class FakeIndirectStringResolver : IIndirectStringResolver
{
    private readonly IReadOnlyDictionary<string, string> _map;
    public FakeIndirectStringResolver(IReadOnlyDictionary<string, string> map) => _map = map;
    public string? Resolve(string? value) =>
        value is not null && _map.TryGetValue(value, out var r) ? r : null;
}

/// <summary>Test system info.</summary>
public sealed class FakeSystemInfo : ISystemInfoProvider
{
    public string OsBuild { get; init; } = "10.0.22621";
    public string Architecture { get; init; } = "X64";
    public bool IsElevated { get; init; }
}

/// <summary>Records shell refresh calls; never touches the real shell.</summary>
public sealed class SpyShellRefreshService : IShellRefreshService
{
    public int NotifyCount { get; private set; }
    public int RestartCount { get; private set; }

    public Task NotifyChangeAsync(CancellationToken cancellationToken = default)
    {
        NotifyCount++;
        return Task.CompletedTask;
    }

    public Task RestartExplorerAsync(CancellationToken cancellationToken = default)
    {
        RestartCount++;
        return Task.CompletedTask;
    }
}
