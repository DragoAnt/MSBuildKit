namespace DragoAnt.Build.Sdk.Tool;

/// <summary>Folders read whole, never through a link: what is behind one belongs to another folder.</summary>
internal static class Tree
{
    /// <summary>A symbolic link, or a Windows junction.</summary>
    public static bool IsLink(FileSystemInfo entry) => entry.LinkTarget != null || entry is DirectoryInfo { Exists: true } && entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>Every file below a folder, and every link as one entry.</summary>
    public static IEnumerable<FileSystemInfo> Entries(string dir)
    {
        foreach (var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            if (entry is DirectoryInfo && !IsLink(entry)) foreach (var inner in Entries(entry.FullName)) yield return inner;
            else yield return entry;
    }

    /// <summary>The files of a folder the tool packs, compares or rewrites: a link in it would do so to what it names.</summary>
    public static IEnumerable<string> Files(string dir) => Entries(dir).Select(e => !IsLink(e) ? e.FullName
        : throw new ConfigException($"{Config.Normal(e.FullName)} is a link: put the files themselves there"));
}
