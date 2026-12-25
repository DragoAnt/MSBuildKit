using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

internal sealed record RenameOptions(
    string? Repo, bool DryRun, string? FromProperty, string? FromCode, string? ToProperty, string? ToCode, string? FromSdk, string? ToSdk, string? Kit,
    string? Config = null);

/// <summary>
/// da-sdk-gen rename: renames an SDK's property and code names in a repository that uses it, from one pair of prefixes to
/// another (by default from the names before 11.0.0 to the kit's), and an SDK id where an SDK is referenced. With
/// --config, the names are the ones the configuration retires (its one home for them), read against its gen/ copy.
/// It moves the retired local-file folders first. A file that ships inside a package is reported and left alone.
/// Exit: 0 done, 3 done except such files, 4 done except folder conflicts, 1 a usage error.
/// </summary>
internal static class Rename
{
    public static int Run(RenameOptions o, TextWriter output, TextWriter error)
    {
        try
        {
            return Execute(o, output);
        }
        catch (ConfigException e)
        {
            error.WriteLine("da-sdk-gen rename: " + e.Message);
            return 1;
        }
    }

    static int Execute(RenameOptions o, TextWriter output)
    {
        if (o.Repo == null) throw new ConfigException("--repo is required (see da-sdk-gen --help)");
        if (!Directory.Exists(o.Repo)) throw new ConfigException($"--repo '{o.Repo}': no such folder");
        var kit = Kit.Load(o.Kit);
        if (o.Config != null) return WithConfig(o, kit, output);
        var fp = o.FromProperty ?? kit.RetiredPropertyPrefix;
        var fc = o.FromCode ?? kit.RetiredCodePrefix;
        var tp = o.ToProperty ?? kit.OwnConfig.PropertyPrefix;
        var tc = o.ToCode ?? kit.OwnConfig.CodePrefix;
        foreach (var v in new[] { fp, tp })
            if (!Regex.IsMatch(v, "^[A-Za-z][A-Za-z0-9_]*_$")) throw new ConfigException($"property prefix '{v}': a letter, then letters, digits or '_', ending with '_'");
        CheckNames(o, fc, tc);
        if (fp == tp && fc == tc && o.FromSdk == null) throw new ConfigException("the prefixes to rename from and to are the same");
        if (tp.Length > fp.Length && tp.StartsWith(fp, StringComparison.Ordinal))
            throw new ConfigException($"--to-property-prefix '{tp}' starts with '{fp}'; a second run would rename it again");

        var renamer = new Renamer(fp == tp ? null : fp, tp, fc == tc ? null : fc, tc, o.FromSdk, o.ToSdk);
        return Apply(o, Path.GetFullPath(o.Repo), renamer, KitFolders(kit), output);
    }

