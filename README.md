# ContextHub

![ContextHub Hero](contexthub_hero.png)

A safe, modern Windows context menu manager. Scan, search, preview, back up, and
reversibly enable/disable classic (static registry) context menu entries.

Built with C# / .NET 9 / WinUI 3 in a Clean Architecture + MVVM layout.

## Solution layout

| Project | Responsibility |
|---|---|
| `ContextHub.Domain` | Entities, enums, capability policy, identity hashing. No Windows dependency. |
| `ContextHub.Application` | Use cases, ports, scanning/search, mutation planning, backup, elevation contracts. |
| `ContextHub.Infrastructure` | Windows registry gateway, filesystem backup store, shell refresh, system info. |
| `ContextHub.App` | WinUI 3 desktop UI (dashboard, search, details, simulated preview). |
| `ContextHub.ElevatedHelper` | Separate, admin-only executable for machine-wide (HKLM) writes. |
| `tests/*` | Unit, integration, recovery, and security tests. |

## Build & test

```bash
dotnet build -c Release
dotnet test
```

Requires the .NET 9 SDK and the Windows App SDK. Target platform is Windows 11 x64
(Windows 10 is best-effort).

## Safety model

ContextHub is built so a mistake cannot damage your system:

- **Backup before every change.** Each mutation captures the exact before-state of
  every affected registry value with an integrity hash, and refuses to proceed if
  the backup cannot be verified.
- **Verify then roll back.** After applying a change, the new value is re-read and
  compared to the plan. On any mismatch the backup is restored immediately.
- **Reversible disable.** Disabling an entry sets the well-known `LegacyDisable`
  marker; it never deletes the underlying command. Enabling removes the marker.
- **Optimistic preconditions.** If another program changed the same value, the
  apply is refused rather than clobbering it.
- **Least privilege.** The UI runs non-elevated. Only the separate helper requests
  admin rights, and it only accepts typed operations on allowlisted shell keys.
- **No third-party code loaded.** COM shell extensions are read from registry
  metadata only; their DLLs are never loaded into ContextHub.

## Known limitations (MVP)

- Only **static registry commands** can be enabled/disabled. COM shell extensions
  and `IExplorerCommand` handlers are shown for visibility but are read-only,
  because their menus are generated dynamically by third-party code.
- The preview is a **simulated** approximation of the menu, not a pixel-exact
  Explorer render.
- Rename, reorder, grouping, monitoring, and snapshots are planned for later
  versions.
- Machine-wide (HKLM) changes require the elevated helper and administrator rights.

## Recovery

Backups are stored under `%LOCALAPPDATA%\ContextHub\backups` as JSON manifests with
an integrity hash. If a change ever leaves an entry in an unexpected state, the
matching backup file can be used to restore the original registry values. If an
automatic rollback ever fails, ContextHub keeps the backup and reports it instead
of leaving you without a recovery path.
