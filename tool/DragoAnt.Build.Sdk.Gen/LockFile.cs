using System.Security.Cryptography;
using System.Text;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The lock beside a configuration (modules.yml: modules.lock; sdk.conf: sdk.lock), the generator's one record: the kit and
/// tool that wrote the generated folder, the modules with their version, the features, and the SHA-256 of each generated file.
/// </summary>
internal sealed record LockFile(string Configuration, string Folder, string Kit, string ToolVersion, string ToolHash, SortedDictionary<string, string> Files)
{
    const string Format = "1";

    public static string PathOf(Config config) => System.IO.Path.ChangeExtension(config.File, ".lock");

    public static LockFile? Read(Config config) => Read(PathOf(config));

    public static LockFile? Read(string file)
    {
        if (!File.Exists(file)) return null;
        var errors = new List<string>();
        var lines = YamlLines.Read(File.ReadAllLines(file), errors);
        string One(string key) => lines.FirstOrDefault(l => l.Key == key).Value ?? "";
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (_, value, _) in lines.Where(l => l.Key == "files"))
            files[value[..value.LastIndexOf(' ')]] = value[(value.LastIndexOf(' ') + 1)..];
        if (errors.Count > 0 || One("lock") != Format || One("folder").Length == 0 || files.Count == 0)
            throw new ConfigException($"{System.IO.Path.GetFileName(file)} is not a lock this tool wrote{(errors.Count > 0 ? $" ({errors[0]})" : "")}; restore it from source control");
        return new LockFile(One("configuration"), One("folder"), One("kit"), One("tool"), One("tool-sha256"), files);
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
            sb.Append($"  {m.Name}: {kit.Version} {selection.Modules[m.Name] switch { "on" => "default", "off" => "optional", var s => s }}\n");
        var features = kit.Features.Where(f => selection.FeaturesIn.Contains(f.Name)).ToList();
        if (features.Count > 0) sb.Append("\nfeatures:\n");
        foreach (var f in features) sb.Append($"  - {f.Name}\n");
        sb.Append("\nfiles:\n");
        foreach (var (path, hash) in files) sb.Append($"  {path}: {hash}\n");
        File.WriteAllText(PathOf(config), sb.ToString());
    }

    /// <summary>The generated files of a folder, by path.</summary>
    public static SortedDictionary<string, string> Hashes(string dir)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Config.Normal(System.IO.Path.GetRelativePath(dir, file));
            if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
            using var s = File.OpenRead(file);
            result[rel] = Convert.ToHexStringLower(SHA256.HashData(s));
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