    /// <summary>The code prefixes and SDK ids to rename, checked the same way with and without a configuration.</summary>
    static void CheckNames(RenameOptions o, string? fc, string tc)
    {
        foreach (var v in new[] { fc, tc })
            if (v != null && !Regex.IsMatch(v, "^[A-Z][A-Z0-9]*$")) throw new ConfigException($"code prefix '{v}': upper-case letters and digits, starting with a letter");
        if (fc != null && tc.Length > fc.Length && tc.StartsWith(fc, StringComparison.Ordinal))
            throw new ConfigException($"--to-code-prefix '{tc}' starts with '{fc}'; a second run would rename it again");
        if ((o.FromSdk == null) != (o.ToSdk == null) || o.FromSdk != null && o.FromSdk == o.ToSdk)
            throw new ConfigException("--from-sdk and --to-sdk go together and differ");
        foreach (var v in new[] { o.FromSdk, o.ToSdk })
            if (v != null && !Regex.IsMatch(v, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$")) throw new ConfigException($"SDK id '{v}': letters, digits, '_' and '.' only");
    }

    /// <summary>The local-file folders of the releases before 11.0, moved to the repository folder (.msbuild/).</summary>
    static List<(string Old, string New)> KitFolders(Kit kit, string to = ".msbuild")
    {
        var stem = "." + kit.RetiredPropertyPrefix.TrimEnd('_').ToLowerInvariant();
        return [(".toolkit/.local", to + "/.local"), (".toolkit/.init", to + "/.init"), (stem + "/.local", to + "/.local"), (stem + "/.init", to + "/.init")];
    }

    /// <summary>--config: every retired name of the configuration to its new one, the code prefix only on request.</summary>
    static int WithConfig(RenameOptions o, Kit kit, TextWriter output)
    {
        if (o.FromProperty != null || o.ToProperty != null)
            throw new ConfigException("--config names the properties; --from-property-prefix and --to-property-prefix are for a rename without one");
        var config = Config.Load(o.Config!, checkFiles: false);
        var gen = config.GeneratedPath;
        if (!File.Exists(Path.Combine(gen, "Sdk.props"))) throw new ConfigException($"{Config.Normal(gen)}: no generated copy; run da-sdk-gen generate {o.Config} first");
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var removed = new List<string>();
        var view = Layout.View(config, gen);
        try
        {
            foreach (var (old, now, _, _, _) in Generator.RetiredNames(config, Generator.InventoryOf(Path.Combine(view, "Sdk"), config)))
                if (now == null) removed.Add(old);
                else names[old] = now;
        }
        finally
        {
            Directory.Delete(view, true);
        }
        var tc = o.ToCode ?? config.CodePrefix;
        if (o.ToCode != null && o.FromCode == null) throw new ConfigException("--to-code-prefix goes with --from-code-prefix");
        CheckNames(o, o.FromCode, tc);
        var renamer = new Renamer(null, config.PropertyPrefix, o.FromCode == null || o.FromCode == tc ? null : o.FromCode, tc, o.FromSdk, o.ToSdk, names, removed);
        var folders = KitFolders(kit, config.LocalFolder);
        folders.AddRange(config.OldLocalFolders.Select(f => (f.Old, f.New)));
        folders.AddRange(config.RetiredFolders.Select(f => (f.Old, f.New)));
        // In the copy's own repository the configuration and the copy name the old names on purpose.
        string[] mine = [config.File, LockFile.PathOf(config.File), config.GeneratedPath + Path.DirectorySeparatorChar];
        return Apply(o, Path.GetFullPath(o.Repo!), renamer, folders, output, mine);
    }

    static readonly StringComparison PathCase = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    static int Apply(RenameOptions o, string root, Renamer renamer, List<(string Old, string New)> folders, TextWriter output, string[]? leave = null)
    {
        var conflicts = Folders.Move(root, folders, o.DryRun, output);
        var all = Files(root).Where(f => Path.GetFullPath(Path.Combine(root, f)) is var full && leave?.Any(l => l.EndsWith(Path.DirectorySeparatorChar) ? full.StartsWith(l, PathCase) : string.Equals(full, l, PathCase)) != true).ToList();
        var review = ShippedFiles(root, all);
        int changes = 0, held = 0, written = 0;
        foreach (var rel in all)
        {
            var bytes = File.ReadAllBytes(Path.Combine(root, rel));
            if (bytes is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..])
            {
                output.WriteLine($"not read: {rel} is UTF-16; save it as UTF-8 and run again, or check it by hand");
                continue;
            }
            if (bytes.AsSpan(0, Math.Min(bytes.Length, 8000)).Contains((byte)0)) continue;
            var text = Encoding.Latin1.GetString(bytes);
            if (!renamer.Mentions(text)) continue;
            var isReview = review.Contains(rel);
            var result = renamer.Convert(text, Path.GetFileName(rel) == "global.json", Regex.IsMatch(rel, @"\.(props|targets|[a-z]*proj)$", RegexOptions.IgnoreCase), out var notes);
            foreach (var (line, from, to) in notes)
            {
                output.WriteLine($"{rel}:{line}: {from} -> {to}{(isReview ? " (review: ships in a package, not changed)" : "")}");
                changes++;
                if (isReview) held++;
            }
            if (result != text && !isReview)
            {
                written++;
                if (!o.DryRun) File.WriteAllBytes(Path.Combine(root, rel), Encoding.Latin1.GetBytes(result));
            }
        }
        output.WriteLine($"da-sdk-gen rename: {changes - held} change(s) in {written} file(s){(o.DryRun ? " (dry run: nothing written)" : "")}; {held} in files that ship in a package, left for review"
            + (conflicts > 0 ? $"; {conflicts} folder conflict(s) left in place" : ""));
        return conflicts > 0 ? 4 : held > 0 ? 3 : 0;
    }

    /// <summary>Every file of the repository, .git, bin and obj never read, and no link followed: what it names is not this repository's, or is read in its place.</summary>
    public static IEnumerable<string> Files(string root)
    {
        var pending = new Stack<string>([root]);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            foreach (var d in Directory.EnumerateDirectories(dir))
                if (Path.GetFileName(d) is not (".git" or "bin" or "obj") && !File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)) pending.Push(d);
            foreach (var f in Directory.EnumerateFiles(dir))
                if (Path.GetFileName(f) != ".git" && !File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)) yield return Config.Normal(Path.GetRelativePath(root, f));
        }
    }

    /// <summary>Files that ship inside a package: under a build folder, or packed into one by a project file.</summary>
    static HashSet<string> ShippedFiles(string root, List<string> all)
    {
        var result = new HashSet<string>(all.Where(f => Regex.IsMatch(f, "(^|/)(build|buildTransitive|buildMultiTargeting)/")), StringComparer.Ordinal);
        var exact = new HashSet<string>(StringComparer.Ordinal);
        var prefixes = new List<string>();
        var element = new Regex(@"<[A-Za-z]+[^>]*PackagePath=""(build|buildTransitive|buildMultiTargeting)[/\\]?[^""]*""[^>]*>", RegexOptions.Singleline);
        foreach (var project in all.Where(f => Regex.IsMatch(f, @"\.(csproj|fsproj|vbproj|props|targets|proj)$")))
        {
            var dir = Path.GetDirectoryName(project)?.Replace('\\', '/') ?? "";
            foreach (Match m in element.Matches(File.ReadAllText(Path.Combine(root, project))))
            {
                var inc = Regex.Match(m.Value, @"\sInclude=""([^""]*)""");
                if (!inc.Success) continue;
                foreach (var part in inc.Groups[1].Value.Replace("$(MSBuildThisFileDirectory)", "").Replace('\\', '/').Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var star = part.IndexOf('*');
                    if (star >= 0) prefixes.Add(Norm(dir + "/" + part[..star]));
                    else exact.Add(Norm(dir + "/" + part));
                }
            }
        }
        foreach (var f in all)
            if (exact.Contains(f) || prefixes.Any(p => f.StartsWith(p, StringComparison.Ordinal))) result.Add(f);
        return result;
    }

    static string Norm(string path)
    {
        var parts = new List<string>();
        foreach (var p in path.Split('/'))
        {
            if (p is "" or ".") continue;
            if (p == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
            parts.Add(p);
        }
        var o = string.Join("/", parts);
        return path.EndsWith('/') && o.Length > 0 ? o + "/" : o;
    }
}

