namespace DragoAnt.Build.Sdk.Tool;

/// <summary>What replaces a switch at one value: a line of another kind, another switch, or nothing.</summary>
internal sealed record SwitchRule(string Action, string Text);

/// <summary>
/// migration.yml beside a configuration: what a repository changes when it moves to the SDK. The kit's own, inside the
/// tool, has the names of its releases before 11.0.0.
/// </summary>
internal sealed class Migration
{
    public const string FileName = "migration.yml";

    static readonly string[] Keys = ["old-prefixes", "vendored", "folders", "names", "msbuild-names", "codes", "removed", "switches", "metadata"];

    /// <summary>Text that starts with one of them and is no name of the file is listed.</summary>
    public required IReadOnlyList<string> OldPrefixes { get; init; }
    /// <summary>The folders of the files a repository vendored: their files keep their names.</summary>
    public required IReadOnlyList<string> Vendored { get; init; }
    /// <summary>Folders to move, in order; a "*" on both sides moves file by file, and stands for one folder name.</summary>
    public required IReadOnlyList<(string Old, string New)> Folders { get; init; }
    /// <summary>Whole names and check codes, a code's help anchor in lower case too.</summary>
    public required IReadOnlyDictionary<string, string> Names { get; init; }
    /// <summary>Names a repository may use for a purpose of its own outside MSBuild files, so there they are listed.</summary>
    public required IReadOnlyDictionary<string, string> MsBuildNames { get; init; }
    /// <summary>Names nothing replaces, each with what to do.</summary>
    public required IReadOnlyDictionary<string, string> Removed { get; init; }
    /// <summary>By property and its value in lower case ("*": any).</summary>
    public required IReadOnlyDictionary<(string Name, string Value), SwitchRule> Switches { get; init; }
    /// <summary>An attribute of a PackageReference that another one replaces, by package ("*": any).</summary>
    public required IReadOnlyDictionary<(string Name, string Package), (string Attribute, string Code)> Metadata { get; init; }

    public static Migration Load(string file)
    {
        if (!File.Exists(file)) throw new ConfigException($"no {FileName} beside the configuration ({Config.Normal(file)}): it lists what a repository changes");
        var errors = new List<string>();
        var lines = YamlLines.Read(file).ToList();
        foreach (var l in lines.Where(l => !Keys.Contains(l.Key))) errors.Add($"line {l.Line}: unknown key '{l.Key}'; the keys are: {string.Join(" ", Keys)}");
        IEnumerable<string[]> Parts(string key, int count)
        {
            foreach (var (_, value, line) in lines.Where(l => l.Key == key))
                if (value.Split(' ', count) is var p && p.Length == count) yield return p;
                else errors.Add($"line {line}: {key}: {count} parts, '<name>: <value>'");
        }
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        void Name(string old, string now, string key)
        {
            if (old == now || !names.TryAdd(old, now)) errors.Add($"{key}: {old} twice, or to itself");
        }
        foreach (var p in Parts("names", 2)) Name(p[0], p[1], "names");
        foreach (var p in Parts("codes", 2))
        {
            Name(p[0], p[1], "codes");
            Name(p[0].ToLowerInvariant(), p[1].ToLowerInvariant(), "codes");
        }
        // A rename that leads to another old name would change the repository again on a second run.
        foreach (var (old, now) in names.Where(n => names.ContainsKey(n.Value))) errors.Add($"{old} becomes {now}, which is an old name too; write its last name");
        var switches = new Dictionary<(string, string), SwitchRule>();
        foreach (var p in Parts("switches", 3))
        {
            var rule = p[2].Split(' ', 2);
            if (rule[0] is not ("nowarn" or "warnaserror" or "set" or "delete") || rule[0] == "delete" != (rule.Length == 1) || rule[0] == "set" && !rule[1].Contains('='))
                errors.Add($"switches: {p[0]}: {p[1]}: 'nowarn <codes>', 'warnaserror <codes>', 'set <name>=<value>' or 'delete'");
            else switches[(p[0], p[1].ToLowerInvariant())] = new SwitchRule(rule[0], rule.ElementAtOrDefault(1) ?? "");
        }
        var folders = Parts("folders", 2).Select(p => (Old: p[0].TrimEnd('/'), New: p[1].TrimEnd('/'))).ToList();
        foreach (var (old, now) in folders)
            if (new[] { old, now }.Any(f => f.Length == 0 || f.StartsWith('/') || f.Contains('\\') || f.Contains(':') || f.Split('/').Any(s => s is "" or "." or "..")) || old.Count(c => c == '*') != now.Count(c => c == '*') || old.Count(c => c == '*') > 1)
                errors.Add($"folders: {old}: {now}: two paths inside the repository, with one '*' on both sides or none");
            else if (string.Equals(old, now, StringComparison.OrdinalIgnoreCase))
                errors.Add($"folders: {old}: {now}: only the case differs, and Windows and macOS see one folder; rename it with git mv in two steps");
        var result = new Migration
        {
            OldPrefixes = lines.Where(l => l.Key == "old-prefixes").Select(l => l.Value).ToList(), Vendored = lines.Where(l => l.Key == "vendored").Select(l => l.Value).ToList(),
            Folders = folders, Names = names, MsBuildNames = Parts("msbuild-names", 2).ToDictionary(p => p[0], p => p[1]), Removed = Parts("removed", 2).ToDictionary(p => p[0], p => p[1]),
            Switches = switches, Metadata = Parts("metadata", 4).ToDictionary(p => (p[0], p[1]), p => (p[2], p[3])),
        };
        if (errors.Count > 0) throw new ConfigException($"{FileName}: " + string.Join($"\n{FileName}: ", errors));
        return result;
    }
}
