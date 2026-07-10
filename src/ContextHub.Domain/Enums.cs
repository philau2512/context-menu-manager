namespace ContextHub.Domain;

/// <summary>Windows registry hive a menu source originates from.</summary>
public enum RegistryHive
{
    ClassesRoot,
    CurrentUser,
    LocalMachine
}

/// <summary>Registry bitness view. 32/64-bit views are independent sources.</summary>
public enum RegistryViewKind
{
    Default,
    Registry32,
    Registry64
}

/// <summary>Where a context menu entry appears in Explorer.</summary>
[Flags]
public enum MenuTarget
{
    None = 0,
    AllFiles = 1 << 0,
    FileExtension = 1 << 1,
    Folder = 1 << 2,
    DirectoryBackground = 1 << 3,
    Drive = 1 << 4,
    Desktop = 1 << 5
}

/// <summary>Underlying technology that produces the menu entry.</summary>
public enum SourceKind
{
    StaticRegistryCommand,
    ComShellExtension,
    ExplorerCommand,
    Unknown
}

/// <summary>Enable/disable state of a menu entry.</summary>
public enum MenuState
{
    Enabled,
    Disabled,
    Unsupported,
    Unknown
}

/// <summary>Signature/trust classification. Informational only.</summary>
public enum TrustLevel
{
    MicrosoftSigned,
    Signed,
    Unsigned,
    Unknown
}

/// <summary>Confidence that the source was parsed correctly.</summary>
public enum ParseConfidence
{
    High,
    Medium,
    Low
}
