using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json.Nodes;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>
/// A value a repository sets in Directory.Build.props above the SDK import survives evaluation and pack: the SDK
/// fills a public value only when it is empty. One sentinel per property, on the kit's own copy.
/// </summary>
public sealed class ConsumerWinsTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    internal static readonly Dictionary<string, string> Ci = new()
    {
        ["GITHUB_ACTIONS"] = "true", ["GITHUB_RUN_ID"] = "123456789", ["GITHUB_RUN_NUMBER"] = "42", ["GITHUB_REF_NAME"] = "ci-branch",
        ["GITHUB_REF"] = "refs/heads/ci-branch", ["GITHUB_SHA"] = "0123456789abcdef0123456789abcdef01234567", ["GITHUB_REPOSITORY"] = "owner/repo",
        ["GITHUB_SERVER_URL"] = "https://github.com", ["GITHUB_EVENT_NAME"] = "push",
    };

    internal static string Repo(string config, string name, IEnumerable<(string Name, string Value)> sentinels, string csproj = "")
    {
        var sdk = TestKit.Sdk(config).Replace('\\', '/');
        var dir = Path.Combine(Path.GetDirectoryName(config)!, name);
        Directory.CreateDirectory(dir);
        var set = string.Concat(sentinels.Select(s => $"    <{s.Name}>{s.Value}</{s.Name}>\n"));
        File.WriteAllText(Path.Combine(dir, "global.json"), "{}\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <PropertyGroup>\n{set}  </PropertyGroup>\n  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n{csproj}  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Class1.cs"), "namespace Probe;\n\n/// <summary>A type.</summary>\npublic static class Class1;\n");
        File.WriteAllText(Path.Combine(dir, "SENTINEL.md"), "# Sentinel\n");
        return dir;
    }

    internal static (int Code, string Output) Run(string dir, IReadOnlyDictionary<string, string>? env, params string[] args)
    {
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        foreach (var (k, v) in env ?? new Dictionary<string, string>()) psi.Environment[k] = v;
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o + err.Result);
    }

    internal static Dictionary<string, string> Evaluate(string dir, IReadOnlyDictionary<string, string>? env, IEnumerable<string> names, string project = "Probe.csproj")
    {
        var r = Run(dir, env, ["msbuild", project, "-nologo", .. names.Append("MSBuildProjectName").Select(n => "-getProperty:" + n)]);
        Assert.True(r.Code == 0, r.Output);
        var json = JsonNode.Parse(r.Output[r.Output.IndexOf('{')..])!["Properties"]!.AsObject();
        return json.ToDictionary(p => p.Key, p => p.Value?.ToString() ?? "");
    }

    static readonly (string Name, string Value)[] Metadata =
    [
        ("RepositoryUrl", "https://sentinel.example/repo.git"), ("PackageProjectUrl", "https://sentinel.example/project"),
        ("RepositoryBranch", "sentinel-branch"), ("RepositoryCommit", "sentinel-commit"), ("RepositoryType", "sentinel-vcs"),
        ("Authors", "SentinelAuthors"), ("Company", "SentinelCompany"), ("Copyright", "SentinelCopyright"), ("LegalTrademarks", "SentinelMark"),
        ("ManufacturerName", "SentinelMaker"), ("FullManufacturerName", "Sentinel Maker Ltd"), ("PackageTags", "sentinel-tag"),
        ("PackageLicenseExpression", "Apache-2.0"), ("PackageId", "Sentinel.Package"), ("PackageReadmeFile", "SENTINEL.md"),
        ("VersionPrefix", "7.7.7"), ("IsPackable", "True"),
        ("DASDK_Branch", "sentinel-kit-branch"), ("DASDK_CommitSha", "sentinelsha0sentinelsha"), ("DASDK_BuildNumber", "4242"),
        ("DASDK_CIPipelineId", "4343"), ("DASDK_IsStableBranch", "true"), ("DASDK_IsGitHubCI", "False"),
        ("DASDK_CIRepositoryUrl", "https://sentinel.example/ci"), ("DASDK_CodesHelpBaseUrl", "https://sentinel.example/codes.html"),
        ("DASDK_VersionStrategy", "SemVer"), ("DASDK_ProjectObjDir", OperatingSystem.IsWindows() ? "C:/sentinel/obj" : "/sentinel/obj"),
    ];

    [Fact]
    public void A_value_set_above_the_import_survives_evaluation_on_CI()
    {
        var c = TestKit.OwnCopy(scratch);
        var got = Evaluate(Repo(c, "ci", Metadata), Ci, Metadata.Select(m => m.Name));
        var wrong = Metadata.Where(m => got[m.Name] != m.Value).Select(m => $"{m.Name}: '{got[m.Name]}' instead of '{m.Value}'").ToList();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void The_CI_derived_switches_yield_to_the_repository_too()
    {
        var c = TestKit.OwnCopy(scratch);
        var dev = Evaluate(Repo(c, "dev", [("DASDK_IsDevEnv", "True")]), Ci, ["DASDK_IsDevEnv"]);
        Assert.Equal("True", dev["DASDK_IsDevEnv"]);
        var local = Evaluate(Repo(c, "local", [("DASDK_CIPipelineId", "4343")]), null, ["DASDK_CIPipelineId"]);
        Assert.Equal("4343", local["DASDK_CIPipelineId"]);
    }

    [Fact]
    public void A_value_set_above_the_import_survives_pack_into_the_nuspec()
    {
        var c = TestKit.OwnCopy(scratch);
        (string, string)[] pack = [.. Metadata.Where(m => !m.Name.StartsWith("DASDK_", StringComparison.Ordinal) && m.Name != "RepositoryBranch" && m.Name != "RepositoryCommit" && m.Name != "PackageReadmeFile"),
            ("PackageVersion", "7.7.8-sentinel"), ("TreatWarningsAsErrors", "False"), ("EnablePackageValidation", "False")];
        var dir = Repo(c, "pack", pack);
        var r = Run(dir, Ci, "pack", "Probe.csproj", "-nologo", "-o", Path.Combine(dir, "out"));
        Assert.True(r.Code == 0, r.Output);
        var nupkg = Directory.EnumerateFiles(Path.Combine(dir, "out"), "*.nupkg").Single(f => !f.EndsWith(".snupkg", StringComparison.Ordinal));
        using var zip = ZipFile.OpenRead(nupkg);
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        var nuspec = reader.ReadToEnd();
        foreach (var want in new[] { "<id>Sentinel.Package</id>", "<version>7.7.8-sentinel</version>", "<authors>SentinelAuthors</authors>",
                     "<projectUrl>https://sentinel.example/project</projectUrl>", "<copyright>SentinelCopyright</copyright>", "<tags>sentinel-tag</tags>",
                     "<license type=\"expression\">Apache-2.0</license>", "url=\"https://sentinel.example/repo.git\"" })
            Assert.True(nuspec.Contains(want, StringComparison.Ordinal), $"{want} not in\n{nuspec}");
    }

    /// <summary>Every property a PropertyGroup of the copy (the package's Sdk/ and company/) sets, the kit's private ones aside: the list the sentinel test covers.</summary>
    internal static List<string> PublicProperties(string sdk)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(sdk, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
            foreach (System.Text.RegularExpressions.Match g in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"<PropertyGroup\b[^>]*>(.*?)</PropertyGroup>", System.Text.RegularExpressions.RegexOptions.Singleline))
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(g.Groups[1].Value, @"^\s*<([A-Za-z][A-Za-z0-9_.]*)[\s/>]", System.Text.RegularExpressions.RegexOptions.Multiline))
                    names.Add(m.Groups[1].Value);
        return [.. names];
    }

    static string Sentinel(string name, string baseline)
    {
        var rooted = OperatingSystem.IsWindows() ? "C:/sentinel/" : "/sentinel/";
        if (name.EndsWith("DateTimeUtc", StringComparison.Ordinal)) return "2020-01-02T03:04:05Z";
        if (baseline is "true" or "false" or "True" or "False") return baseline switch { "true" => "false", "false" => "true", "True" => "False", _ => "True" };
        if (System.Text.RegularExpressions.Regex.IsMatch(baseline, "^[0-9]+$")) return "4242";
        if (name.Contains("Regex", StringComparison.Ordinal)) return "^sentinel-regex$";
        if (baseline.StartsWith("http", StringComparison.Ordinal) || name.EndsWith("Url", StringComparison.Ordinal)) return "https://sentinel.example/" + name.ToLowerInvariant();
        if (baseline.Contains('/') || baseline.Contains('\\') || name.EndsWith("Dir", StringComparison.Ordinal) || name.EndsWith("Path", StringComparison.Ordinal) || name.EndsWith("Directory", StringComparison.Ordinal))
            return rooted + name + (baseline.EndsWith('/') || name.EndsWith("Directory", StringComparison.Ordinal) ? "/" : "");
        if (System.Text.RegularExpressions.Regex.IsMatch(baseline, @"^[0-9]+\.[0-9]+") || name.EndsWith("Version", StringComparison.Ordinal)) return "7.7.7";
        if (baseline.Length == 0 && System.Text.RegularExpressions.Regex.IsMatch(name, "(^|_)(Is|Skip|Enable|Disable|Use|Has)[A-Z]")) return "True";
        return "sentinel-" + name.ToLowerInvariant().Replace('_', '-');
    }

    /// <summary>The properties the SDK keeps for itself, each with the reason the docs give (Troubleshooting).</summary>
    internal static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["TargetFramework"] = "the project file sets it after Directory.Build.props",
        ["IsNET*"] = "the target-framework constants follow TargetFramework",
        ["TargetFrameworkVersionMajor"] = "follows TargetFramework",
        ["DASDK_TargetFramework_Proj"] = "a snapshot of the project file",
        ["DASDK_DeclaredVersionPrefix"] = "a snapshot of VersionPrefix",
        ["DASDK_TreatWarningsAsErrors_Shared"] = "a snapshot of TreatWarningsAsErrors",
        ["DASDK_IsReleaseTagValid"] = "the result of a check",
    };

    static bool Excepted(string name) => Exceptions.Keys.Any(k => k.EndsWith('*') ? name.StartsWith(k[..^1], StringComparison.Ordinal) : name == k);

    /// <summary>Lists the SDK adds to: the repository's value stays in them.</summary>
    static readonly HashSet<string> Appended = new(StringComparer.Ordinal) { "NoWarn", "MSBuildWarningsAsMessages", "WarningsNotAsErrors", "GetPackageVersionDependsOn", "TargetsForTfmSpecificContentInPackage" };

    [Fact]
    public void Every_public_property_the_copy_sets_yields_to_the_repository()
    {
        var c = TestKit.OwnCopy(scratch);
        var names = PublicProperties(Path.GetDirectoryName(TestKit.Sdk(c))!).Where(n => !Excepted(n)).ToList();
        Assert.True(names.Count > 100, string.Join(" ", names));
        var baseline = Evaluate(Repo(c, "baseline", []), null, names);
        var sentinels = names.Select(n => (Name: n, Value: Sentinel(n, baseline[n]))).ToList();
        var got = Evaluate(Repo(c, "all", sentinels.Select(s => (s.Name, s.Value))), null, names);
        var wrong = sentinels.Where(s => Appended.Contains(s.Name) ? !got[s.Name].Contains(s.Value, StringComparison.Ordinal) : got[s.Name] != s.Value)
            .Select(s => $"{s.Name}: '{got[s.Name]}' instead of '{s.Value}'").ToList();
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {names.Count}:\n" + string.Join("\n", wrong));
        var doc = File.ReadAllText(Path.Combine(TestKit.Root, "docs", "troubleshooting.md"));
        Assert.All(Exceptions.Keys, n => Assert.Contains($"`{n}`", doc));
    }
}
