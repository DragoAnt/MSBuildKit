using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The folder moves of migration.yml, at the repository root and at every nested build root (a folder with a tracked
/// global.json): git mv for tracked files, a plain move for the rest. When the new file is there already, an identical one
/// is dropped and a different one stays: a conflict. A tracked link to a moved folder's parent gets one to its new place.
/// </summary>
internal static class MigrateFolders
{
    public static (int Conflicts, List<string> Notes) Move(string root, Migration m, bool dryRun)
    {
        var notes = new List<string>();
        var conflicts = 0;
        var tracked = Lines(root, "ls-files", "-z").ToHashSet(StringComparer.Ordinal);
        void One(string from, string to)
        {
            var (source, target) = (Path.Combine(root, from), Path.Combine(root, to));
            if (!File.Exists(target))
            {
                notes.Add($"move: {from} -> {to}");
                if (dryRun) return;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (tracked.Contains(from)) Migrate.Git(root, "mv", "-k", "--", from, to);
                if (File.Exists(source)) File.Move(source, target);
            }
            else if (File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(target)))
            {
                notes.Add($"drop: {from} (same as {to})");
                if (dryRun) return;
                if (tracked.Contains(from)) Migrate.Git(root, "rm", "-q", "--", from);
                File.Delete(source);
            }
            else
            {
                notes.Add($"conflict: {from} differs from {to}: left in place");
                conflicts++;
            }
        }
        var roots = tracked.Where(f => Path.GetFileName(f) == "global.json").Select(f => f[..^"global.json".Length]).Append("").Distinct().Order(StringComparer.Ordinal).ToList();
        foreach (var r in roots)
        {
            var moved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (old, now) in m.Folders)
            {
                var top = r + old.Split('/')[0];
                if (IsLink(Path.Combine(root, top))) continue;
                var pattern = new Regex("^" + Regex.Escape(r + old).Replace(@"\*", "([^/]+)") + (old.Contains('*') ? "$" : "/"));
                foreach (var file in Files(root, top).Where(f => pattern.IsMatch(f) && !moved.Contains(f)).ToList())
                {
                    moved.Add(file);
                    One(file, old.Contains('*') ? r + now.Replace("*", pattern.Match(file).Groups[1].Value) : r + now + file[(r + old).Length..]);
                }
            }
            foreach (var top in m.Folders.Select(f => f.Old.Split('/')[0]).Distinct())
            {
                if (IsLink(Path.Combine(root, r + top))) continue;
                if (!m.Vendored.Contains(top) && m.Folders.Any(f => f.Old.StartsWith(top + "/", StringComparison.Ordinal)))
                    foreach (var file in Files(root, r + top).Where(f => !moved.Contains(f))) notes.Add($"left: {file}: the SDK reads no such file: move or delete it by hand");
                if (!dryRun) foreach (var f in m.Folders.Where(f => f.Old.Split('/')[0] == top)) RemoveEmpty(Path.Combine(root, r + (f.Old.Contains('*') ? f.Old[..f.Old.IndexOf('*')].TrimEnd('/') : f.Old)));
                if (!dryRun && Directory.Exists(Path.Combine(root, r + top)) && !Directory.EnumerateFileSystemEntries(Path.Combine(root, r + top)).Any()) Directory.Delete(Path.Combine(root, r + top));
            }
        }
        Links(root, m, dryRun, tracked, notes);
        return (conflicts, notes);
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
            var old = new FileInfo(Path.Combine(root, link));
            if (old.LinkTarget != null && old.Attributes.HasFlag(FileAttributes.Directory)) Directory.Delete(old.FullName);
            else if (old.LinkTarget != null || old.Exists) old.Delete();
        }
    }

    static IEnumerable<string> Lines(string root, params string[] args) => Migrate.Git(root, args).Out.Split('\0', StringSplitOptions.RemoveEmptyEntries);

    static bool IsLink(string path) => new DirectoryInfo(path) is var d && (d.LinkTarget != null || d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint));

    static IEnumerable<string> Files(string root, string dir) => !Directory.Exists(Path.Combine(root, dir)) ? []
        : Directory.EnumerateFiles(Path.Combine(root, dir), "*", SearchOption.AllDirectories).Select(f => Config.Normal(Path.GetRelativePath(root, f))).Order(StringComparer.Ordinal);

    static void RemoveEmpty(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var d in Directory.EnumerateDirectories(dir)) RemoveEmpty(d);
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }
}
