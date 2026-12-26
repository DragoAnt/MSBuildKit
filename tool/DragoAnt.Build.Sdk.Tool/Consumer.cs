using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>Repositories that use the package: a feed with it alone, a package folder of their own, the two imports.</summary>
internal sealed class Consumer(Kit kit, Config config, string scratch, string package, string id, string version)
{
    readonly string pp = config.PropertyPrefix;
    readonly Selection selection = Selection.Of(kit, config);

    string Repo(string name)
    {
        var dir = Path.Combine(scratch, name, "repo");
        Directory.CreateDirectory(dir);
        void Write(string file, string text) => File.WriteAllText(Path.Combine(dir, file), text);
        Write("nuget.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"sdk\" value=\"{Path.GetDirectoryName(package)}\" />\n  </packageSources>\n  <packageSourceMapping><clear /></packageSourceMapping>\n  <disabledPackageSources><clear /></disabledPackageSources>\n  <fallbackPackageFolders><clear /></fallbackPackageFolders>\n</configuration>\n");
        Write("global.json", $"{{\n  \"msbuild-sdks\": {{ \"{id}\": \"{version}\" }}\n}}\n");
        Write("Directory.Build.props", $"<Project>\n  <Import Project=\"Sdk.props\" Sdk=\"{id}\" />\n</Project>\n");
        Write("Directory.Build.targets", $"<Project>\n  <Import Project=\"Sdk.targets\" Sdk=\"{id}\" />\n</Project>\n");
        Write("Probe.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        return dir;
    }

    (int Code, string Output) Build(string repo, params string[] args) => BuildProject(repo, "Probe.csproj", args);

    (int Code, string Output) BuildProject(string repo, string project, params string[] args)
    {
        var home = Path.GetDirectoryName(repo)!;
        var env = new Dictionary<string, string>
        {
            ["NUGET_PACKAGES"] = Path.Combine(home, "packages"), ["MSBUILDDISABLENODEREUSE"] = "1", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
            // Never the developer's own user secrets.
            [Generator.CopyName(config, "LocalSecretsBaseDirectory")] = Path.Combine(home, "user-secrets") + Path.DirectorySeparatorChar,
        };
        return TestSdk.Exec("dotnet", repo, env, ["msbuild", project, "-nologo", "-tl:off", .. args], pp, kit.OwnConfig.PropertyPrefix, kit.RetiredPropertyPrefix);
    }

    public IEnumerable<Outcome> Modules()
    {
        var repo = Repo("modules");
        var switched = selection.Kept.Where(m => m.Kind != "required").Select(m => m.Name).ToList();
        var r = Build(repo, [.. switched.Select(m => $"-getProperty:_{pp}Module_{m}"), "-getProperty:MSBuildProjectName"]);
        var start = r.Output.IndexOf('{');
        JsonNode? json = null;
        try { json = start < 0 ? null : JsonNode.Parse(r.Output[start..]); } catch (System.Text.Json.JsonException) { }
        var off = switched.Where(m => json?["Properties"]?[$"_{pp}Module_{m}"]?.ToString() != "true").ToList();
        // Only a value of the company's stands between a module of the copy and a repository.
        var values = File.Exists(config.Values) ? Inventory.StripComments(File.ReadAllText(config.Values)) : "";
        var wrong = off.Where(m => !values.Contains($"<{Generator.CopyName(config, "Module_" + m)}", StringComparison.Ordinal)).ToList();
        yield return new(r.Code == 0 && (switched.Count == 0 || json != null && wrong.Count == 0), "a repository restores it; its modules run by default" + (off.Count > 0 ? $", but for {string.Join(", ", off)}, which company/init.props switches off" : ""),
            wrong.Count > 0 && r.Code == 0 ? "not: " + string.Join(", ", wrong) : r.Output);
        var hooks = Layout.HookFiles.Where(h => File.Exists(Path.Combine(config.CompanyFolder, h))).ToList();
        if (hooks.Count == 0 || r.Code != 0) yield break;
        var whole = Path.Combine(repo, "whole.xml");
        r = Build(repo, "-preprocess:" + whole);
        var text = File.Exists(whole) ? File.ReadAllText(whole).Replace('\\', '/') : "";
        var at = hooks.Select(h => text.IndexOf("/company/" + h, StringComparison.OrdinalIgnoreCase)).ToList();
        yield return new(r.Code == 0 && at.All(i => i >= 0) && at.SequenceEqual(at.Order()), "it imports " + string.Join(", ", hooks.Select(h => "company/" + h)), r.Output);
    }

    static JsonNode? Json(string output)
    {
        var start = output.IndexOf('{');
        try { return start < 0 ? null : JsonNode.Parse(output[start..(output.LastIndexOf('}') + 1)]); } catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>What company/init.props writes as literals is what a repository has; each team loads, with the literals of its file and the levels above it.</summary>
    public IEnumerable<Outcome> Teams()
    {
        var teams = CustomFiles.Teams(config);
        var repo = Repo("teams");
        List<string> Check(string team)
        {
            // The framework is the project's, and a developer machine has a version strategy of its own.
            var wants = CompanyContent.Literals(config, team.Length > 0 ? $"teams/{team}.props" : "init.props").Where(w => !w.Name.StartsWith("TargetFramework", StringComparison.Ordinal)).ToList();
            var r = Build(repo, [$"-t:_{pp}ValidateTeam", $"-p:{pp}IsDevEnv=False", .. team.Length > 0 ? [$"-p:{pp}Team={team}"] : Array.Empty<string>(), .. wants.Select(w => w.Name).Append("MSBuildProjectName").Append("MSBuildProjectFile").Distinct().Select(n => "-getProperty:" + n)]);
            if (r.Code != 0 || Json(r.Output)?["Properties"] is not { } has) return [$"{team} {r.Output.Trim()}"];
            string Has(string name) => has[name]?.ToString() ?? "";
            return wants.Where(w => w.InList ? !Has(w.Name).Split(';').Contains(w.Value) : Has(w.Name) != w.Value).Select(w => $"{w.Name} is '{Has(w.Name)}', without the '{w.Value}' of {w.File}").ToList();
        }
        // The first one restores the package, the others find it there.
        yield return Outcome.Listed("a repository has the values of company/init.props", Check(""));
        if (teams.Count == 0) yield break;
        var problems = teams.AsParallel().AsOrdered().WithDegreeOfParallelism(4).SelectMany(Check).ToList();
        yield return Outcome.Listed($"a repository of each team loads it, with the values its files write ({string.Join(", ", teams)})", problems);
        var chapters = CustomFiles.Files(config).Where(f => f.StartsWith("company/chapters/", StringComparison.Ordinal)).ToList();
        if (chapters.Count > 0)
            yield return Outcome.Listed("every chapter belongs to a team", chapters.Except(teams.SelectMany(t => OwnChecks.Reached(config, [$"teams/{t}.props", $"teams/{t}.targets"], imports: true, []))).Select(f => f + ": no team's file imports it").ToList());
    }

    /// <summary>Each package list is on with its version property, and off without it or with the word off.</summary>
    public IEnumerable<Outcome> Families()
    {
        var lists = CompanyContent.Lists(config).Where(l => !l.Conditional && Regex.IsMatch(l.Property, "^[A-Za-z_][A-Za-z0-9_.]*$")).ToList();
        if (lists.Count == 0) yield break;
        var repo = Repo("families");
        var properties = lists.Select(l => l.Property).Distinct().ToList();
        Dictionary<string, string> Versions(Func<int, string?> version)
        {
            var r = Build(repo, ["-p:ManagePackageVersionsCentrally=true", "-getItem:PackageVersion", .. properties.Select((p, i) => (p, v: version(i))).Where(p => p.v != null).Select(p => $"-p:{p.p}={p.v}")]);
            return Json(r.Output)?["Items"]?["PackageVersion"]?.AsArray().DistinctBy(i => i!["Identity"]!.ToString(), StringComparer.OrdinalIgnoreCase).ToDictionary(i => i!["Identity"]!.ToString(), i => i!["Version"]?.ToString() ?? "", StringComparer.OrdinalIgnoreCase) ?? throw new ConfigException(r.Output);
        }
        var (set, off, none) = (Versions(i => $"1.0.{i + 1}"), Versions(_ => "off"), Versions(_ => null));
        // A version a company file or the SDK gives by itself keeps its list on.
        var given = string.Concat(CustomFiles.Files(config).Select(f => Inventory.StripComments(File.ReadAllText(config.FullPath(f)))));
        yield return Outcome.Listed($"each package list is on with its version and off without ({string.Join(", ", lists.Where(l => l.File.StartsWith("company/", StringComparison.Ordinal)).Select(l => l.Property).Distinct())})", lists.SelectMany(l => l.Ids.SelectMany(id => new[]
        {
            set.GetValueOrDefault(id) == $"1.0.{properties.IndexOf(l.Property) + 1}" ? null : $"{l.File}: {id} has the version '{set.GetValueOrDefault(id)}' with {l.Property}=1.0.{properties.IndexOf(l.Property) + 1}",
            off.ContainsKey(id) ? $"{l.File}: {id} has a version with {l.Property}=off" : null,
            l.File.StartsWith("company/", StringComparison.Ordinal) && none.ContainsKey(id) && !given.Contains($"<{l.Property}", StringComparison.Ordinal) ? $"{l.File}: {id} has a version without {l.Property}" : null,
        }.OfType<string>())).ToList());
    }

    /// <summary>A reference to each banned or discouraged package is reported.</summary>
    public IEnumerable<Outcome> Banned()
    {
        if (!selection.FeaturesIn.Contains("Core.ReferenceAudits")) yield break;
        var repo = Repo("banned");
        var item = Generator.CopyName(config, "RestrictPackageReference");
        var rules = Json(Build(repo, "-getItem:" + item).Output)?["Items"]?[item]?.AsArray().Select(i => (Id: i!["Identity"]!.ToString(), Error: i["Type"]?.ToString() == "Error")).ToList() ?? [];
        if (rules.Count == 0) yield break;
        var problems = rules.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select((rule, i) =>
        {
            File.WriteAllText(Path.Combine(repo, $"Banned{i}.csproj"), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include=\"{rule.Id}\" Version=\"1.0.0\" />\n  </ItemGroup>\n</Project>\n");
            var r = BuildProject(repo, $"Banned{i}.csproj", "-t:RestrictPackageReferenceAudit");
            var want = rule.Error ? $"error {config.CodePrefix}RES001" : $"warning {config.CodePrefix}RES002";
            return Regex.IsMatch(r.Output, Regex.Escape(want) + $": .*'{Regex.Escape(rule.Id)}'") ? null : $"{rule.Id}: no {want}: {r.Output.Trim()}";
        }).OfType<string>().ToList();
        yield return Outcome.Listed($"a reference to each banned package is reported ({string.Join(", ", rules.Select(r => r.Id))})", problems);
    }

    public IEnumerable<Outcome> LegacyFolder()
    {
        if (!selection.FeaturesIn.Contains("Core.LegacyLocalFolders") || !selection.Has("Locals")) yield break;
        var repo = Repo("legacy");
        Directory.CreateDirectory(Path.Combine(repo, ".toolkit", ".local"));
        var r = Build(repo, $"-t:_{pp}ValidateLocalFilesFolder");
        yield return new(r.Code != 0 && r.Output.Contains($"error {config.CodePrefix}CORE003", StringComparison.Ordinal), $"a repository with the old local-file folder stops with {config.CodePrefix}CORE003", r.Output);
    }

    public IEnumerable<Outcome> Readme()
    {
        if (!selection.FeaturesIn.Contains("Core.LocalFolderReadme")) yield break;
        var repo = Repo("readme");
        Directory.CreateDirectory(Path.Combine(repo, config.LocalFolder));
        var r = Build(repo, $"-t:_{pp}WriteLocalFolderReadme", $"-p:{pp}IsDevEnv=True");
        var readme = Path.Combine(repo, config.LocalFolder, "README.md");
        yield return new(r.Code == 0 && File.Exists(readme) && File.ReadAllText(readme).Contains(config.DocsUrl, StringComparison.Ordinal), $"{config.LocalFolder}/README.md is written, with the docs link", r.Output);
    }
}
