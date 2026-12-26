using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// da-sdk test: everything a copy's CI and its maintainer check, in one command: the generated folder is what the
/// configuration generates; the package, packed here or given, holds its files; a repository that restores it, from a feed
/// and into a package folder of its own, gets the modules and the company's hooks; every check has the one shape (Shape)
/// and its docs section; then the company's own test projects in tests/, with DA_SDK_PACKAGE and DA_SDK_VERSION set.
/// The scratch builds see no CI variable. One line per check. Exit 0: all passed.
/// </summary>
internal static class TestSdk
{
    sealed record Outcome(bool Ok, string What, string Detail = "");

    public static int Run(string configPath, string? package, Kit kit, TextWriter output)
    {
        var config = Config.Load(configPath);
        var failed = 0;
        void Say(Outcome o)
        {
            output.WriteLine((o.Ok ? "ok:   " : "FAIL: ") + o.What + (o.Ok || o.Detail.Trim().Length == 0 ? "" : "\n      " + o.Detail.Trim().Replace("\n", "\n      ")));
            if (!o.Ok) failed++;
        }
        int Result()
        {
            output.WriteLine(failed == 0 ? "da-sdk test: every check passed" : $"da-sdk test: {failed} check(s) failed");
            return failed == 0 ? 0 : 1;
        }

        var log = new StringWriter();
        Say(new Outcome(Generator.Run(new GenerateOptions(configPath, kit, Check: true, Force: false), log, log) == 0, $"{GeneratedFolder.Name}/ is what {Path.GetFileName(config.File)} generates", log.ToString()));
        if (!File.Exists(Path.Combine(config.GeneratedPath, "Sdk.props"))) return Result();

        var scratch = Path.Combine(Path.GetTempPath(), "da-sdk-test-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            if (package == null)
            {
                log = new StringWriter();
                var version = File.Exists(Path.Combine(config.Directory, "Directory.Version.props")) ? null : "0.0.1-test";
                var packed = Pack.Run(configPath, version, Path.Combine(scratch, "dist"), log, log) == 0;
                Say(new Outcome(packed, "it packs", log.ToString()));
                if (!packed) return Result();
                package = log.ToString().Trim();
            }
            else if (!File.Exists(package)) throw new ConfigException($"da-sdk test: no package '{package}'");
            package = Path.GetFullPath(package);
            var unpacked = Path.Combine(scratch, "unpacked");
            ZipFile.ExtractToDirectory(package, unpacked);
            var nuspec = File.ReadAllText(Directory.EnumerateFiles(unpacked, "*.nuspec").Single());
            var id = Regex.Match(nuspec, "<id>([^<]+)</id>").Groups[1].Value;
            var packageVersion = Regex.Match(nuspec, "<version>([^<]+)</version>").Groups[1].Value;

            var consumer = new Consumer(kit, config, scratch, package, id, packageVersion);
            var tests = Directory.Exists(Path.Combine(config.Directory, "tests"))
                ? Tree.Entries(Path.Combine(config.Directory, "tests")).Where(e => e.Extension == ".csproj" && !Tree.IsLink(e)).Select(e => e.FullName).Where(f => !Regex.IsMatch(Config.Normal(f), "/(bin|obj)/")).Order(StringComparer.Ordinal).ToList() : [];
            // Independent of each other: each works in a folder of its own.
            Func<IEnumerable<Outcome>>[] checks =
            [
                () => Content(config, unpacked, nuspec, id),
                () => [Listed("every check has the one shape", Shape.Problems(config))],
                () => [Listed("every code has its docs section", Undocumented(config))],
                consumer.Modules, consumer.Teams, consumer.LegacyFolder, consumer.Readme,
                .. tests.Select(t => (Func<IEnumerable<Outcome>>)(() => [CompanyTests(config, t, package, packageVersion)])),
            ];
            foreach (var outcomes in checks.Select(c => Task.Run(() => c().ToList())).ToList().Select(t => t.GetAwaiter().GetResult()))
                foreach (var o in outcomes) Say(o);
        }
        finally
        {
            try { Directory.Delete(scratch, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return Result();
    }

    static Outcome Listed(string what, List<string> problems) => new(problems.Count == 0, what, string.Join("\n", problems));

    static IEnumerable<Outcome> Content(Config config, string unpacked, string nuspec, string id)
    {
        yield return new(id == config.PackageId && nuspec.Contains("<packageType name=\"MSBuildSdk\"", StringComparison.Ordinal), $"the package is the MSBuild SDK {config.PackageId}", $"it is {id}");
        var want = Layout.PackageFiles(config).ToDictionary(f => f.PackagePath, f => f.File);
        var got = new[] { "Sdk", "company" }.Select(d => Path.Combine(unpacked, d)).Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)).ToDictionary(f => Config.Normal(Path.GetRelativePath(unpacked, f)));
        var differ = want.Keys.Union(got.Keys).Order(StringComparer.Ordinal).Where(p => !want.TryGetValue(p, out var a) || !got.TryGetValue(p, out var b) || !File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b))).ToList();
        yield return Listed($"it holds {GeneratedFolder.Name}/ and the company's files, byte for byte", differ);
    }

    static List<string> Undocumented(Config config)
    {
        var page = File.ReadAllText(Path.Combine(config.GeneratedPath, "docs", "codes.md"));
        var problems = Layout.PackageFiles(config).Where(f => Path.GetExtension(f.File) is ".props" or ".targets" or ".ps1").SelectMany(f => Regex.Matches(Inventory.StripComments(File.ReadAllText(f.File)), $@"(?:Code=""|['""]){Regex.Escape(config.CodePrefix)}[A-Z]+[0-9]{{3}}(?=['"":])"))
            .Select(m => m.Value[m.Value.IndexOf(config.CodePrefix, StringComparison.Ordinal)..]).Distinct().Where(c => !page.Contains($"\n### {c}\n", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        return problems;
    }

    static Outcome CompanyTests(Config config, string project, string package, string version)
    {
        var name = Config.Normal(Path.GetRelativePath(config.Directory, project));
        var env = new Dictionary<string, string> { ["DA_SDK_PACKAGE"] = package, ["DA_SDK_VERSION"] = version };
        var type = Exec("dotnet", config.Directory, null, "msbuild", project, "-nologo", "-getProperty:OutputType");
        // A Microsoft.Testing.Platform project is a program; any other one needs dotnet test.
        string[] args = type.Output.Trim().EndsWith("Exe", StringComparison.OrdinalIgnoreCase) ? ["run", "--project", project] : ["test", project];
        var r = Exec("dotnet", config.Directory, env, args);
        return new(r.Code == 0, $"{name} passes", string.Join("\n", r.Output.Split('\n').TakeLast(60)));
    }

    /// <summary>Repositories that use the package: a feed with it alone, a package folder of their own, the two imports.</summary>
    sealed class Consumer(Kit kit, Config config, string scratch, string package, string id, string version)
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

        (int Code, string Output) Build(string repo, params string[] args)
        {
            var home = Path.GetDirectoryName(repo)!;
            var env = new Dictionary<string, string>
            {
                ["NUGET_PACKAGES"] = Path.Combine(home, "packages"), ["MSBUILDDISABLENODEREUSE"] = "1", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
                // Never the developer's own user secrets.
                [Generator.CopyName(config, "LocalSecretsBaseDirectory")] = Path.Combine(home, "user-secrets") + Path.DirectorySeparatorChar,
            };
            return Exec("dotnet", repo, env, ["msbuild", "Probe.csproj", "-nologo", "-tl:off", .. args], pp, kit.OwnConfig.PropertyPrefix, kit.RetiredPropertyPrefix);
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

        public IEnumerable<Outcome> Teams()
        {
            var teams = CustomFiles.Teams(config);
            if (teams.Count == 0) yield break;
            var repo = Repo("teams");
            var failed = teams.Select(t => Build(repo, $"-t:_{pp}ValidateTeam", $"-p:{pp}Team={t}")).FirstOrDefault(r => r.Code != 0);
            yield return new(failed.Output == null, $"a repository of each team loads it ({string.Join(", ", teams)})", failed.Output ?? "");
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

    /// <summary>Runs a program; with clean prefixes, without the CI's variables and those of the prefixes.</summary>
    internal static (int Code, string Output) Exec(string file, string dir, IReadOnlyDictionary<string, string>? env, params string[] args) => Exec(file, dir, env, args, clean: []);

    static (int Code, string Output) Exec(string file, string dir, IReadOnlyDictionary<string, string>? env, string[] args, params string[] clean)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
        foreach (var a in args) psi.ArgumentList.Add(a);
        if (clean.Length > 0) CiEnvironment.Clean(psi, clean);
        foreach (var (name, value) in env ?? new Dictionary<string, string>()) psi.Environment[name] = value;
        using var p = Process.Start(psi)!;
        var error = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o + error.Result);
    }
}
