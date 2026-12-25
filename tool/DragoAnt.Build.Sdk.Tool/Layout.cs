namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// One layout in the repository and in the package: the generated folder is the package's Sdk/ (Sdk.props, Sdk.targets, a
/// folder per module), and company/ stands beside it, so a file finds another by the same relative path in both.
/// </summary>
internal static class Layout
{
    public static readonly string[] HookFiles = ["before-sdk.props", "after-sdk.props", "before-sdk.targets", "after-sdk.targets"];

    /// <summary>Whether the package carries a file of the generated folder in Sdk/; the rest is the package project.</summary>
    static bool InSdk(Config config, string path) =>
        path is "Sdk.props" or "Sdk.targets" || path.Contains('/') && path.StartsWith(config.Prefix + ".", StringComparison.Ordinal);

    static IEnumerable<string> Files(string dir) => !Directory.Exists(dir) ? []
        : Tree.Files(dir).Select(f => Config.Normal(Path.GetRelativePath(dir, f))).Order(StringComparer.Ordinal);

    /// <summary>The generated copy and the company's files, at their paths in the package.</summary>
    public static IEnumerable<(string PackagePath, string File)> PackageFiles(Config config) =>
        Files(config.GeneratedPath).Where(f => InSdk(config, f)).Select(f => ("Sdk/" + f, Path.Combine(config.GeneratedPath, f)))
            .Concat(Files(config.CompanyFolder).Select(f => ("company/" + f, Path.Combine(config.CompanyFolder, f))));

    /// <summary>Every text file of the staged copy with LF line ends, so gen/ is the same on every OS (a kit checked out with CRLF included).</summary>
    public static void NormalizeLineEnds(string stage)
    {
        foreach (var file in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            if (!bytes.AsSpan().Contains((byte)'\r')) continue;
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            File.WriteAllBytes(file, System.Text.Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));
        }
    }
}
