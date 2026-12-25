using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The folder company/ beside the configuration: the package carries it whole as Sdk/custom/company/, and the SDK imports
/// its four hook files (Layout.HookFiles) when they are there. The rest is imported by them, or read by the company's own MSBuild.
/// </summary>
internal static class CustomFiles
{
    /// <summary>The company's MSBuild files, relative to the configuration.</summary>
    public static IReadOnlyList<string> Files(Config config) => !Directory.Exists(config.CompanyFolder) ? []
        : Directory.EnumerateFiles(config.CompanyFolder, "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets")
            .Select(f => Config.Normal(Path.GetRelativePath(config.Directory, f))).Order(StringComparer.Ordinal).ToList();

    /// <summary>MSBuild lets a later file replace a target in silence, so a company file that defines one of the SDK's stops the run.</summary>
    public static void Check(Config config, Inventory copy)
    {
        var problems = new List<string>();
        foreach (var path in Files(config))
        {
            var text = Inventory.StripComments(File.ReadAllText(config.FullPath(path)));
            foreach (Match m in Regex.Matches(text, @"<Target\b[^>]*?\bName=""([^""]+)""", RegexOptions.Singleline))
                // MSBuild reads the names of targets in any case.
                if (copy.Targets.FirstOrDefault(t => string.Equals(t.Key, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) is { Key: not null } sdks)
                    problems.Add($"{path}:{Inventory.LineOf(text, m.Index)}: redefines the SDK's target {sdks.Key} ({sdks.Value}); hook into it with BeforeTargets/AfterTargets instead");
        }
        if (problems.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, problems));
    }
}
