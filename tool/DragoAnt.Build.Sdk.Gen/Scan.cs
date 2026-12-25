namespace DragoAnt.Build.Sdk.Gen;

/// <summary>da-sdk-gen scan: the kit's names in a folder, any case, in file names and contents. Exit 0 clean, 1 found.</summary>
internal static class Scan
{
    public const string Notice = "THIRD-PARTY-NOTICES.txt";

    /// <summary>
    /// "&lt;path&gt;:&lt;line&gt;: &lt;text&gt;" per finding; the licence notice is exempt unless strict, and so is the line of a
    /// .NET tool manifest that names the tool's package (toolPackage) or its command: a repository must name them to install it.
    /// A word (the tool command's first part) is found as a whole word only, and anywhere but in a tool manifest.
    /// </summary>
    public static IEnumerable<string> Find(string root, IReadOnlyList<string> names, bool strict, string? toolPackage = null, IReadOnlyList<string>? words = null)
    {
        var word = words is { Count: > 0 }
            ? new System.Text.RegularExpressions.Regex(@"\b(" + string.Join("|", words.Select(System.Text.RegularExpressions.Regex.Escape)) + @")\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            : null;
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var rel = Config.Normal(Path.GetRelativePath(root, file));
            if (rel.StartsWith(".git/", StringComparison.Ordinal)) continue;
            var manifest = Path.GetFileName(rel) == "dotnet-tools.json";
            if (names.Any(n => rel.Contains(n, StringComparison.OrdinalIgnoreCase)) || word?.IsMatch(rel) == true) yield return $"{rel}: the file name";
            if (!strict && Path.GetFileName(rel) == Notice) continue;
            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file));
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
                if ((names.Any(n => lines[i].Contains(n, StringComparison.OrdinalIgnoreCase))
                     && !(toolPackage != null && manifest
                          && (lines[i].Contains('"' + toolPackage + '"', StringComparison.OrdinalIgnoreCase) || lines[i].Contains('"' + Kit.ToolCommand + '"', StringComparison.Ordinal))))
                    || (!manifest && word?.IsMatch(lines[i]) == true))
                    yield return $"{rel}:{i + 1}: {lines[i].TrimEnd('\r').Trim()}";
        }
    }

    public static int Run(string? folder, bool strict, string? kitRoot, TextWriter output, TextWriter error)
    {
        if (folder == null || !Directory.Exists(folder))
        {
            error.WriteLine("usage: da-sdk-gen scan <folder> [--strict] [--kit <checkout>]");
            return 2;
        }
        var kit = Kit.Load(kitRoot);
        var found = Find(folder, kit.OwnNames(), strict, kit.ToolPackage, Kit.OwnWords).ToList();
        foreach (var f in found) output.WriteLine(f);
        if (found.Count == 0)
        {
            output.WriteLine($"da-sdk-gen scan: no name of the kit in {folder}{(strict ? "" : $" ({Notice} aside)")}");
            return 0;
        }
        error.WriteLine($"da-sdk-gen scan: {found.Count} finding(s) of the kit's names ({string.Join(", ", kit.OwnNames())}, the word {string.Join(", ", Kit.OwnWords)})");
        return 1;
    }
}
