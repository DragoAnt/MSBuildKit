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

    /// <summary>
    /// The rule files (.globalconfig) of company/: init's, a team's by its name, any other one by the MSBuild file that includes it. For a rule two of them set the
    /// higher global_level wins, and on one level the compiler drops both, so of the files one repository loads each is above those of the levels its own file imports.
    /// </summary>
    static IEnumerable<string> LevelProblems(Config config)
    {
        const string company = "company/init.globalconfig";
        if (!Directory.Exists(config.CompanyFolder)) return [];
        var problems = new List<string>();
        var levels = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in Tree.Files(config.CompanyFolder).Where(f => Path.GetExtension(f) == ".globalconfig").Select(f => Config.Normal(Path.GetRelativePath(config.Directory, f))).Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(config.FullPath(file));
            levels[file] = Regex.Match(text, @"(?im)^\s*global_level\s*=\s*(-?[0-9]+)") is { Success: true } m && int.TryParse(m.Groups[1].Value, out var level) ? level : 0;
            if (!Regex.IsMatch(text, @"(?im)^\s*is_global\s*=\s*true\s*$")) problems.Add($"{file}: no line 'is_global = true', so the compiler takes no rule of it");
            if (levels[file] is < 0 or > 99) problems.Add($"{file}: its global_level {levels[file]} is not between 0 and 99, above the SDK's rule files and below a .globalconfig of the repository's own (100)");
        }

        var includes = Files(config).ToDictionary(f => f, f => Included(config, f).ToList());
        problems.AddRange(includes.SelectMany(i => i.Value.Where(r => !levels.ContainsKey(r)).Select(r => $"{i.Key}: includes {Path.GetFileName(r)}, and there is no such file")));
        problems.AddRange(includes.Where(i => i.Key.EndsWith(".targets", StringComparison.Ordinal)).SelectMany(i => i.Value.Select(r => $"{i.Key}: includes {Path.GetFileName(r)} too late: the compiler's targets have read the list before a .targets file of company/; move the line to a .props file")));
        bool Loads(string file) => file == company || file.StartsWith("company/teams/", StringComparison.Ordinal) || includes.Values.Any(i => i.Contains(file));
        problems.AddRange(levels.Keys.Where(f => !Loads(f)).Select(f => $"{f}: no file of company/ includes it, so no build reads it; add <GlobalAnalyzerConfigFiles Include=\"$(MSBuildThisFileDirectory){Path.GetFileName(f)}\" /> to {Path.ChangeExtension(f, ".props")}"));

        List<string> Of(IEnumerable<string> files) => files.SelectMany(f => includes[f]).Where(levels.ContainsKey).ToList();
        HashSet<string> Reached(params string[] files) => OwnChecks.Reached(config, files, imports: true, []);
        foreach (var team in Teams(config).Append(""))
        {
            var chain = Reached($"teams/{team}.props", $"teams/{team}.targets");
            var everyones = Of(Reached(Loaded(config)).Except(chain)).Append(company).Where(levels.ContainsKey).ToList();
            var own = $"company/teams/{team}.globalconfig";
            var above = chain.SelectMany(f => includes[f].Where(levels.ContainsKey).SelectMany(r => Of(Reached(f["company/".Length..]).Where(b => b != f)).Concat(everyones).Select(b => (Upper: r, Lower: b)))).ToList();
            if (levels.ContainsKey(own)) above.AddRange(Of(chain).Concat(everyones).Select(b => (own, b)));
            foreach (var pairs in above.Where(p => p.Upper != p.Lower && levels[p.Upper] <= levels[p.Lower]).GroupBy(p => p.Upper))
            {
                var over = pairs.MaxBy(p => levels[p.Lower]).Lower;
                problems.Add($"{pairs.Key}: its global_level {levels[pairs.Key]} does not win over {over}; write 'global_level = {levels[over] + 1}'");
            }
            foreach (var same in Of(chain).Concat(everyones).Distinct().Where(f => !above.Any(p => p.Upper == f && levels[p.Lower] == levels[f])).GroupBy(f => levels[f]).Where(g => g.Count() > 1))
                problems.Add($"{string.Join(" and ", same.Order(StringComparer.Ordinal))}: both have global_level {same.Key} and {(team.Length > 0 ? $"the team {team}" : "every repository")} loads both, so the compiler drops a rule that both set; give each a level of its own");
        }
        return problems.Distinct();
    }

    /// <summary>The rule files an MSBuild file of the company includes, relative to the configuration.</summary>
    static IEnumerable<string> Included(Config config, string file) =>
        Regex.Matches(Inventory.StripComments(File.ReadAllText(config.FullPath(file))), @"<GlobalAnalyzerConfigFiles\s[^>]*?\bInclude=""\$\(MSBuildThisFileDirectory\)([^""$;*]+)""")
            .Select(m => Config.Normal(Path.GetRelativePath(config.Directory, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(config.FullPath(file))!, m.Groups[1].Value)))));
}
