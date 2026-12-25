using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The folder moves of migration.yml, at the repository root and at every nested build root (a folder with a tracked
/// global.json): git mv for tracked files, a plain move for the rest. A link moves as the one entry it is. What cannot
/// move stays, a conflict: another file is at the new place, or a link would name something else from there. An identical
/// file is dropped. A tracked link to a moved folder's parent gets one to its new place.
/// </summary>
internal static class MigrateFolders
{
    public static (int Conflicts, List<string> Notes) Move(string root, Migration m, bool dryRun)
    {
        var notes = new List<string>();
        var conflicts = 0;
        var index = Lines(root, "ls-files", "-s", "-z").Select(l => (Link: l.StartsWith("120000", StringComparison.Ordinal), File: l[(l.IndexOf('\t') + 1)..])).ToLookup(l => l.File, l => l.Link);
        var tracked = index.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        var roots = tracked.Where(f => Path.GetFileName(f) == "global.json" && !Behind(root, f)).Select(f => f[..^"global.json".Length]).Append("").Distinct().Order(StringComparer.Ordinal).ToList();

        // Git without symbolic links checks a link out as a file that holds its target.
        string? LinkOf(string file) => new FileInfo(Path.Combine(root, file)) is var f && f.LinkTarget is { } t ? t : index[file].Contains(true) && f.Exists ? File.ReadAllText(f.FullName) : null;
        void Conflict(string what)
        {
            notes.Add($"conflict: {what}: left in place");
            conflicts++;
        }
        // The path a link names, once every folder has moved.
        bool SameFrom(string from, string to, string link)
        {
            string Named(string at) => Path.GetFullPath(Path.Combine(root, Path.GetDirectoryName(at)!, link)).TrimEnd(Path.DirectorySeparatorChar);
            var now = Config.Normal(Path.GetRelativePath(root, Named(from)));
            var later = roots.SelectMany(r => m.Folders.Select(f => Place(r, f, now))).FirstOrDefault(p => p != null);
            return Named(to) == (later == null ? Named(from) : Path.GetFullPath(Path.Combine(root, later)));
        }
        void One(string from, string to)
        {
            var (source, target) = (Path.Combine(root, from), Path.Combine(root, to));
            var link = LinkOf(from);
            try
            {
                if (Behind(root, to)) Conflict($"{from}: {Path.GetDirectoryName(to)!.Replace('\\', '/')}/ is behind a link");
                else if (Path.Exists(target) || LinkOf(to) != null)
                {
                    if (link != LinkOf(to) || link == null && !(File.Exists(target) && File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(target))))
                    {
                        Conflict($"{from} differs from {to}");
                        return;
                    }
                    if (!dryRun)
                    {
                        if (tracked.Contains(from)) Migrate.Git(root, "rm", "-q", "--", from);
                        Delete(source);
                    }
                    notes.Add($"drop: {from} (same as {to})");
                }
                else if (link != null && !SameFrom(from, to, link)) Conflict($"{from}, a link to {link}, names another place from {to}");
                else
                {
                    if (!dryRun)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (tracked.Contains(from)) Migrate.Git(root, "mv", "-k", "--", from, to);
                        if (Directory.Exists(source)) Directory.Move(source, target);
                        else if (File.Exists(source) || LinkOf(from) != null) File.Move(source, target);
                    }
                    notes.Add($"move: {from} -> {to}");
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Conflict($"{from} -> {to}: {e.Message.Trim()}"); }
        }
        foreach (var r in roots)
        {
            var moved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var folder in m.Folders)
            {
                var top = r + folder.Old.Split('/')[0];
                if (IsLink(Path.Combine(root, top))) continue;
                foreach (var (file, to) in Entries(root, top).Select(f => (f, Place(r, folder, f))).Where(f => f.Item2 != null && !moved.Contains(f.f)).ToList())
                {
                    moved.Add(file);
                    One(file, to!);
                }
            }
            foreach (var top in m.Folders.Select(f => f.Old.Split('/')[0]).Distinct())
            {
                if (IsLink(Path.Combine(root, r + top))) continue;
                if (!m.Vendored.Contains(top) && m.Folders.Any(f => f.Old.StartsWith(top + "/", StringComparison.Ordinal)))
                    foreach (var file in Entries(root, r + top).Where(f => !moved.Contains(f))) notes.Add($"left: {file}: the SDK reads no such file: move or delete it by hand");
                if (!dryRun) foreach (var f in m.Folders.Where(f => f.Old.Split('/')[0] == top)) RemoveEmpty(Path.Combine(root, r + (f.Old.Contains('*') ? f.Old[..f.Old.IndexOf('*')].TrimEnd('/') : f.Old)));
                if (!dryRun && Directory.Exists(Path.Combine(root, r + top)) && !Directory.EnumerateFileSystemEntries(Path.Combine(root, r + top)).Any()) Directory.Delete(Path.Combine(root, r + top));
            }
        }
        Links(root, m, dryRun, tracked, notes);
        return (conflicts, notes);
    }

    /// <summary>The new path of a path in a moved folder of a build root, or null.</summary>
    static string? Place(string r, (string Old, string New) folder, string path)
    {
        var match = Regex.Match(path, "^" + Regex.Escape(r + folder.Old).Replace(@"\*", "(?<any>[^/]+)") + (folder.Old.Contains('*') ? "$" : "(?<rest>/.*)?$"), RegexOptions.Singleline);
        return match.Success ? r + folder.New.Replace("*", match.Groups["any"].Value) + match.Groups["rest"].Value : null;
    }

    static void Links(string root, Migration m, bool dryRun, HashSet<string> tracked, List<string> notes)
    {
        var tops = m.Folders.Select(f => (Old: f.Old.Split('/')[0], New: f.New.Split('/')[0])).Where(t => t.Old != t.New).Distinct().ToList();
        foreach (var line in Lines(root, "ls-files", "-s", "-z").Where(l => l.StartsWith("120000", StringComparison.Ordinal)))
        {
            var link = line[(line.IndexOf('\t') + 1)..];
            var target = Migrate.Git(root, "cat-file", "-p", ":" + link).Out;
            if (tops.FirstOrDefault(t => Path.GetFileName(link) == t.Old && (target == t.Old || target.EndsWith("/" + t.Old, StringComparison.Ordinal))) is not { Old: not null } top) continue;
            var dir = link[..^top.Old.Length];
            var now = dir + top.New;
            var to = target[..^top.Old.Length] + top.New;
            var folder = Path.GetFullPath(Path.Combine(root, dir, target[..^top.Old.Length]));
            if (tracked.Contains(now) || Directory.Exists(Path.Combine(root, now))) continue;
            if (!Directory.Exists(Path.Combine(folder, top.New)) && !(dryRun && m.Folders.Any(f => f.Old.StartsWith(top.Old + "/", StringComparison.Ordinal) && Directory.Exists(Path.Combine(folder, f.Old))))) continue;
            notes.Add($"link: {now} -> {to}");
            if (dryRun) continue;
            var sha = Migrate.Git(root, to, ["hash-object", "-w", "--stdin"]).Out.Trim();
            Migrate.Git(root, "update-index", "--add", "--cacheinfo", $"120000,{sha},{now}");
            Migrate.Git(root, "checkout", "--", now);
            // The old link goes with the folder it named.
            if (Directory.Exists(Path.Combine(folder, top.Old))) continue;
            Migrate.Git(root, "rm", "-q", "--cached", "--", link);
            Delete(Path.Combine(root, link));
        }
    }

    static IEnumerable<string> Lines(string root, params string[] args) => Migrate.Git(root, args).Out.Split('\0', StringSplitOptions.RemoveEmptyEntries);

    static bool IsLink(string path) => Tree.IsLink(new DirectoryInfo(path));

    /// <summary>True when a folder above the path is a link, so a write to the path would leave the repository.</summary>
    internal static bool Behind(string root, string path)
    {
        for (var d = Path.GetDirectoryName(path); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
            if (IsLink(Path.Combine(root, d))) return true;
        return false;
    }

    static IEnumerable<string> Entries(string root, string dir) => !Directory.Exists(Path.Combine(root, dir)) ? []
        : Tree.Entries(Path.Combine(root, dir)).Select(f => Config.Normal(Path.GetRelativePath(root, f.FullName))).Order(StringComparer.Ordinal);

    /// <summary>Deletes a file or a link, never what the link names.</summary>
    static void Delete(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path);
        else if (new FileInfo(path) is var f && (f.LinkTarget != null || f.Exists))
        {
            if (f.LinkTarget == null) f.Attributes = FileAttributes.Normal;
            f.Delete();
        }
    }

    static void RemoveEmpty(string dir)
    {
        if (!Directory.Exists(dir) || IsLink(dir)) return;
        foreach (var d in Directory.EnumerateDirectories(dir)) RemoveEmpty(d);
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }
}
