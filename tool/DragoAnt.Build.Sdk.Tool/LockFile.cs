using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The lock beside a configuration (modules.yml: modules.lock): the tool and the content that wrote the generated
/// folder, and the SHA-256 of each file, so a file changed by hand is told from one another tool wrote.
/// </summary>
internal sealed record LockFile(string Tool, string Sdk, SortedDictionary<string, string> Files)
{
    public static string PathOf(string config) => System.IO.Path.ChangeExtension(config, ".lock");

    public static LockFile? Read(string config)
    {
        var file = PathOf(config);
        if (!File.Exists(file)) return null;
        var text = File.ReadAllText(file).Replace("\r\n", "\n");
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(text, "^  (.+): ([0-9a-f]{64})$", RegexOptions.Multiline)) files[m.Groups[1].Value] = m.Groups[2].Value;
        string One(string key) => Regex.Match(text, $"^{key}: (.+)$", RegexOptions.Multiline).Groups[1].Value;
        var (tool, sdk) = (One("tool"), One("sdk"));
        // The paths are deleted by, so nothing outside the generated folder is taken.
        if (tool.Length == 0 || sdk.Length == 0 || files.Count == 0 || new LockFile(tool, sdk, files).Text(config) != text
            || files.Keys.Any(p => System.IO.Path.IsPathRooted(p) || p.Contains('\\') || p.Contains(':') || p.Split('/').Any(s => s is "" or "." or "..")))
            throw new ConfigException($"{System.IO.Path.GetFileName(file)} is not a lock this tool wrote; restore it from source control");
        return new LockFile(tool, sdk, files);
    }

    public string Text(string config)
    {
        var sb = new StringBuilder($"# Written by the SDK generator from {System.IO.Path.GetFileName(config)}: the tool, the content, and the hash of each generated file. Do not edit.\ntool: {Tool}\nsdk: {Sdk}\nfiles:\n");
        foreach (var (path, hash) in Files) sb.Append($"  {path}: {hash}\n");
        return sb.ToString();
    }

    /// <summary>The files of a folder, by path; a text file hashes with LF line ends, as a CRLF checkout of it does.</summary>
    public static SortedDictionary<string, string> Hashes(string dir)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(dir)) return result;
        foreach (var file in Tree.Files(dir))
        {
            var rel = Config.Normal(System.IO.Path.GetRelativePath(dir, file));
            if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
            var bytes = File.ReadAllBytes(file);
            if (!bytes.AsSpan(0, Math.Min(bytes.Length, 8000)).Contains((byte)0)) bytes = [.. bytes.Where((b, i) => b != '\r' || i + 1 == bytes.Length || bytes[i + 1] != '\n')];
            result[rel] = Convert.ToHexStringLower(SHA256.HashData(bytes));
        }
        return result;
    }
}
