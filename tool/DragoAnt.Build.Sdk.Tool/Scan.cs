namespace DragoAnt.Build.Sdk.Tool;

/// <summary>The kit's names in a folder, any case, in file names and contents.</summary>
internal static class Scan
{
    public const string Notice = "THIRD-PARTY-NOTICES.txt";

    /// <summary>
    /// "&lt;path&gt;:&lt;line&gt;: &lt;text&gt;" per finding; the licence notice is exempt unless strict.
    /// </summary>
    public static IEnumerable<string> Find(string root, IReadOnlyList<string> names, bool strict)
    {
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var rel = Config.Normal(Path.GetRelativePath(root, file));
            if (rel.StartsWith(".git/", StringComparison.Ordinal)) continue;
            if (names.Any(n => rel.Contains(n, StringComparison.OrdinalIgnoreCase))) yield return $"{rel}: the file name";
            if (!strict && Path.GetFileName(rel) == Notice) continue;
            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file));
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
                if (names.Any(n => lines[i].Contains(n, StringComparison.OrdinalIgnoreCase)))
                    yield return $"{rel}:{i + 1}: {lines[i].TrimEnd('\r').Trim()}";
        }
    }
}
