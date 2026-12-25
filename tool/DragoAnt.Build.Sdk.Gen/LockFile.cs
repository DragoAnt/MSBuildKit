using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The lock beside a configuration (modules.yml: modules.lock; sdk.conf: sdk.lock), the generator's one record: the kit and
/// tool that wrote the generated folder, the modules with their version, the features, and the SHA-256 of each generated file.
/// </summary>
internal sealed record LockFile(string Configuration, string Folder, string Kit, string ToolVersion, string ToolHash, IReadOnlyList<string> Parts, SortedDictionary<string, string> Files)
{
    const string Format = "1";

    public static string PathOf(string config) => System.IO.Path.ChangeExtension(config, ".lock");

    /// <summary>The configuration's lock, or null; refuses the lock of another configuration that shares its name (modules.yml, modules.conf).</summary>
    public static LockFile? Read(Config config)
    {
        var locked = Read(PathOf(config.File));
        var mine = System.IO.Path.GetFileName(config.File);
        if (locked != null && locked.Configuration != mine && File.Exists(config.FullPath(locked.Configuration)))
            throw new ConfigException($"{System.IO.Path.GetFileName(PathOf(config.File))} is the lock of {locked.Configuration}; {mine} would share it, so give one of the two another name");
        return locked;
    }

    public static LockFile? Read(string file)
    {
        if (!File.Exists(file)) return null;
        var errors = new List<string>();
        var lines = YamlLines.Read(File.ReadAllLines(file), errors);
        string One(string key) => lines.FirstOrDefault(l => l.Key == key).Value ?? "";
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var whole = true;
        foreach (var (_, value, _) in lines.Where(l => l.Key == "files"))
            if (value.LastIndexOf(' ') is > 0 and var i) files[value[..i]] = value[(i + 1)..];
            else whole = false;
        // The folder and the paths are deleted and moved by, so nothing outside a plain folder beside the configuration is taken.
        whole &= One("lock") == Format && files.Count > 0 && One("configuration") is { Length: > 0 } c && c == System.IO.Path.GetFileName(c)
            && GeneratedFolder.Problem(One("folder"), [], "") == null
            && files.Keys.All(p => !System.IO.Path.IsPathRooted(p) && !p.Contains('\\') && !p.Contains(':') && !p.Split('/').Any(s => s is "" or "." or ".."));
        if (errors.Count > 0 || !whole)
            throw new ConfigException($"{System.IO.Path.GetFileName(file)} is not a lock this tool wrote{(errors.Count > 0 ? $" ({errors[0]})" : "")}; restore it from source control");
        return new LockFile(One("configuration"), One("folder"), One("kit"), One("tool"), One("tool-sha256"),
            lines.Where(l => l.Key is "modules" or "features").Select(l => l.Key == "modules" ? Regex.Replace(l.Value, @" \S+ ", " ") : l.Value).ToList(), files);
    }

    static string State(Selection selection, string module) => selection.Modules[module] switch { "on" => "default", "off" => "optional", var s => s };

    static IEnumerable<string> FeaturesOf(Kit kit, Selection selection) => kit.Features.Select(f => f.Name).Where(selection.FeaturesIn.Contains);

    /// <summary>What the lock says of the configuration, its modules and features that this generation does not, or null.</summary>
    public string? Stale(Kit kit, Config config, Selection selection)
    {
        if (Configuration != System.IO.Path.GetFileName(config.File)) return $"names the configuration {Configuration}";
        var now = selection.Kept.Select(m => $"{m.Name} {State(selection, m.Name)}").Concat(FeaturesOf(kit, selection)).ToList();
        return now.SequenceEqual(Parts) ? null : $"does not list the modules and features of the copy ({string.Join(", ", now.Except(Parts).Concat(Parts.Except(now)).DefaultIfEmpty("their order"))})";
    }

    public static void Write(Kit kit, Config config, Selection selection, SortedDictionary<string, string> files)
    {
        var name = System.IO.Path.GetFileName(config.File);
        var sb = new StringBuilder($"# Written by the SDK generator: what {config.GeneratedFolder}/ was generated with from {name}, and the hash of each file. Do not edit.\n");
        void Line(string key, string value) => sb.Append($"{key}: {value}\n");
        Line("lock", Format);
        Line("configuration", name);
        Line("folder", config.GeneratedFolder);
        Line("kit", kit.Describe);
        Line("commit", kit.Commit);
        if (kit.Dirty) Line("dirty", "true");
        Line("tool", Gen.Kit.ToolVersion);
        Line("tool-sha256", Gen.Kit.ToolHash);
        // A local build of the tool cannot be restored from a feed, so its output cannot be reproduced from a release.
        Line("tool-build", Gen.Kit.ToolIsRelease ? "release" : "local");
        sb.Append($"\n# <module>: <version> <required|default|optional>; the switch is {config.PropertyPrefix}Module_<module>.\nmodules:\n");
        foreach (var m in selection.Kept)
            sb.Append($"  {m.Name}: {kit.Version} {State(selection, m.Name)}\n");
        var features = FeaturesOf(kit, selection).ToList();
        if (features.Count > 0) sb.Append("\nfeatures:\n");
        foreach (var f in features) sb.Append($"  - {f}\n");
        sb.Append("\nfiles:\n");
        foreach (var (path, hash) in files) sb.Append($"  {path}: {hash}\n");
        File.WriteAllText(PathOf(config.File), sb.ToString());
    }

    /// <summary>The generated files of a folder, by path; a text file hashes with LF line ends, as a CRLF checkout of it does.</summary>
    public static SortedDictionary<string, string> Hashes(string dir)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Config.Normal(System.IO.Path.GetRelativePath(dir, file));
            if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
            var bytes = File.ReadAllBytes(file);
            if (!bytes.AsSpan(0, Math.Min(bytes.Length, 8000)).Contains((byte)0)) bytes = [.. bytes.Where((b, i) => b != '\r' || i + 1 == bytes.Length || bytes[i + 1] != '\n')];
            result[rel] = Convert.ToHexStringLower(SHA256.HashData(bytes));
        }
        return result;
    }

    public sealed record Difference(string Kind, string Path);

    public static IEnumerable<Difference> Compare(IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> now)
    {
        foreach (var (path, hash) in now)
            if (!was.TryGetValue(path, out var old)) yield return new Difference("added", path);
            else if (old != hash) yield return new Difference("changed", path);
        foreach (var path in was.Keys.Where(p => !now.ContainsKey(p))) yield return new Difference("removed", path);
    }
}
