using ContextHub.Application;

namespace ContextHub.Infrastructure;

/// <summary>
/// Filesystem-backed backup blob store. Backups live under a user-local directory.
/// Writes are atomic (temp file + move) so a crash mid-write cannot corrupt an
/// existing backup artifact.
/// </summary>
public sealed class FileBlobStore : IBlobStore
{
    private readonly string _root;

    public FileBlobStore(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    /// <summary>Default location: %LOCALAPPDATA%\ContextHub\backups.</summary>
    public static FileBlobStore CreateDefault()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new FileBlobStore(Path.Combine(baseDir, "ContextHub", "backups"));
    }

    public string Combine(string relativeName) => Path.Combine(_root, relativeName);

    public bool Exists(string path) => File.Exists(path);

    public async Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, content, cancellationToken);
        // Atomic replace on the same volume.
        File.Move(temp, path, overwrite: true);
    }

    public async Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
            return null;
        return await File.ReadAllBytesAsync(path, cancellationToken);
    }
}
