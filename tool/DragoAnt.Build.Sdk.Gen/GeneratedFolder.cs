using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The folder the copy is generated into: gen/ beside the configuration, or the one generated-folder names. A folder
/// with a name of the company's own may look like sources, so each of its files says that it is generated.
/// </summary>
internal static class GeneratedFolder
{
    public const string Default = "gen";

    static readonly string[] Reserved = [".git", ".github", ".gitlab", ".config", "company", "dist", "site", "bin", "obj"];

    /// <summary>Why a folder cannot have the name, or null; used: the folders whose files the configuration names.</summary>
    public static string? Problem(string name, IEnumerable<string> used, string localFolder)
    {
        if (!Regex.IsMatch(name, @"^\.?[A-Za-z0-9_][A-Za-z0-9_.-]*$") || name.EndsWith('.') || name.Contains("..") || name.Contains("--")
            || Regex.IsMatch(name, @"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)", RegexOptions.IgnoreCase))
            return $"generated-folder '{name}': one plain folder name beside the configuration, '{Default}' by default";
        bool Is(string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
        if (Reserved.Any(Is) || Is(localFolder)) return $"generated-folder '{name}': this folder has another use; choose a name of its own";
        if (used.Any(Is)) return $"generated-folder '{name}': the configuration names a file in it; choose a name of its own";
        return null;
    }

    /// <summary>
    /// Refuses a folder with files of somebody else, or of another configuration; locked: this configuration's lock, fresh:
    /// the files of the copy to write. Files that are already as they would be written are the generator's: a run that
    /// stopped before it wrote the lock left them.
    /// </summary>
    public static void CheckOwner(Config config, LockFile? locked, IReadOnlyDictionary<string, string> fresh, bool force)
    {
        var dir = config.GeneratedPath;
        var name = config.GeneratedFolder;
        if (File.Exists(dir)) throw new ConfigException($"{dir} is a file; the copy needs a folder of that name");
        if (locked?.Folder == name || !Directory.Exists(dir)) return;
        var mine = LockFile.PathOf(config.File);
        var other = LockFile.Hashes(dir).Where(f => fresh.GetValueOrDefault(f.Key) != f.Value).Select(f => f.Key).ToList();
        if (other.Count == 0) return;
        foreach (var lockFile in Directory.EnumerateFiles(config.Directory, "*.lock").Where(f => !string.Equals(f, mine, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
            if (OtherLock(lockFile) is { } l && l.Folder == name)
                throw new ConfigException($"{name}/ was generated from {l.Configuration}, not from {Path.GetFileName(config.File)}; choose another generated-folder, or rename {Path.GetFileName(lockFile)} to {Path.GetFileName(mine)} when the configuration was renamed");
        if (other.FirstOrDefault(f => !fresh.ContainsKey(f)) is { } foreign)
            throw new ConfigException($"{name}/ holds files the generator did not write ({foreign}), and a generated folder is rewritten on every run; choose another generated-folder, or move them away");
        if (!force) throw new ConfigException($"{dir} exists but was not written by this tool (no {Path.GetFileName(mine)}); move it away or pass --force");
    }

    /// <summary>A lock beside the configuration, or null for a .lock file of another tool.</summary>
    static LockFile? OtherLock(string file)
    {
        try { return LockFile.Read(file); }
        catch (ConfigException) { return null; }
    }

    static IEnumerable<string> Files(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Config.Normal(Path.GetRelativePath(dir, f))).Order(StringComparer.Ordinal);

    /// <summary>What changed in a generated folder since it was generated, but for files that are as the new copy (fresh) has them.</summary>
    public static List<LockFile.Difference> Edits(LockFile locked, string dir, IReadOnlyDictionary<string, string>? fresh = null)
    {
        var now = LockFile.Hashes(dir);
        return LockFile.Compare(locked.Files, now).Where(e => fresh == null || !now.TryGetValue(e.Path, out var hash) || fresh.GetValueOrDefault(e.Path) != hash).ToList();
    }

    /// <summary>
    /// Deletes the files of the previous folder its lock lists, and the folders that leaves empty. Returns the files that
    /// stay: the generator did not write them, or something holds them open.
    /// </summary>
    public static List<string> Remove(LockFile locked, string dir)
    {
        foreach (var file in locked.Files.Keys.Select(f => Path.Combine(dir, f)).Where(File.Exists))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            for (var d = Path.GetFullPath(Path.GetDirectoryName(file)!); d.Length >= Path.GetFullPath(dir).Length && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)!) Directory.Delete(d);
        }
        return Directory.Exists(dir) ? Files(dir).ToList() : [];
    }

    /// <summary>
    /// Puts the new copy in the folder's place: copied beside it first, then swapped by two renames and locked, so a file
    /// somebody holds open or a full disk stops the run while the old copy is whole. Returns the old copy's folder when it
    /// cannot be deleted.
    /// </summary>
    public static string? Replace(string stage, string dir, Action writeLock)
    {
        var (fresh, old) = (dir + ".new~", dir + ".old~");
        try
        {
            Delete(fresh);
            Delete(old);
            TemplateRunner.CopyTree(stage, fresh);
            if (Directory.Exists(dir)) Directory.Move(dir, old);
            try { Directory.Move(fresh, dir); }
            catch when (Directory.Exists(old) && !Directory.Exists(dir))
            {
                Directory.Move(old, dir);
                throw;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try { Delete(fresh); }
            catch (Exception left) when (left is IOException or UnauthorizedAccessException) { }
            throw new ConfigException($"{dir} cannot be replaced, and nothing was written: {e.Message} Close what holds a file of it open, then generate again");
        }
        writeLock();
        try { Delete(old); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return old; }
        return null;
    }

    static void Delete(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Where(f => f.IsReadOnly)) f.IsReadOnly = false;
        Directory.Delete(dir, recursive: true);
    }

    static string Statement(Config config) =>
        $"Generated by the SDK generator: {config.GeneratedFolder}/ is rewritten on every run, so do not edit this file. Change the configuration or a company file, then generate.";

    /// <summary>The statement at the top of every file that has none, for a folder with a name of its own.</summary>
    public static void Mark(Config config, string stage)
    {
        if (config.GeneratedFolder == Default) return;
        foreach (var rel in Files(stage).ToList()) Mark(config, stage, rel);
    }

    static void Mark(Config config, string stage, string rel)
    {
        var line = Path.GetExtension(rel) switch
        {
            ".props" or ".targets" or ".csproj" => $"<!-- {Statement(config)} -->\n",
            // A blank line, or PowerShell does not find the script's help below.
            ".ps1" => $"# {Statement(config)}\n\n",
            ".sh" or ".yml" => $"# {Statement(config)}\n",
            // A link definition: no Markdown viewer shows it, and the readme goes into the package.
            ".md" => $"[//]: # ({Statement(config)})\n\n",
            _ => null,
        };
        if (line == null) return;
        var file = Path.Combine(stage, rel);
        var text = Encoding.UTF8.GetString(File.ReadAllBytes(file));
        if (text.Split('\n').Take(5).Any(l => l.Contains("Generated by the SDK generator", StringComparison.Ordinal) || l.Contains("Generated: ", StringComparison.Ordinal))) return;
        // A byte order mark, an XML declaration and a script's first line stay first.
        var at = text.StartsWith('\uFEFF') ? 1 : 0;
        if (string.CompareOrdinal(text, at, "#!", 0, 2) == 0 || string.CompareOrdinal(text, at, "<?xml", 0, 5) == 0) at = text.IndexOf('\n') + 1;
        File.WriteAllBytes(file, Encoding.UTF8.GetBytes(text.Insert(at, line)));
    }
}
