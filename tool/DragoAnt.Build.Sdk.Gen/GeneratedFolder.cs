using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The folder the copy is generated into: gen/ beside the configuration, or the one generated-folder names. A folder
/// with a name of the company's own may look like sources, so each of its files says that it is generated, and its
/// manifest covers every file. The output of the default folder is what it was before the key.
/// </summary>
internal static class GeneratedFolder
{
    public const string Default = "gen";

    /// <summary>The generator's own records, which the default folder's manifest leaves out.</summary>
    static readonly string[] Records = [".features", "GENERATED.json", Upgrade.ChangesFile];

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

    static JsonNode? Record(string dir)
    {
        var file = Path.Combine(dir, "GENERATED.json");
        if (!File.Exists(file)) return null;
        try { return JsonNode.Parse(File.ReadAllText(file)); }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// The folder that still holds the configuration's copy after its name changed, or null: a folder beside the
    /// configuration that was generated from it, while the folder it names holds no copy.
    /// </summary>
    public static string? Previous(Config config)
    {
        if (File.Exists(Path.Combine(config.GeneratedPath, ".manifest"))) return null;
        var file = Path.GetFileName(config.File);
        var found = Directory.EnumerateDirectories(config.Directory)
            .Where(d => File.Exists(Path.Combine(d, ".manifest")) && Record(d)?["configuration"]?["file"]?.GetValue<string>() == file)
            .Order(StringComparer.Ordinal).ToList();
        if (found.Count > 1)
            throw new ConfigException($"{config.GeneratedFolder}/ holds no generated copy, and {string.Join(", ", found.Select(d => Path.GetFileName(d) + "/"))} each hold one of {file}; delete all but the current one, and generate moves it");
        return found.FirstOrDefault();
    }

    /// <summary>Refuses a folder with files of somebody else, or of another configuration.</summary>
    public static void CheckOwner(Config config, string? previous, bool force)
    {
        var dir = config.GeneratedPath;
        var name = config.GeneratedFolder;
        if (File.Exists(dir)) throw new ConfigException($"{dir} is a file; the copy needs a folder of that name");
        if (!Directory.Exists(dir)) return;
        if (!File.Exists(Path.Combine(dir, ".manifest")))
        {
            var foreign = Files(dir).FirstOrDefault();
            if (foreign == null) return;
            if (name != Default || previous != null)
                throw new ConfigException($"{name}/ holds files the generator did not write ({foreign}), and a generated folder is rewritten on every run; choose another generated-folder, or move them away");
            if (!force) throw new ConfigException($"{dir} exists but was not written by this tool (no {name}/.manifest); move it away or pass --force");
        }
        else if (name != Default && !force && Record(dir)?["configuration"]?["file"]?.GetValue<string>() is { } other && other != Path.GetFileName(config.File))
            throw new ConfigException($"{name}/ was generated from {other}, not from {Path.GetFileName(config.File)}; choose another generated-folder, or pass --force when the configuration was renamed");
    }

    static IEnumerable<string> Files(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Config.Normal(Path.GetRelativePath(dir, f))).Order(StringComparer.Ordinal);

    /// <summary>What changed in a generated folder since it was generated.</summary>
    public static List<Manifest.Difference> Edits(string dir)
    {
        var was = Manifest.Read(Path.Combine(dir, ".manifest"));
        var now = Manifest.Of(dir);
        foreach (var record in Records.Where(r => was.ContainsKey(r) && File.Exists(Path.Combine(dir, r)))) now[record] = Manifest.Hash(Path.Combine(dir, record));
        return Manifest.Compare(was, now).ToList();
    }

    /// <summary>The manifest of a folder with a name of its own, the generator's records included.</summary>
    public static void Seal(string stage)
    {
        var all = Manifest.Of(stage);
        foreach (var record in Records) all[record] = Manifest.Hash(Path.Combine(stage, record));
        Manifest.Write(stage, all);
    }

    /// <summary>
    /// Deletes the generated files of the previous folder, and the folder when nothing else is in it. Returns the
    /// files that stay: the generator did not write them.
    /// </summary>
    public static List<string> Remove(string dir)
    {
        var written = Manifest.Read(Path.Combine(dir, ".manifest")).Keys.Concat(Records).Append(".manifest").ToHashSet(StringComparer.Ordinal);
        foreach (var rel in Files(dir).Where(written.Contains).ToList()) File.Delete(Path.Combine(dir, rel));
        foreach (var d in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).Append(dir).ToList())
            if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        return Directory.Exists(dir) ? Files(dir).ToList() : [];
    }

    static string Statement(Config config) =>
        $"Generated by the SDK generator: {config.GeneratedFolder}/ is rewritten on every run, so do not edit this file. Change the configuration or a company file, then generate.";

    /// <summary>GENERATED.json's word for the whole folder, for a folder with a name of its own.</summary>
    public static IEnumerable<(string Key, string Value)> Fields(Config config) => config.GeneratedFolder == Default ? [] :
        [("generated", $"Generated by the SDK generator: every file of {config.GeneratedFolder}/ is rewritten on every run, so do not edit one. Change {Path.GetFileName(config.File)} or a company file, then generate."), ("folder", config.GeneratedFolder)];

    /// <summary>The statement at the top of every file that has none, for a folder with a name of its own.</summary>
    public static void Mark(Config config, string stage)
    {
        if (config.GeneratedFolder == Default) return;
        foreach (var rel in Files(stage).ToList()) Mark(config, stage, rel);
    }

    public static void Mark(Config config, string stage, string rel)
    {
        if (config.GeneratedFolder == Default) return;
        var line = Path.GetExtension(rel) switch
        {
            ".props" or ".targets" or ".csproj" => $"<!-- {Statement(config)} -->\n",
            // A blank line, or PowerShell does not find the script's help below.
            ".ps1" => $"# {Statement(config)}\n\n",
            ".sh" or ".yml" => $"# {Statement(config)}\n",
            // A link definition: no Markdown viewer shows it, and the readme goes into the package.
            ".md" => $"[//]: # ({Statement(config)})\n\n",
            _ => rel == "modules.txt" ? $"# {Statement(config)}\n" : null,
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
