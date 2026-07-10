using System.Security.Cryptography;
using System.Text;

namespace ContextHub.Domain;

/// <summary>
/// Computes a deterministic, stable identity for a menu source. The identity is
/// derived solely from provenance (hive, view, key path, CLSID, source kind) so
/// that the same registry entry always yields the same id across scans and runs.
/// </summary>
public static class SourceIdentity
{
    /// <summary>
    /// Produces a lowercase hex SHA-256 identity. Registry key paths are compared
    /// case-insensitively (Windows registry semantics), so the path is uppercased
    /// before hashing to keep the id stable regardless of casing differences.
    /// </summary>
    public static string Compute(SourceLocation location, SourceKind kind)
    {
        ArgumentNullException.ThrowIfNull(location);

        var normalizedKey = location.KeyPath.Trim().TrimEnd('\\').ToUpperInvariant();
        var normalizedClsid = (location.Clsid ?? string.Empty).Trim().ToUpperInvariant();

        var seed = string.Join(
            '\u001f',
            kind.ToString(),
            location.Hive.ToString(),
            location.View.ToString(),
            normalizedKey,
            normalizedClsid);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
