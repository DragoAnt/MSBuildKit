using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// da-sdk migrate: moves a git repository to an SDK as migration.yml says. Folders first (MigrateFolders), then the
/// tracked text files: names, check codes, paths of the moved folders, switches. Whole names only, line ends and encoding
/// kept, changelogs and links left alone. A file that ships inside a package is reported: its consumers may still set the
/// old names. Exit 0: done. 3: done, shipped files left for review. 4: done, conflicts left: files that differ between two
/// folders, links that would name another place, files that cannot be written.
/// </summary>
internal static class Migrate
{
    enum Kind { Skip, MsBuild, Script, Other, PathsOnly }

    public static int Run(string repo, string? config, string? kitRoot, bool dryRun, bool force, TextWriter output)
    {
        if (!Directory.Exists(repo)) throw new ConfigException($"da-sdk migrate: no folder '{repo}'");
        var root = Git(repo, "rev-parse", "--show-toplevel") is { Code: 0 } top ? Path.GetFullPath(top.Out.Trim()) : throw new ConfigException($"da-sdk migrate: {repo} is no git repository");
        var m = Migration.Load(config != null ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(config))!, Migration.FileName) : Path.Combine(Kit.RootOf(kitRoot), Migration.FileName));
        if (!force && !dryRun && Git(root, "status", "--porcelain", "--untracked-files=no").Out.Length > 0)
            throw new ConfigException($"da-sdk migrate: {root} has uncommitted changes; commit them first, or pass --force");

        var (conflicts, notes) = MigrateFolders.Move(root, m, dryRun);
        foreach (var n in notes) output.WriteLine(n);
        // A dry run moved nothing, so it reads the files where they are.
        var files = Tracked(root);
        var shipped = Shipped(root, files);
        int made = 0, held = 0, changedFiles = 0;
        foreach (var file in files)
        {
            var kind = KindOf(file);
            if (kind == Kind.Skip) continue;
            var path = Path.Combine(root, file);
            var bytes = File.ReadAllBytes(path);
            var wide = Utf16(bytes);
            if (wide == null && bytes.AsSpan(0, Math.Min(bytes.Length, 8000)).Contains((byte)0)) continue;
            // Latin-1 gives every byte back as it was, whatever the encoding.
            var text = (wide ?? Encoding.Latin1).GetString(bytes);
            var log = new List<(int Line, string What)>();
            var left = new List<(int Line, string What)>();
            var vendored = InVendored(file, m);
            var now = text;
            if (!vendored && kind != Kind.PathsOnly) now = Names(now, m, kind, log, left);
            now = Paths(now, m, file, log, left);
            if (!vendored && kind != Kind.PathsOnly) now = Switches(now, m, kind, log, left);
            if (wide != null)
            {
                left.AddRange(log.Select(l => (l.Line, l.What + " (a UTF-16 file: change it by hand)")));
                log.Clear();
                now = text;
            }
            var review = shipped.Contains(file);
            if (now != text && !review && NotWritten(path, now, dryRun) is { } why)
            {
                output.WriteLine($"conflict: {file}: {why}: nothing in it was changed");
                conflicts++;
                log.Clear();
                now = text;
            }
            foreach (var (line, what) in log.OrderBy(l => l.Line)) output.WriteLine($"{(review ? "review: " : "")}{file}:{line}: {what}");
            foreach (var (line, what) in left.OrderBy(l => l.Line)) output.WriteLine($"left: {file}:{line}: {what}");
            if (review) { held += log.Count; continue; }
            made += log.Count;
            if (now == text) continue;
            changedFiles++;
        }
        output.WriteLine($"da-sdk migrate: {(dryRun ? "(dry run) " : "")}{made} change(s) in {changedFiles} file(s)"
            + (held > 0 ? $"; {held} in files a package ships NOT made, since their consumers may still set the old names: make each file read both" : "")
            + (conflicts > 0 ? $"; {conflicts} conflict(s), listed above: settle them by hand" : ""));
        return conflicts > 0 ? 4 : held > 0 ? 3 : 0;
    }

    /// <summary>Writes a changed file, or says why it cannot; a dry run only looks.</summary>
    static string? NotWritten(string path, string text, bool dryRun)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) return "read-only";
        try { if (!dryRun) File.WriteAllBytes(path, Encoding.Latin1.GetBytes(text)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message.Trim(); }
        return null;
    }

    static Encoding? Utf16(byte[] bytes) => bytes.Length < 2 ? null : (bytes[0], bytes[1]) switch
    {
        (0xFF, 0xFE) or (not 0, 0) => Encoding.Unicode,
        (0xFE, 0xFF) or (0, not 0) => Encoding.BigEndianUnicode,
        _ => null,
    };

    static Kind KindOf(string file)
    {
        if (Regex.IsMatch(file, "(^|/)(bin|obj)/")) return Kind.Skip;
        var name = Path.GetFileName(file);
        if (Regex.IsMatch(name, @"^((.+\.)?CHANGES|CHANGELOG)\.md$")) return Kind.Skip;
        if (Regex.IsMatch(name, @"\.(props|targets|pubxml|csproj|fsproj|vbproj|proj|projitems|rsp)$")) return Kind.MsBuild;
        if (Regex.IsMatch(name, @"\.(ya?ml|sh|bash|ps1|psm1|cmd|bat|dockerfile)$|^Dockerfile(\..*)?$")) return Kind.Script;
        if (Regex.IsMatch(name, @"^\.editorconfig$|\.(globalconfig|ruleset|json|runsettings|md|txt)$")) return Kind.Other;
        return Regex.IsMatch(name, @"^\.(git|docker)ignore$|\.(slnx?|tpl)$") ? Kind.PathsOnly : Kind.Skip;
    }

    /// <summary>A file of a vendored folder; the files in the folders that move are the repository's own.</summary>
    static bool InVendored(string file, Migration m) => m.Vendored.Any(v => Regex.IsMatch(file, "(^|/)" + Regex.Escape(v) + "/"))
        && !m.Folders.Any(f => !f.Old.Contains('*') && Regex.IsMatch(file, "(^|/)" + Regex.Escape(f.Old) + "/"));

    static string Names(string text, Migration m, Kind kind, List<(int, string)> log, List<(int, string)> left)
    {
        var old = m.OldPrefixes.Count == 0 ? null : new Regex("^_?(" + string.Join("|", m.OldPrefixes.SelectMany(p => new[] { p, p.ToLowerInvariant() }).Distinct().Select(Regex.Escape)) + ")");
        return EachLine(text, (line, n) => Regex.Replace(line, "[A-Za-z0-9_]+", t =>
        {
            var generic = m.MsBuildNames.GetValueOrDefault(t.Value);
            if (m.Names.TryGetValue(t.Value, out var now) || kind == Kind.MsBuild && (now = generic) != null)
            {
                log.Add((n, $"{t.Value} -> {now}"));
                return now;
            }
            if (generic != null && kind == Kind.Script) left.Add((n, $"{t.Value} (a generic name: rename it by hand where it sets {generic})"));
            else if (m.Removed.TryGetValue(t.Value, out var advice)) left.Add((n, $"{t.Value}: {advice}"));
            else if (generic == null && old?.IsMatch(t.Value) == true && m.Switches.Keys.All(s => s.Name != t.Value)) left.Add((n, $"{t.Value} (no name of the SDK)"));
            return t.Value;
        }));
    }

    static string Paths(string text, Migration m, string file, List<(int, string)> log, List<(int, string)> left)
    {
        const string Separator = @"[/\\]+";
        foreach (var (old, now) in m.Folders.OrderByDescending(f => f.Old.Length))
        {
            // Whole folder names: "my.tool/.local" and ".tool/.local-old" are other paths; the dot that ends a sentence is none.
            var pattern = new Regex(@"(?<![A-Za-z0-9_.-])" + string.Join("(" + Separator + ")", old.Split('/').Select(s => Regex.Escape(s).Replace(@"\*", @"(?<any>[^/\\""<>=;]+)"))) + @"(?![A-Za-z0-9_-]|\.[A-Za-z0-9_])");
            text = EachLine(text, (line, n) => pattern.Replace(line, t =>
            {
                var separator = t.Groups[1].Success && t.Groups[1].Value.Length > 0 && t.Groups[1].Value[0] is '/' or '\\' ? t.Groups[1].Value : "/";
                var to = now.Replace("*", t.Groups["any"].Value).Replace("/", separator);
                log.Add((n, $"{t.Value} -> {to}"));
                return to;
            }));
            if (m.Vendored.FirstOrDefault(v => old.StartsWith(v + "/", StringComparison.Ordinal) && Regex.IsMatch(file, "(^|/)" + Regex.Escape(v) + "/")) is { } vendored && !InMoved(file, m))
                EachLine(text, (line, n) =>
                {
                    if (Regex.IsMatch(line, @"\.\." + Separator + Regex.Escape(old[(vendored.Length + 1)..]) + @"([/\\]|$)")) left.Add((n, $"a path relative to {vendored}/ names {old}: check it by hand"));
                    return line;
                });
        }
        return text;
    }

    static bool InMoved(string file, Migration m) => m.Folders.Any(f => Regex.IsMatch(file, "(^|/)" + Regex.Escape(f.Old) + "/"));

    /// <summary>In an MSBuild file the lines that set a replaced switch, and the attributes of a PackageReference; every switch that stays, in any file, is listed.</summary>
    static string Switches(string text, Migration m, Kind kind, List<(int, string)> log, List<(int, string)> left)
    {
        var names = m.Switches.Keys.Select(k => k.Name).ToHashSet(StringComparer.Ordinal);
        var attributes = kind == Kind.MsBuild ? m.Metadata.Keys.Select(k => k.Name).Distinct().ToList() : [];
        return EachLine(text, (line, n) =>
        {
            foreach (var name in Regex.Matches(line, "[A-Za-z0-9_]+").Select(t => t.Value).Where(names.Contains).Distinct().ToList())
            {
                if (kind != Kind.MsBuild || !Regex.IsMatch(line, "<" + Regex.Escape(name) + @"(?![A-Za-z0-9_])"))
                {
                    left.Add((n, $"{name}: the SDK reads no such switch: write what replaces it by hand"));
                    continue;
                }
                var whole = Regex.Match(line, $@"^([ \t]*)<{Regex.Escape(name)}>[ \t]*([^<]*?)[ \t]*</{Regex.Escape(name)}>[ \t]*(\r?\n?)$");
                var rule = whole.Success ? m.Switches.GetValueOrDefault((name, whole.Groups[2].Value.ToLowerInvariant())) ?? m.Switches.GetValueOrDefault((name, "*")) : null;
                if (rule == null)
                {
                    left.Add((n, whole.Success ? $"{name}={whole.Groups[2].Value} is no value the migration knows: remove it by hand" : $"{name} in a shape the migration does not change: rewrite it by hand"));
                    continue;
                }
                var set = rule.Text.Split('=', 2);
                var element = rule.Action switch
                {
                    "nowarn" => $"<NoWarn>$(NoWarn);{rule.Text}</NoWarn>",
                    "warnaserror" => $"<WarningsAsErrors>$(WarningsAsErrors);{rule.Text}</WarningsAsErrors>",
                    "set" => $"<{set[0]}>{set[1]}</{set[0]}>",
                    _ => "",
                };
                log.Add((n, $"{name}={whole.Groups[2].Value} -> {(element.Length > 0 ? element : "(deleted)")}"));
                return element.Length > 0 ? whole.Groups[1].Value + element + whole.Groups[3].Value : "";
            }
            foreach (var name in attributes)
            {
                if (line.Contains($"<{name}>", StringComparison.Ordinal)) left.Add((n, $"{name} as an element: write it as the attribute"));
                line = Regex.Replace(line, @"<PackageReference\s[^>]*>", reference =>
                {
                    var had = Regex.Match(reference.Value, $@" {Regex.Escape(name)}=""([^""]*)""");
                    if (!had.Success) return reference.Value;
                    var package = Regex.Match(reference.Value, @"\s(?:Include|Update)=""([^""]*)""").Groups[1].Value;
                    var (attribute, code) = m.Metadata.TryGetValue((name, package), out var own) ? own : m.Metadata.GetValueOrDefault((name, "*"));
                    var on = attribute != null && had.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    log.Add((n, $"{name}=\"{had.Groups[1].Value}\" on {package} -> {(on ? $"{attribute}=\"{code}\"" : "(deleted)")}"));
                    var present = new Regex($@"( {Regex.Escape(attribute ?? "-")}=""[^""]*)""");
                    if (on && !present.IsMatch(reference.Value)) return reference.Value.Replace(had.Value, $" {attribute}=\"{code}\"");
                    var without = reference.Value.Replace(had.Value, "");
                    // Two attributes of one name are no XML, so the code joins the one that is there.
                    return on ? present.Replace(without, x => $"{x.Groups[1].Value};{code}\"", 1) : without;
                });
                if (Regex.IsMatch(line, $@"\s{Regex.Escape(name)}=""")) left.Add((n, $"{name} outside a PackageReference line"));
            }
            return line;
        });
    }

    /// <summary>Changes a text line by line, each with its own line end.</summary>
    static string EachLine(string text, Func<string, int, string> change)
    {
        var result = new StringBuilder(text.Length);
        for (int at = 0, n = 1; at < text.Length; n++)
        {
            var end = text.IndexOf('\n', at);
            end = end < 0 ? text.Length : end + 1;
            result.Append(change(text[at..end], n));
            at = end;
        }
        return result.ToString();
    }

    /// <summary>The files that ship in a package: under a build folder, or named by an item a project packs into one.</summary>
    static HashSet<string> Shipped(string root, IReadOnlyList<string> files)
    {
        var result = files.Where(f => Regex.IsMatch(f, "(^|/)build(Transitive|MultiTargeting)?/")).ToHashSet(StringComparer.Ordinal);
        const string Folder = @"[/\\]?build(Transitive|MultiTargeting)?[/\\]";
        var item = new Regex(@"<([A-Za-z]+)\s(?<a>[^>]*?)(/>|>(?<body>.*?)</\1>)", RegexOptions.Singleline);
        foreach (var project in files.Where(f => KindOf(f) == Kind.MsBuild))
            foreach (Match i in item.Matches(File.ReadAllText(Path.Combine(root, project))))
            {
                var to = Regex.Match(i.Groups["a"].Value, @"\bPackagePath=""([^""]*)""") is { Success: true } a ? a : Regex.Match(i.Groups["body"].Value, "<PackagePath>([^<]*)<");
                if (!Regex.IsMatch(to.Groups[1].Value, "^" + Folder)) continue;
                foreach (var part in Regex.Match(i.Groups["a"].Value, @"\b(?:Include|Update)=""([^""]*)""").Groups[1].Value.Replace("$(MSBuildThisFileDirectory)", "").Replace('\\', '/').Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (part.Contains('$') || part.Contains('@') || part.Contains('%')) continue;
                    var full = Config.Normal(Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(root, Path.GetDirectoryName(project)!, part.Split('*')[0].Length == 0 ? "." : part.Split('*')[0]))));
                    if (part.Contains('*')) result.UnionWith(files.Where(f => full == "." || f.StartsWith(full, StringComparison.Ordinal)));
                    else result.Add(full);
                }
            }
        return result;
    }

    /// <summary>The tracked files that are there, links left out: what a link names is not this file.</summary>
    static List<string> Tracked(string root) => Git(root, "ls-files", "-s", "-z").Out.Split('\0', StringSplitOptions.RemoveEmptyEntries)
        .Where(l => !l.StartsWith("120000", StringComparison.Ordinal)).Select(l => l[(l.IndexOf('\t') + 1)..])
        .Where(f => File.Exists(Path.Combine(root, f)) && !MigrateFolders.Behind(root, f) && !File.GetAttributes(Path.Combine(root, f)).HasFlag(FileAttributes.ReparsePoint)).Distinct().ToList();

    internal static (int Code, string Out) Git(string dir, params string[] args) => Git(dir, null, args);

    internal static (int Code, string Out) Git(string dir, string? input, string[] args)
    {
        var psi = new ProcessStartInfo("git") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            var error = p.StandardError.ReadToEndAsync();
            p.StandardInput.Write(input ?? "");
            p.StandardInput.Close();
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            _ = error.Result;
            return (p.ExitCode, o);
        }
        catch (System.ComponentModel.Win32Exception) { throw new ConfigException("da-sdk migrate: git is not installed"); }
    }
}
