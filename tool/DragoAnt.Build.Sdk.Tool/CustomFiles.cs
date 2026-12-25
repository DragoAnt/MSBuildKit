using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The folder company/ beside the configuration: the package carries it whole, and the SDK imports
/// init.props, init.targets (Layout.HookFiles) and the files of a repository's team when they are there. The rest is imported by them, or read by the company's own MSBuild.
/// </summary>
internal static class CustomFiles
{
    /// <summary>The company's MSBuild files, relative to the configuration.</summary>
    public static IReadOnlyList<string> Files(Config config) => !Directory.Exists(config.CompanyFolder) ? []
        : Tree.Files(config.CompanyFolder).Where(f => Path.GetExtension(f) is ".props" or ".targets")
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
        problems.AddRange(TeamFiles(config).Select(f => (Name: Path.GetFileName(f), Lower: Path.GetFileName(f).ToLowerInvariant())).Where(f => f.Name != f.Lower || !Regex.IsMatch(Path.GetFileNameWithoutExtension(f.Name), "^[a-z0-9._-]+$"))
            .Select(f => f.Name != f.Lower ? $"company/teams/{f.Name}: rename it to {f.Lower}: the SDK looks for a team's files in lower case, and Linux finds no other" : $"company/teams/{f.Name}: name it with letters, digits and . _ - only"));
        problems.AddRange(LevelProblems(config));
        if (problems.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, problems));
    }

    /// <summary>The teams of company/teams/, by the name of their files.</summary>
    public static IReadOnlyList<string> Teams(Config config) => TeamFiles(config).Select(f => Path.GetFileNameWithoutExtension(f)).Distinct().Order(StringComparer.Ordinal).ToList();

    static IEnumerable<string> TeamFiles(Config config) => !Directory.Exists(Path.Combine(config.CompanyFolder, "teams")) ? []
        : Directory.EnumerateFiles(Path.Combine(config.CompanyFolder, "teams")).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".props" or ".targets" or ".globalconfig").Order(StringComparer.Ordinal);

    /// <summary>Between two global configs the higher global_level wins, and of two on one level the compiler drops both rules.</summary>
    static IEnumerable<string> LevelProblems(Config config)
    {
        const string company = "init.globalconfig";
        static int Level(string text) => Regex.Match(text, @"(?im)^\s*global_level\s*=\s*(-?[0-9]+)") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
        var texts = Teams(config).Select(t => $"teams/{t}.globalconfig").Append(company).Where(f => File.Exists(Path.Combine(config.CompanyFolder, f)))
            .ToDictionary(f => f, f => File.ReadAllText(Path.Combine(config.CompanyFolder, f)));
        foreach (var (file, text) in texts)
        {
            if (!Regex.IsMatch(text, @"(?im)^\s*is_global\s*=\s*true\s*$")) yield return $"company/{file}: no line 'is_global = true', so the compiler takes no rule of it";
            if (file != company && texts.TryGetValue(company, out var other) && Level(text) <= Level(other))
                yield return $"company/{file}: its global_level {Level(text)} does not win over company/{company}; write 'global_level = {Level(other) + 1}'";
        }
    }
}