/// <summary>The whole-name renaming of one text, line by line.</summary>
internal sealed class Renamer(string? fp, string tp, string? fc, string tc, string? fromSdk, string? toSdk,
    IReadOnlyDictionary<string, string>? names = null, IReadOnlyList<string>? removed = null)
{
    readonly Dictionary<string, string> names = new(names ?? new Dictionary<string, string>(), StringComparer.Ordinal);
    readonly HashSet<string> removed = new(removed ?? [], StringComparer.Ordinal);
    // MSBuild reads a property's name in any case; source code does not. Two old spellings of one name: the first.
    readonly Dictionary<string, string> namesInAnyCase = (names ?? new Dictionary<string, string>()).GroupBy(n => n.Key, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> removedInAnyCase = new(removed ?? [], StringComparer.OrdinalIgnoreCase);


    readonly string? lfc = fc?.ToLowerInvariant();
    readonly string ltc = tc.ToLowerInvariant();

    static bool Word(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    public bool Mentions(string text) =>
        names.Keys.Concat(removed).Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase))
        || fp != null && text.Contains(fp.TrimEnd('_'), StringComparison.Ordinal)
        || fc != null && (text.Contains(fc, StringComparison.Ordinal) || text.Contains(lfc!, StringComparison.Ordinal))
        || fromSdk != null && text.Contains(fromSdk, StringComparison.Ordinal);

    static readonly Regex SdkAttribute = new(@"(^|[^A-Za-z0-9_])Sdk[ \t]*=[ \t]*[""'][^""']*$|<Sdk[ \t][^>]*Name[ \t]*=[ \t]*[""'][^""']*$");

    public string Convert(string text, bool isGlobalJson, bool isMsBuild, out List<(int Line, string From, string To)> notes)
    {
        notes = [];
        var sb = new StringBuilder(text.Length);
        var lineNo = 1;
        var lineStart = 0;
        var i = 0;
        while (i < text.Length)
        {
            var ch = text[i];
            if (ch == '\n') { sb.Append(ch); i++; lineNo++; lineStart = i; continue; }
            var p = i > lineStart ? text[i - 1] : '\n';
            var q = i > lineStart + 1 ? text[i - 2] : '\n';
            if (!Word(p) && (names.Count > 0 || removed.Count > 0) && Word(ch))
            {
                var w = WordAt(text, i, Word);
                if ((names.TryGetValue(w, out var now) || isMsBuild && namesInAnyCase.TryGetValue(w, out now)) && now != w)
                {
                    notes.Add((lineNo, w, now));
                    sb.Append(now);
                    i += w.Length;
                    continue;
                }
                if ((isMsBuild ? removedInAnyCase : removed).Contains(w)) notes.Add((lineNo, w, "(removed: no longer read; delete it by hand)"));
            }
            if (fp != null && At(text, i, fp) && (!Word(p) || p == '_' && !Word(q)))
            {
                var w = WordAt(text, i + fp.Length, c => Word(c));
                var lead = p == '_' ? "_" : "";
                notes.Add((lineNo, lead + fp + w, lead + tp + w));
                sb.Append(tp).Append(w);
                i += fp.Length + w.Length;
                continue;
            }
            if (fc != null && At(text, i, fc) && !Word(p))
            {
                var m = Regex.Match(text[(i + fc.Length)..Math.Min(text.Length, i + fc.Length + 40)], "^[A-Z]+[0-9]{3}");
                if (m.Success && !Ok(text, i + fc.Length + m.Length, c => char.IsAsciiLetterOrDigit(c)))
                {
                    notes.Add((lineNo, fc + m.Value, tc + m.Value));
                    sb.Append(tc).Append(m.Value);
                    i += fc.Length + m.Length;
                    continue;
                }
            }
            if (lfc != null && At(text, i, lfc) && !Word(p))
            {
                var m = Regex.Match(text[(i + lfc.Length)..Math.Min(text.Length, i + lfc.Length + 40)], "^[a-z]+[0-9]{3}");
                if (m.Success && !Ok(text, i + lfc.Length + m.Length, c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)))
                {
                    notes.Add((lineNo, lfc + m.Value, ltc + m.Value));
                    sb.Append(ltc).Append(m.Value);
                    i += lfc.Length + m.Length;
                    continue;
                }
            }
            if (fromSdk != null && At(text, i, fromSdk) && !(Word(p) || p == '.') && !Ok(text, i + fromSdk.Length, c => Word(c) || c == '.')
                && (isGlobalJson || SdkAttribute.IsMatch(text[lineStart..i])))
            {
                notes.Add((lineNo, fromSdk, toSdk!));
                sb.Append(toSdk);
                i += fromSdk.Length;
                continue;
            }
            sb.Append(ch);
            i++;
        }
        return sb.ToString();
    }

    static bool At(string s, int i, string what) => string.CompareOrdinal(s, i, what, 0, what.Length) == 0;

    /// <summary>True when the character at i exists and matches.</summary>
    static bool Ok(string s, int i, Func<char, bool> match) => i < s.Length && match(s[i]);

    static string WordAt(string s, int i, Func<char, bool> word)
    {
        var e = i;
        while (e < s.Length && word(s[e])) e++;
        return s[i..e];
    }
}

