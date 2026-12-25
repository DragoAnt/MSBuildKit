using System.Text.Json.Nodes;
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

    /// <summary>gen/'s page of what changed for the repositories that use the SDK, which the docs site shows.</summary>
    public const string ChangesFile = "changes.md";

    sealed record Name(string Kind, string Module);

    /// <summary>One public name that changed between two generations, in the copy's names.</summary>
    public sealed record NameChange(string Module, string Kind, string Change, string Name, string? To, string Feature);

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

    public static int Report(Kit kit, Config config, string gen, string stage, IReadOnlyDictionary<string, string> features, bool check, TextWriter output, out List<NameChange> changes)
    {
        changes = [];
        if (!File.Exists(Path.Combine(gen, ".manifest"))) return First;

        var files = Manifest.Compare(Manifest.Of(gen), Manifest.Of(stage))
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

        var oldFeatures = File.Exists(Path.Combine(gen, ".features"))
            ? File.ReadAllLines(Path.Combine(gen, ".features")).Select(l => l.Split(' ')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1])
            : new Dictionary<string, string>();
        for (var i = 0; i < names.Count; i++)
            if (names[i].Feature.Length == 0 && oldFeatures.TryGetValue(names[i].Name, out var was1))
                names[i] = names[i] with { Feature = was1 };
        // A default that changes reaches every repository that sets none, so it is said, and decided where nobody chose it.
        var custom = CustomFiles.Files(config, []).Select(config.FullPath).Where(File.Exists).Select(f => Inventory.StripComments(File.ReadAllText(f))).ToList();
        var defaults = Inherited.Select(d => (Name: d.Prefixed ? Generator.CopyName(config, d.Name) : d.Name, d.Key, d.Unset))
            .Select(d => (d.Name, d.Key, d.Unset, Was: Default(config, gen, d.Name), Now: Default(config, stage, d.Name),
                ByCompany: custom.Any(t => Regex.IsMatch(t, $@"<{Regex.Escape(d.Name)}[\s>]"))))
            .Where(d => !string.Equals(d.Was, d.Now, StringComparison.OrdinalIgnoreCase)).ToList();
        changes = names.Select(n =>
        {
            var parts = n.What.Split(' ');
            var to = parts[1] == "renamed" ? n.Display[(n.Display.IndexOf(" -> ", StringComparison.Ordinal) + 4)..] : null;
            return new NameChange(n.Module, parts[0], parts[1], n.Name, to, n.Feature);
        }).Concat(defaults.Where(d => !d.ByCompany).Select(d => new NameChange("Core", "default", "changed", d.Name, $"{d.Was} -> {d.Now}", ""))).OrderBy(c => c.Module, StringComparer.Ordinal).ThenBy(c => c.Name, StringComparer.Ordinal).ToList();
        var oldFrom = Describe(gen);
        var newFrom = Describe(stage);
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

        var uses = new List<string> { config.File };
        if (config.PackageProps != null) uses.Add(config.FullPath(config.PackageProps));
        uses.AddRange(CustomFiles.Files(config, []).Select(config.FullPath));
        var decisions = new List<string>();
        foreach (var n in names.Where(n => n.What.EndsWith(" removed") || n.What.EndsWith(" renamed")))
            foreach (var file in uses.Where(File.Exists))
            {
                // A code a custom file reports itself (Code="X" on its own Error or Warning) is that file's, not the kit's.
                if (n.What.StartsWith("code", StringComparison.Ordinal) && File.ReadAllText(file).Contains($"Code=\"{n.Name}\"", StringComparison.Ordinal)) continue;
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                    if (Regex.IsMatch(lines[i], $@"(?<![A-Za-z0-9_]){Regex.Escape(n.Name)}(?![A-Za-z0-9_])") && !Refuses(lines[i], n.Name))
                        decisions.Add($"  DECIDE: {n.What} {n.Display}, but {Config.Normal(Path.GetRelativePath(config.Directory, file))}:{i + 1} still uses it");
            }
        decisions.AddRange(defaults.Where(d => !d.ByCompany && !config.Written.Contains(d.Key)).Select(d =>
            $"  DECIDE: default changed {d.Name}: {d.Was} -> {d.Now}, for every repository that sets none, and {Path.GetFileName(config.File)} does not say which; "
            + $"write '{d.Key} {(d.Was == NotSet ? d.Unset : d.Was)}' to keep the old one or '{d.Key} {d.Now}' to take the new one"));
        foreach (var d in decisions) output.WriteLine(d);
        return decisions.Count > 0 ? Decide : Changed;
    }

    /// <summary>
    /// A line that refuses the name rather than uses it: an item that lists it (Include="name", a guard of the
    /// company's own), or a retired or own-check line of the configuration. A removed name is what such a line is for.
    /// </summary>
    static bool Refuses(string line, string name) =>
        Regex.IsMatch(line, $@"\bInclude=""{Regex.Escape(name)}""")
        || Regex.IsMatch(line, @"^\s*(retired|retired-env-exempt|own-check)\s");

    static string Describe(string dir)
    {
        var file = Path.Combine(dir, "GENERATED.json");
        if (!File.Exists(file)) return "unknown";
        var json = JsonNode.Parse(File.ReadAllText(file));
        return json?["kit"]?["describe"]?.GetValue<string>() ?? json?["source"]?["describe"]?.GetValue<string>() ?? "unknown";
    }

    /// <summary>
    /// The page of what changed for the repositories that use the SDK, between the previous generation and this one:
    /// each property, item and check code added, removed or renamed, with what a repository does about it.
    /// </summary>
    public static string ChangesPage(Config config, IReadOnlyList<NameChange> changes, bool first)
    {
        var sb = new System.Text.StringBuilder("# What changed for repositories\n\n");
        if (first) return sb.Append($"The first generation of {config.PackageId}: nothing to compare yet.\n").ToString();
        if (changes.Count == 0) return sb.Append($"This generation of {config.PackageId} changes no property, item or check code a repository uses.\n").ToString();
        sb.Append($"What a repository that uses {config.PackageId} meets in this version, against the previous one.\n\n| Module | Name | Change | What to do |\n| --- | --- | --- | --- |\n");
        foreach (var c in changes)
        {
            var action = (c.Kind, c.Change) switch
            {
                ("code", "added") => "a new check: see its section of the codes page",
                ("code", "removed") => $"no build reports it any more: drop it from `NoWarn`, `WarningsAsErrors` and `WarningsNotAsErrors`",
                ("code", "renamed") => $"write `{c.To}` where you wrote `{c.Name}` (`NoWarn`, `WarningsAsErrors`)",
                ("default", _) => $"a repository that sets none gets the new value ({c.To?.Replace("|", "\\|")}); to keep the old one, set it in `Directory.Build.props` above the import",
                (_, "added") => "new: see the properties page",
                (_, "removed") => "the SDK no longer reads it: delete it from your project files",
                (_, "renamed") => $"write `{c.To}` instead; the build refuses the old name",
                _ => "",
            };
            var name = c.To != null && c.Kind != "default" ? $"`{c.Name}` -> `{c.To}`" : $"`{c.Name}`";
            sb.Append($"| {c.Module} | {name} | {c.Kind} {c.Change}{(c.Feature.Length > 0 ? $" (feature {c.Feature})" : "")} | {action} |\n");
        }
        return sb.ToString();
    }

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
