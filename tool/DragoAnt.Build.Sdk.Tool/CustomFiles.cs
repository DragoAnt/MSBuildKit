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
            foreach (var (name, line) in Targets(text))
                // MSBuild reads the names of targets in any case.
                if (copy.Targets.FirstOrDefault(t => string.Equals(t.Key, name, StringComparison.OrdinalIgnoreCase)) is { Key: not null } sdks)
                    problems.Add($"{path}:{line}: redefines the SDK's target {sdks.Key} ({sdks.Value}); hook into it with BeforeTargets/AfterTargets instead");
        }
        problems.AddRange(TeamFiles(config).Select(f => (Name: Path.GetFileName(f), Lower: Path.GetFileName(f).ToLowerInvariant())).Where(f => f.Name != f.Lower || !Regex.IsMatch(Path.GetFileNameWithoutExtension(f.Name), "^[a-z0-9._-]+$"))
            .Select(f => f.Name != f.Lower ? $"company/teams/{f.Name}: rename it to {f.Lower}: the SDK looks for a team's files in lower case, and Linux finds no other" : $"company/teams/{f.Name}: name it with letters, digits and . _ - only"));
        problems.AddRange(CompanyValues.SetAgain(config));
        problems.AddRange(Families(config).Select(f => Path.GetFileName(f)).Where(f => !Regex.IsMatch(f, @"^[a-z0-9._-]+\.targets$")).Select(f => $"company/implicit-packages/{f}: name it <family>.targets, in lower case, with letters, digits and . _ - only"));
        problems.AddRange(LevelProblems(config));
        problems.AddRange(UnusedFiles(config));
        problems.AddRange(TwiceDefined(config).Distinct());
        if (config.Team.Length > 0 && !Teams(config).Contains(config.Team.ToLowerInvariant()))
            problems.Add($"team '{config.Team}': no file company/teams/{config.Team.ToLowerInvariant()}.props, .targets or .globalconfig; the teams: {(Teams(config) is { Count: > 0 } teams ? string.Join(", ", teams) : "none")}");
        if (problems.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, problems));
    }

    static IEnumerable<(string Name, int Line)> Targets(string text) =>
        Regex.Matches(text, @"<Target\b[^>]*?\bName=""([^""]+)""", RegexOptions.Singleline).Select(m => (m.Groups[1].Value, Inventory.LineOf(text, m.Index)));

    /// <summary>A name the SDK looks for, spelled so that only a file system that ignores case finds it.</summary>
    public static IEnumerable<string> CaseProblems(Config config)
    {
        static IEnumerable<string> In(string dir, string at, params string[] names) => !Directory.Exists(dir) ? []
            : Directory.EnumerateFileSystemEntries(dir).Select(f => Path.GetFileName(f)).Where(f => !names.Contains(f) && names.Contains(f, StringComparer.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)
                .Select(f => $"{at}{f}: rename it to {f.ToLowerInvariant()}: the SDK looks for it in lower case, and Linux finds no other");
        return In(config.Directory, "", "company").Concat(In(config.CompanyFolder, "company/", [.. Layout.HookFiles, "init.globalconfig", "package.icon.png", "folder-readme.md", "teams", "implicit-packages"]));
    }

    /// <summary>The MSBuild files right in company/ that no other company file names, by an Import (wildcards and properties in it included) or a property.</summary>
    static IEnumerable<string> UnusedFiles(Config config)
    {
        var texts = Files(config).ToDictionary(f => f, f => Inventory.StripComments(File.ReadAllText(config.FullPath(f))));
        foreach (var file in texts.Keys.Where(f => f.Count(c => c == '/') == 1 && !Layout.HookFiles.Contains(Path.GetFileName(f))))
        {
            var name = Path.GetFileName(file);
            bool Names(string text) => Regex.IsMatch(text, $@"(?<![A-Za-z0-9_.-]){Regex.Escape(name)}(?![A-Za-z0-9_.-])")
                || Regex.Matches(text, @"<Import\s[^>]*?\bProject=""([^""]+)""").Select(m => Regex.Replace(m.Groups[1].Value, @"\$\((?:[^()]|\([^()]*\))*\)", "*").Split('/', '\\')[^1])
                    .Any(p => p.Trim('*').Length > 0 && Regex.IsMatch(name, "^" + Regex.Escape(p).Replace(@"\*", ".*").Replace(@"\?", ".") + "$"));
            if (!texts.Any(t => t.Key != file && Names(t.Value))) yield return $"{file}: nothing imports it, so no build reads it; rename it to init{Path.GetExtension(name)} or import it";
        }
    }

    /// <summary>MSBuild keeps the target it reads last, the company's before a team's: no two files one repository loads define the same.</summary>
    static IEnumerable<string> TwiceDefined(Config config)
    {
        foreach (var team in Teams(config).Append(""))
        {
            var defined = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in OwnChecks.Reached(config, [.. Loaded(config), $"teams/{team}.props", $"teams/{team}.targets"], imports: true, []).Order(StringComparer.Ordinal))
                foreach (var (name, line) in Targets(Inventory.StripComments(File.ReadAllText(config.FullPath(file)))).DistinctBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
                    if (!defined.TryAdd(name, $"{file}:{line}"))
                        yield return $"{defined[name]} and {file}:{line} both define the target {name}, and MSBuild keeps only the one read last; give each a name of its own";
        }
    }

    /// <summary>The teams of company/teams/, by the name of their files.</summary>
    public static IReadOnlyList<string> Teams(Config config) => TeamFiles(config).Select(f => Path.GetFileNameWithoutExtension(f)).Distinct().Order(StringComparer.Ordinal).ToList();

    /// <summary>The package families of the company, a file each, relative to the configuration.</summary>
    public static IReadOnlyList<string> Families(Config config) => Files(config).Where(f => f.StartsWith("company/implicit-packages/", StringComparison.Ordinal)).ToList();

    /// <summary>The files every repository loads, relative to company/: the hook files and the package families.</summary>
    public static string[] Loaded(Config config) => [.. Layout.HookFiles, .. Families(config).Select(f => f["company/".Length..])];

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
