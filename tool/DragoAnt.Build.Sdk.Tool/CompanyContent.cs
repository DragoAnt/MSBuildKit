using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>One PackageVersion element: its ids, its version property, and whether a condition of its own or its group's decides on it.</summary>
internal sealed record PackageList(string File, IReadOnlyList<string> Ids, string Property, bool Conditional);

/// <summary>What da-sdk test reads in company/ and holds against the copy: a file a company adds is checked with no test of its own.</summary>
internal static class CompanyContent
{
    /// <summary>The literals a file of company/ and the files it imports write, in the order MSBuild gives them effect: a value, or a part of a list that adds up.</summary>
    public static IEnumerable<(string Name, string Value, bool InList, string File)> Literals(Config config, string file)
    {
        var values = new Dictionary<string, (string Value, string File)>(StringComparer.OrdinalIgnoreCase);
        var parts = new List<(string, string, bool, string)>();
        if (!File.Exists(Path.Combine(config.CompanyFolder, file))) yield break;
        foreach (var f in OwnChecks.Reached(config, [file], imports: true, []))
            foreach (var p in XDocument.Load(config.FullPath(f)).Root!.Elements().Where(g => g.Name.LocalName == "PropertyGroup" && g.Attribute("Condition") == null).SelectMany(g => g.Elements()))
            {
                var (name, condition) = (p.Name.LocalName, p.Attribute("Condition")?.Value);
                if (p.Value.Contains($"$({name})", StringComparison.OrdinalIgnoreCase))
                {
                    if (condition == null) parts.AddRange(p.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(v => !v.Contains("$(", StringComparison.Ordinal)).Select(v => (name, v, true, f)));
                }
                else if (Regex.IsMatch(p.Value, @"[$@%]\(")) continue;
                else if (condition == null) values[name] = (p.Value.Trim(), f);
                else if (Regex.IsMatch(condition, @"^\s*'\$\(" + Regex.Escape(name) + @"\)'\s*==\s*''\s*$", RegexOptions.IgnoreCase)) values.TryAdd(name, (p.Value.Trim(), f));
            }
        foreach (var (name, v) in values) yield return (name, v.Value, false, v.File);
        foreach (var p in parts) yield return p;
    }

    /// <summary>The package lists of the SDK and of the company, but for a team's.</summary>
    public static IReadOnlyList<PackageList> Lists(Config config) => Layout.PackageFiles(config)
        .Where(f => Path.GetExtension(f.File) is ".props" or ".targets" && !f.PackagePath.StartsWith("company/teams/", StringComparison.Ordinal))
        .SelectMany(f => XDocument.Load(f.File).Descendants().Where(e => e.Name.LocalName == "PackageVersion" && e.Attribute("Include") is { } i && !i.Value.Contains("@(", StringComparison.Ordinal))
            .Select(e => new PackageList(f.PackagePath, e.Attribute("Include")!.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), e.Attribute("VersionProperty")?.Value ?? "", e.AncestorsAndSelf().Any(a => a.Attribute("Condition") != null)))).ToList();

    public static List<string> Twice(Config config) => Lists(config).Where(l => !l.Conditional).SelectMany(l => l.Ids.Select(id => (id, l.File))).GroupBy(p => p.id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
        .Select(g => $"{g.Key}: {string.Join(" and ", g.Select(p => p.File))}").ToList();

    /// <summary>A literal of company/init.props in a generated file: a value has one home. What the kit's own source says too, and what the configuration says, is no company's.</summary>
    public static List<string> Leaks(Kit kit, Config config)
    {
        if (!File.Exists(config.Values)) return [];
        var source = string.Concat(Tree.Files(kit.Source).Select(File.ReadAllText));
        var said = config.Lines.Select(l => l.Value).Append(config.HelpUrl).Append(config.Prefix).Where(v => v.Length > 3).Distinct().OrderByDescending(v => v.Length).ToList();
        var values = XDocument.Load(config.Values).Root!.Elements().Where(g => g.Name.LocalName == "PropertyGroup").SelectMany(g => g.Elements()).Where(p => !p.HasElements && !p.Value.Contains("$(", StringComparison.Ordinal))
            .Select(p => (Name: p.Name.LocalName, p.Value)).Where(p => p.Value.Length > 2 && !source.Contains(p.Value, StringComparison.Ordinal)).DistinctBy(p => p.Value).ToList();
        return Layout.PackageFiles(config).Where(f => f.PackagePath.StartsWith("Sdk/", StringComparison.Ordinal)).SelectMany(f =>
        {
            var text = said.Aggregate(File.ReadAllText(f.File), (t, v) => t.Replace(v, "", StringComparison.Ordinal));
            return values.Where(v => Regex.IsMatch(text, $"(?<![A-Za-z0-9_]){Regex.Escape(v.Value)}(?![A-Za-z0-9_])")).Select(v => $"{f.PackagePath}: '{v.Value}', the {v.Name} of company/init.props");
        }).ToList();
    }

    /// <summary>The package as a pipeline packs it: the owner, the repository, the branch and the commit are in its nuspec.</summary>
    public static IEnumerable<Outcome> Pipeline(string configPath, Config config, string scratch)
    {
        const string repository = "https://git.example/group/sdk", branch = "feature/x-1", commit = "0123456789012345678901234567890123456789";
        var variables = config.Ci.FirstOrDefault() switch
        {
            "gitlab" => new Dictionary<string, string> { ["CI"] = "true", ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_PROJECT_URL"] = repository, ["CI_COMMIT_REF_NAME"] = branch, ["CI_COMMIT_REF_SLUG"] = "feature-x-1", ["CI_COMMIT_SHA"] = commit },
            "github" => new() { ["CI"] = "true", ["GITHUB_ACTIONS"] = "true", ["GITHUB_RUN_ID"] = "777", ["GITHUB_RUN_NUMBER"] = "7", ["GITHUB_SERVER_URL"] = "https://git.example", ["GITHUB_REPOSITORY"] = "group/sdk", ["GITHUB_REF_NAME"] = branch, ["GITHUB_SHA"] = commit },
            _ => [],
        };
        var log = new StringWriter();
        var packed = Pack.Run(configPath, "0.0.1-test", scratch, log, log, variables) == 0;
        var nuspec = "";
        if (packed)
            using (var zip = System.IO.Compression.ZipFile.OpenRead(log.ToString().Trim()))
            using (var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open()))
                nuspec = reader.ReadToEnd();
        var values = File.Exists(config.Values) ? Inventory.StripComments(File.ReadAllText(config.Values)) : "";
        var wants = new List<string>();
        if (CompanyValues.Of(config, "ManufacturerName") is { } owner && !owner.Contains("$(", StringComparison.Ordinal) && !values.Contains("<Authors", StringComparison.Ordinal)) wants.Add($"<authors>{System.Security.SecurityElement.Escape(owner)}</authors>");
        if (variables.Count > 0 && !values.Contains("<Repository", StringComparison.Ordinal)) wants.AddRange([$" url=\"{repository}\"", $" branch=\"{branch}\"", $" commit=\"{commit}\""]);
        yield return Outcome.Listed("a pipeline's package names its owner, repository, branch and commit", packed ? wants.Where(w => !nuspec.Contains(w, StringComparison.Ordinal)).Select(w => $"no {w.Trim()} in the nuspec").ToList() : [log.ToString()]);
    }
}
