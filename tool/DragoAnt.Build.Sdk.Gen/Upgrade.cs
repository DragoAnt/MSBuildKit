using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The upgrade report: the copy a kit generates now against the one in gen/, for the same configuration. Per module
/// it lists the files added, removed and changed and the public properties, items and codes added, removed and
/// renamed; a removed or renamed name the configuration or a custom file still uses needs a decision.
/// </summary>
internal static class Upgrade
{
    public const int NoChange = 0, Changed = 5, Decide = 4, First = 6;

    sealed record Name(string Kind, string Module);

    /// <summary>The defaults a repository inherits without a word: the property, its configuration key, and the key's value that keeps "not set".</summary>
    static readonly (string Name, bool Prefixed, string Key, string Unset)[] Inherited =
        [("TreatWarningsAsErrors", false, "warnings-as-errors", "unset"), ("IsPackable", false, "packable", "true"), ("IsStableBranchRegex", true, "stable-branches", ""), ("VersionStrategy", true, "version-strategy", "")];

    const string NotSet = "not set";

    /// <summary>The value an SDK gives a property the repository leaves alone, from the first conditional line of its entry point or Core.</summary>
    static string Default(Config config, string dir, string name)
    {
        var root = Layout.IsNested(dir) ? Path.Combine(dir, "Sdk") : dir;
        var core = Path.Combine(Layout.IsNested(dir) ? Path.Combine(root, "msbuild") : root, config.Prefix + ".Core", "Core.props");
        var line = new Regex($@"<{Regex.Escape(name)}\s+Condition=""'\$\({Regex.Escape(name)}\)'\s*==\s*''""\s*>([^<]*)</");
        foreach (var f in new[] { Path.Combine(root, "Sdk.props"), core }.Where(File.Exists))
            if (line.Match(Inventory.StripComments(File.ReadAllText(f))) is { Success: true } m)
                return System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);
        return NotSet;
    }

    public static int Report(Kit kit, Config config, LockFile? locked, string gen, string stage, IReadOnlyDictionary<string, string> features, TextWriter output)
    {
        if (locked == null) return First;

        var files = LockFile.Compare(LockFile.Hashes(gen), LockFile.Hashes(stage))
            .Select(d => (Module: ModuleOf(config, d.Path), d.Kind, d.Path)).ToList();
        var was = Names(config, gen);
        var now = Names(config, stage);
        var renames = kit.Renames
            .Select(r => (From: Generator.CopyName(config, r.Old[Kit.P.Length..]), To: Generator.CopyName(config, r.New[Kit.P.Length..])))
            .ToDictionary(r => r.From, r => r.To);
        // A code a company file raises in place of the kit (own-check) is still reported, under its own code or another.
        foreach (var (code, own) in config.OwnChecks)
        {
            var (from, to) = (config.CodePrefix + code, config.CodePrefix + own);
            if (from == to) (_, _) = (was.Remove(from), now.Remove(from));
            else if (was.TryGetValue(from, out var kits))
            {
                renames[from] = to;
                now.TryAdd(to, kits);
            }
        }

        var names = new List<(string Module, string What, string Name, string Display, string Feature)>();
        var done = new HashSet<string>();
        foreach (var (n, w) in was.Where(x => !now.ContainsKey(x.Key)))
        {
            if (renames.TryGetValue(n, out var to) && now.TryGetValue(to, out var t) && !was.ContainsKey(to))
            {
                names.Add((t.Module, $"{w.Kind} renamed", n, $"{n} -> {to}", features.GetValueOrDefault(to, "")));
                done.Add(to);
            }
            else names.Add((w.Module, $"{w.Kind} removed", n, n, features.GetValueOrDefault(n, "")));
        }
        foreach (var (n, w) in now.Where(x => !was.ContainsKey(x.Key) && !done.Contains(x.Key)))
            names.Add((w.Module, $"{w.Kind} added", n, n, features.GetValueOrDefault(n, "")));

        // A default that changes reaches every repository that sets none, so it is said, and decided where nobody chose it.
        var custom = CustomFiles.Files(config, []).Select(config.FullPath).Where(File.Exists).Select(f => Inventory.StripComments(File.ReadAllText(f))).ToList();
        var defaults = Inherited.Select(d => (Name: d.Prefixed ? Generator.CopyName(config, d.Name) : d.Name, d.Key, d.Unset))
            .Select(d => (d.Name, d.Key, d.Unset, Was: Default(config, gen, d.Name), Now: Default(config, stage, d.Name),
                ByCompany: custom.Any(t => Regex.IsMatch(t, $@"<{Regex.Escape(d.Name)}[\s>]"))))
            .Where(d => !string.Equals(d.Was, d.Now, StringComparison.OrdinalIgnoreCase)).ToList();
        var (oldFrom, newFrom) = (locked.Kit, kit.Describe);
        if (files.Count == 0 && names.Count == 0)
        {
            output.WriteLine($"da-sdk-gen generate: no change: the generated files are the same as in {Path.GetFileName(gen)}/ (kit {oldFrom} -> {newFrom})");
            return NoChange;
        }

        output.WriteLine($"da-sdk-gen generate: upgrade report, kit {oldFrom} -> {newFrom}:");
        foreach (var module in files.Select(f => f.Module).Concat(names.Select(n => n.Module)).Distinct().Order(StringComparer.Ordinal))
        {
            output.WriteLine($"  {module}");
            foreach (var f in files.Where(f => f.Module == module).OrderBy(f => f.Kind, StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal))
                output.WriteLine($"    {f.Kind,-8} {f.Path}");
            foreach (var n in names.Where(n => n.Module == module).OrderBy(n => n.Name, StringComparer.Ordinal))
                output.WriteLine($"    {n.What,-17} {n.Display}{(n.Feature.Length > 0 ? $" (feature {n.Feature})" : "")}");
        }

        foreach (var d in defaults)
            output.WriteLine($"  default changed   {d.Name}: {d.Was} -> {d.Now}{(d.ByCompany ? " (a custom file sets it)" : "")}");

        var uses = CustomFiles.Files(config, []).Concat(config.PackageProps is { } props ? [props] : []).Where(f => File.Exists(config.FullPath(f)))
            .Select(f => (File: Config.Normal(f), Lines: File.ReadAllLines(config.FullPath(f)).Select((text, i) => (Text: text, Line: i + 1)).ToList())).ToList();
        // A retired or own-check line of the configuration refuses the name: a removed one is what it is for.
        uses.Insert(0, (Path.GetFileName(config.File), config.Lines.Where(l => l.Key is not ("retired" or "retired-env-exempt" or "own-check")).Select(l => (l.Value, l.Line)).ToList()));
        var decisions = new List<string>();
        foreach (var n in names.Where(n => n.What.EndsWith(" removed") || n.What.EndsWith(" renamed")))
            foreach (var (file, lines) in uses)
            {
                // A code a custom file reports itself (Code="X" on its own Error or Warning) is that file's, not the kit's.
                if (n.What.StartsWith("code", StringComparison.Ordinal) && lines.Any(l => l.Text.Contains($"Code=\"{n.Name}\"", StringComparison.Ordinal))) continue;
                foreach (var (text, line) in lines)
                    if (Regex.IsMatch(text, $@"(?<![A-Za-z0-9_]){Regex.Escape(n.Name)}(?![A-Za-z0-9_])") && !Refuses(text, n.Name))
                        decisions.Add($"  DECIDE: {n.What} {n.Display}, but {file}:{line} still uses it");
            }
        decisions.AddRange(defaults.Where(d => !d.ByCompany && !config.Written.Contains(d.Key)).Select(d =>
            $"  DECIDE: default changed {d.Name}: {d.Was} -> {d.Now}, for every repository that sets none, and {Path.GetFileName(config.File)} does not say which; "
            + $"write '{config.Spell(d.Key, d.Was == NotSet ? d.Unset : d.Was)}' to keep the old one or '{config.Spell(d.Key, d.Now)}' to take the new one"));
        foreach (var d in decisions) output.WriteLine(d);
        return decisions.Count > 0 ? Decide : Changed;
    }

    /// <summary>An item that lists the name (Include="name", a guard of the company's own) refuses it rather than uses it.</summary>
    static bool Refuses(string line, string name) => Regex.IsMatch(line, $@"\bInclude=""{Regex.Escape(name)}""");

    /// <summary>The module a generated file belongs to, "package" for the rest (gen/'s flat layout, or the nested one before it).</summary>
    static string ModuleOf(Config config, string path)
    {
        var m = Regex.Match(path, @"^(?:Sdk/msbuild/)?([^/]+)/");
        if (m.Success && m.Groups[1].Value.StartsWith(config.Prefix + ".", StringComparison.Ordinal))
            return m.Groups[1].Value[(config.Prefix.Length + 1)..];
        return "package";
    }

    /// <summary>The public properties, items and codes of a copy's own MSBuild files, the guards' lists left out.</summary>
    static Dictionary<string, Name> Names(Config config, string dir)
    {
        var result = new Dictionary<string, Name>(StringComparer.Ordinal);
        var nested = Layout.IsNested(dir);
        var sdk = nested ? Path.Combine(dir, "Sdk") : dir;
        if (!Directory.Exists(sdk)) return result;
        var pp = Regex.Escape(config.PropertyPrefix);
        var name = new Regex($@"([$@])\(({pp}[A-Za-z0-9_]+)|<({pp}[A-Za-z0-9_]+)");
        var code = new Regex(Regex.Escape(config.CodePrefix) + "[A-Z]+[0-9]{3}");
        foreach (var (where, raw) in Inventory.MsBuildFiles(sdk, f => !f.StartsWith("custom/", StringComparison.Ordinal) && !f.StartsWith("ci/", StringComparison.Ordinal)))
        {
            var module = ModuleOf(config, nested ? "Sdk/" + where : where);
            foreach (var line in Inventory.StripComments(raw).Split('\n'))
            {
                if (line.Contains("RetiredNameSet Include=") || line.Contains("OldPartSwitch Include=")) continue;
                foreach (Match m in name.Matches(line))
                {
                    var n = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? m.Groups[2].Value : m.Groups[3].Value;
                    var kind = m.Groups[1].Value == "@" || m.Groups[3].Success && m.Groups[3].Value.Length > 0 && line.Contains("Include=") ? "item" : "property";
                    result.TryAdd(n, new Name(kind, module));
                }
                foreach (Match m in code.Matches(line)) result.TryAdd(m.Value, new Name("code", module));
            }
        }
        return result;
    }
}