/// <summary>
/// Moves retired local-file folders to their new place, at the repository root and at every nested build root (a folder
/// with a global.json): git mv for tracked files; when the new folder exists, file by file, an identical file dropped,
/// a different one left in place as a conflict.
/// </summary>
internal static class Folders
{
    public static int Move(string root, IReadOnlyList<(string Old, string New)> pairs, bool dryRun, TextWriter output)
    {
        var conflicts = 0;
        var git = Git(root, "rev-parse", "--is-inside-work-tree").Out.Trim() == "true";
        var roots = new SortedSet<string>(StringComparer.Ordinal) { "" };
        foreach (var gj in Rename.Files(root).Where(f => Path.GetFileName(f) == "global.json").Select(f => Path.Combine(root, f)))
        {
            var rel = Config.Normal(Path.GetRelativePath(root, Path.GetDirectoryName(gj)!));
            if (rel.Split('/').Any(p => p is ".git" or "bin" or "obj" or "node_modules")) continue;
            roots.Add(rel == "." ? "" : rel + "/");
        }
        foreach (var r in roots)
            foreach (var (o, n) in pairs)
            {
                var old = r + o;
                var now = r + n;
                var full = Path.Combine(root, old);
                if (!Directory.Exists(full) || new DirectoryInfo(full).LinkTarget != null) continue;
                foreach (var f in Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories).Select(x => Config.Normal(Path.GetRelativePath(full, x))).Order(StringComparer.Ordinal).ToList())
                {
                    var from = old + "/" + f;
                    var to = now + "/" + f;
                    var target = Path.Combine(root, to);
                    if (!File.Exists(target))
                    {
                        output.WriteLine($"move: {from} -> {to}");
                        if (dryRun) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (!(git && Tracked(root, from) && Git(root, "mv", "-k", "--", from, to).Code == 0 && File.Exists(target)))
                            File.Move(Path.Combine(root, from), target);
                    }
                    else if (File.ReadAllBytes(Path.Combine(root, from)).AsSpan().SequenceEqual(File.ReadAllBytes(target)))
                    {
                        output.WriteLine($"drop: {from} (same as {to})");
                        if (dryRun) continue;
                        if (git && Tracked(root, from)) Git(root, "rm", "-q", "--", from);
                        File.Delete(Path.Combine(root, from));
                    }
                    else
                    {
                        output.WriteLine($"conflict: {from} differs from {to}: left in place");
                        conflicts++;
                    }
                }
                if (!dryRun) RemoveEmpty(full);
            }
        return conflicts;
    }

    static void RemoveEmpty(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var d in Directory.EnumerateDirectories(dir)) RemoveEmpty(d);
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    static bool Tracked(string root, string path) => Git(root, "ls-files", "--", path).Out.Trim().Length > 0;

    static (int Code, string Out) Git(string root, params string[] args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = root };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            using var p = System.Diagnostics.Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (127, "");
        }
    }
}
