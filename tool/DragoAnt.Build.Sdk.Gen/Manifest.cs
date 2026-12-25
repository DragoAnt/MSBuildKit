using System.Security.Cryptography;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// gen/.manifest: "&lt;sha256&gt;  &lt;path&gt;" per generated file, sorted by path. GENERATED.json (it names the kit commit) and
/// the changes page (it compares with the generation before) are left out, unless the folder has a name of its own (GeneratedFolder.Seal).
/// </summary>
internal static class Manifest
{
    public static SortedDictionary<string, string> Of(string dir)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Config.Normal(Path.GetRelativePath(dir, file));
            if (rel is ".manifest" or ".features" or "GENERATED.json" or Upgrade.ChangesFile || rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
            result[rel] = Hash(file);
        }
        return result;
    }

    public static SortedDictionary<string, string> Read(string file)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadAllLines(file))
        {
            var i = line.IndexOf("  ", StringComparison.Ordinal);
            if (i > 0) result[line[(i + 2)..]] = line[..i];
        }
        return result;
    }

    public static string Hash(string file)
    {
        using var s = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }

    public static void Write(string dir, SortedDictionary<string, string>? files = null) =>
        File.WriteAllText(Path.Combine(dir, ".manifest"), string.Concat((files ?? Of(dir)).Select(kv => $"{kv.Value}  {kv.Key}\n")));

    public sealed record Difference(string Kind, string Path);

    public static IEnumerable<Difference> Compare(IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> now)
    {
        foreach (var (path, hash) in now)
            if (!was.TryGetValue(path, out var old)) yield return new Difference("added", path);
            else if (old != hash) yield return new Difference("changed", path);
        foreach (var path in was.Keys.Where(p => !now.ContainsKey(p))) yield return new Difference("removed", path);
    }
}
