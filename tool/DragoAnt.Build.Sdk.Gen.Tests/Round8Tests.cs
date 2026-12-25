using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Round 8: one shape for every check, repository tags, protected values with a warning, the catalog, N1-N6, EF.</summary>
public sealed class Round8Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Help = "help-url https://docs.northwind.example/sdk/codes.html";

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, Help, .. extra]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static (int Code, string Output) Run(string dir, params string[] args) => ConsumerWinsTests.Run(dir, null, args);

    [Fact]
    public void Every_check_of_a_copy_has_the_one_shape_with_its_docs_url_in_the_text()
    {
        var c = Copy("c", "module Roslyn on", "module EF on", "module Microsoft on", "retired NW_Old NWB_Branch", "old-part-switches all",
            "retired-folder .init .msbuild/.init", "old-local-folder .old");
        var sdk = TestKit.Gen(c);
        var count = 0;
        foreach (var f in Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"<(?<k>Error|Warning)\b(?<a>(?:[^""/>]|""[^""]*"")*)/>", RegexOptions.Singleline))
            {
                count++;
                var code = Regex.Match(m.Value, @"Code=""(NWB[A-Z]+[0-9]{3})""").Groups[1].Value;
                var text = Regex.Match(m.Value, @"Text=""([^""]*)""").Groups[1].Value;
                Assert.Matches($@"^<{m.Groups["k"].Value}( Condition=""[^""]*"")?\s+Code=""{code}""\s+HelpLink=""\$\(NWB_CodesHelpBaseUrl\)#{code.ToLowerInvariant()}""\s+File=""\$\(MSBuildProjectFullPath\)""(\s+ContinueOnError=""[^""]*"")?\s+Text=", Regex.Replace(m.Value, @"\s+", " "));
                Assert.Contains(" Fix: ", text);
                Assert.EndsWith($" Docs: $(NWB_CodesHelpBaseUrl)#{code.ToLowerInvariant()}", text);
                if (m.Groups["k"].Value == "Warning") Assert.Contains($"Silence: &lt;NoWarn&gt;%24(NoWarn);{code}&lt;/NoWarn&gt;", text);
                else Assert.True(text.Contains("Cannot be switched off.") || text.Contains("Skip: &lt;NWB_SkipAudit_"), $"{code}: {text}");
            }
        Assert.True(count > 30, $"{count} checks");
        foreach (var f in Directory.EnumerateFiles(Path.Combine(sdk, "Northwind.Build.EF", "res"), "*.ps1"))
            foreach (var line in File.ReadLines(f).Where(l => l.Contains("WriteErrorLine", StringComparison.Ordinal)))
                Assert.Matches(@"WriteErrorLine\(""NWBEF[0-9]{3}: .* Fix: .* Docs: https://docs\.northwind\.example/sdk/codes\.html#nwbef[0-9]{3}""\)", line);
    }

    [Fact]
    public void The_codes_page_of_the_kit_is_the_one_its_check_data_writes()
    {
        var page = Path.Combine(scratch.Dir("codes"), "codes.md");
        var r = TestKit.Dasdk("docs", Path.Combine(TestKit.Root, "sdk.conf"), "--codes-md", page);
        Assert.True(r.Code == 0, r.All);
        Assert.True(File.ReadAllText(Path.Combine(TestKit.Root, "docs", "reference", "codes.md")).Replace("\r\n", "\n") == File.ReadAllText(page),
            "docs/reference/codes.md is not what kit/kit.checks writes: run da-sdk-gen docs sdk.conf --codes-md docs/reference/codes.md");
    }

    [Fact]
    public void A_warning_says_its_NoWarn_line_and_NoWarn_silences_it()
    {
        var c = Copy("c");
        var dir = ConsumerWinsTests.Repo(c, "repo", [("NWB_TestsDir", "/no/such/folder")]);
        var loud = Run(dir, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_ValidateTestsDirExists");
        Assert.Contains("warning NWBTEST031:", loud.Output);
        Assert.Contains("Silence: <NoWarn>$(NoWarn);NWBTEST031</NoWarn> in the csproj or Directory.Build.props.", loud.Output);
        var quiet = ConsumerWinsTests.Repo(c, "quiet", [("NWB_TestsDir", "/no/such/folder"), ("NoWarn", "$(NoWarn);NWBTEST031")]);
        Assert.DoesNotContain("warning NWBTEST031", Run(quiet, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_ValidateTestsDirExists").Output);
    }

    static string Nuspec(string dir, string id)
    {
        using var zip = ZipFile.OpenRead(Directory.EnumerateFiles(Path.Combine(dir, "out"), $"{id}.*.nupkg").Single(f => !f.EndsWith(".snupkg", StringComparison.Ordinal)));
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void A_the_repository_controls_the_tags_of_a_real_package()
    {
        var c = Copy("c");
        var env = new Dictionary<string, string> { ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_COMMIT_REF_NAME"] = "feature/ABC-123-orders" };
        (string Name, (string, string)[] Set, string Tags)[] cases =
        [
            ("default", [("NWB_DefaultPackageTags", "team-a")], "<tags>team-a ABC-123</tags>"),
            ("own", [("NWB_DefaultPackageTags", "team-a"), ("PackageTags", "mine")], "<tags>mine</tags>"),
            ("noticket", [("NWB_DefaultPackageTags", "team-a"), ("NWB_TicketPackageTag", "")], "<tags>team-a ABC-123</tags>"),
        ];
        foreach (var (name, set, tags) in cases)
        {
            var dir = ConsumerWinsTests.Repo(c, name, [.. set, ("IsPackable", "True"), ("TreatWarningsAsErrors", "False"), ("EnablePackageValidation", "False")]);
            var r = ConsumerWinsTests.Run(dir, env, "pack", "Probe.csproj", "-nologo", "-o", Path.Combine(dir, "out"));
            Assert.True(r.Code == 0, r.Output);
            Assert.Contains(tags, Nuspec(dir, "Probe"));
        }
        var local = ConsumerWinsTests.Repo(c, "local", [("IsPackable", "True"), ("TreatWarningsAsErrors", "False"), ("EnablePackageValidation", "False")]);
        Assert.Equal(0, ConsumerWinsTests.Run(local, null, "pack", "Probe.csproj", "-nologo", "-o", Path.Combine(local, "out")).Code);
        Assert.DoesNotContain("<tags>", Nuspec(local, "Probe"));
    }

    [Fact]
    public void B_a_protected_value_the_repository_sets_wins_with_a_warning_that_NoWarn_silences()
    {
        var c = Copy("c", "module Roslyn on");
        (string Code, (string, string)[] Set, string Project, string Body, string Property, string Want)[] cases =
        [
            ("NWBOVR001", [("NWB_VersionStrategy", "SemVer")], "Probe.csproj", "", "NWB_VersionStrategy", "SemVer"),
            ("NWBOVR002", [("IsPackable", "True")], "Probe.Tests.csproj", "", "IsPackable", "True"),
            ("NWBOVR003", [("IsPackable", "True")], "My.CodeFixes.csproj", "  <Import Project=\"$(CodeFixerCommonPropsPath)\" />\n", "IsPackable", "True"),
            ("NWBOVR004", [("NWB_VersionStrategy", "DateBased"), ("VersionPrefix", "5.0.0")], "Probe.csproj", "", "VersionPrefix", "5.0.0"),
        ];
        foreach (var (code, set, project, body, property, want) in cases)
        {
            foreach (var silenced in new[] { false, true })
            {
                var dir = ConsumerWinsTests.Repo(c, code + silenced, silenced ? [.. set, ("NoWarn", $"$(NoWarn);{code}")] : set);
                File.WriteAllText(Path.Combine(dir, project), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n{(project.Contains("CodeFixes") ? "    <IsCodeFixer>True</IsCodeFixer>\n" : "")}  </PropertyGroup>\n{body}</Project>\n");
                Assert.Equal(want, ConsumerWinsTests.Evaluate(dir, null, [property], project)[property]);
                var r = Run(dir, "msbuild", project, "-nologo", "-t:_NWB_ProtectedValues", "-p:NWB_IsDevEnv=True");
                if (silenced) Assert.DoesNotContain($"warning {code}", r.Output);
                else Assert.Contains($"warning {code}:", r.Output);
            }
        }
    }

    [Fact]
    public void C_the_catalog_lists_every_code_of_the_copy_and_a_copy_can_leave_it_out()
    {
        var c = Copy("c", "module EF on");
        var catalog = TestKit.Read(c, "Northwind.Build.Catalog/Catalog.targets");
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        foreach (Match m in Regex.Matches(core, @"Code=""(NWB[A-Z]+[0-9]{3})"""))
            Assert.Contains($"<NWB_Diagnostic Include=\"{m.Groups[1].Value}\"", catalog);
        Assert.Contains("<NWB_Diagnostic Include=\"NWBEF001\" Severity=\"script\" Module=\"EF\"", catalog);
        var r = Run(ConsumerWinsTests.Repo(c, "repo", []), "msbuild", "Probe.csproj", "-nologo", "-t:ListSdkDiagnostics");
        Assert.Contains("NWBVER001 (error, Core): Version is declared in the project https://docs.northwind.example/sdk/codes.html#nwbver001", r.Output);
        var d = Copy("d", "module Catalog out");
        Assert.False(Directory.Exists(Path.Combine(TestKit.Gen(d), "Northwind.Build.Catalog")));
    }

    [Fact]
    public void N1_N2_N3_a_vendor_name_is_refused_an_item_is_checked_as_an_item_and_the_list_takes_its_format()
    {
        var c = Copy("c", "retired NWB_IsGitHubCI|NW_IsGitHubCI - NWBREN002 the GitHub module is out of this SDK",
            "retired @NWB_OldItems - NWBREN002 list them in NWB_RestrictPackageReference",
            "retired-text NWBREN002 Removed settings are set: {list:%(First) (%(Note))|; }. Remove each (Directory.Build.props).");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        File.WriteAllText(Path.Combine(repo, "Probe.csproj"), File.ReadAllText(Path.Combine(repo, "Probe.csproj"))
            .Replace("</Project>", "  <ItemGroup>\n    <NWB_OldItems Include=\"x\" />\n  </ItemGroup>\n</Project>"));
        var r = Run(repo, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateGuards", "-p:NW_IsGitHubCI=1");
        Assert.Contains("error NWBREN002: Removed settings are set: NWB_IsGitHubCI (the GitHub module is out of this SDK); NWB_OldItems (list them in NWB_RestrictPackageReference). Remove each", r.Output);
        Assert.Contains("'@(&#78;WB_OldItems)'!=''", TestKit.Read(c, "Northwind.Build.Core/Core.targets"));
    }

    [Fact]
    public void N4_N5_a_guard_stops_the_build_with_its_own_error_only_and_one_text_reports_once()
    {
        var c = Copy("c", "local-folder .northwind", "old-local-folder .msbuild/.local NWBCORE007 if-new-missing Move the old folders: git mv .msbuild .northwind.",
            "old-local-folder .msbuild/.init NWBCORE007 if-new-missing Move the old folders: git mv .msbuild .northwind.");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild", ".local"));
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild", ".init"));
        var r = Run(repo, "msbuild", "Probe.csproj", "-nologo", "-restore", "-p:NWB_IsDevEnv=True");
        Assert.NotEqual(0, r.Code);
        var errors = Regex.Matches(r.Output, @"error (NWB[A-Z]+[0-9]{3}):").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Equal(["NWBCORE007"], errors);
        Assert.False(Directory.Exists(Path.Combine(repo, ".northwind")));
        Assert.False(Directory.Exists(Path.Combine(repo, "bin")), "the build went on");
        Assert.Single(Regex.Matches(TestKit.Read(c, "Northwind.Build.Core/Core.targets"), @"Code=""NWBCORE007"""));
    }

    [Fact]
    public void N6_a_deferred_build_sets_every_listed_property()
    {
        var c = Copy("c", "deferred-variable CI_DeferredVersioning NWB_IsCIVersionDeferred");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        var got = ConsumerWinsTests.Evaluate(repo, new Dictionary<string, string> { ["CI_DeferredVersioning"] = "True" }, ["NWB_DeferredVersion", "NWB_IsCIVersionDeferred"]);
        Assert.Equal(["true", "True"], [got["NWB_DeferredVersion"], got["NWB_IsCIVersionDeferred"]]);
        Assert.Equal("", ConsumerWinsTests.Evaluate(repo, null, ["NWB_IsCIVersionDeferred"])["NWB_IsCIVersionDeferred"]);
    }

    static string Manifest(string version) =>
        $"{{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {{\n    \"{TestKit.Kit.ToolPackage.ToLowerInvariant()}\": {{\n      \"version\": \"{version}\",\n      \"commands\": [\n        \"{Kit.ToolCommand}\"\n      ]\n    }}\n  }}\n}}\n";

    [Fact]
    public void E_a_copy_names_the_command_only_through_its_tool_manifest()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ")), "ci github gitlab", Help, "module EF on"]);
        var repo = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(repo, ".config"));
        File.WriteAllText(Path.Combine(repo, ".config", "dotnet-tools.json"), Manifest("11.0.0"));
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var docs = TestKit.Dasdk("docs", c, "--out", Path.Combine(repo, "site"));
        Assert.True(docs.Code == 0, docs.All);
        var ci = TestKit.Read(c, "ci/gitlab-ci.yml");
        Assert.Contains("dotnet tool run \"$(sh gen/ci/tool-command.sh)\" generate sdk.conf --check", ci);
        Assert.Contains("gen/ci/tool-command.sh", TestKit.Read(c, "ci/github/action.yml"));

        var scan = TestKit.Dasdk("scan", repo);
        Assert.True(scan.Code == 0, scan.All);
        File.AppendAllText(Path.Combine(TestKit.Gen(c), "README.md"), "\nRegenerate with da generate.\n");
        var word = TestKit.Dasdk("scan", repo);
        Assert.Equal(1, word.Code);
        Assert.Contains("gen/README.md", word.Output);
        Assert.Contains("the word da", word.Error);
        Assert.Equal(0, TestKit.Dasdk("scan", Path.Combine(repo, ".config")).Code);
        Assert.Equal(0, TestKit.Dasdk("scan", Path.Combine(repo, "site")).Code);
    }

    [Fact]
    public void E_the_CI_reads_the_command_from_the_tool_manifest_when_it_runs()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal]);
        var repo = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(repo, ".config"));
        File.WriteAllText(Path.Combine(repo, ".config", "dotnet-tools.json"), Manifest("11.0.0"));
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var script = Path.Combine(TestKit.Gen(c), "ci", "tool-command.sh");
        Assert.DoesNotContain(Kit.ToolCommand, File.ReadAllText(script));
        var found = Sh(repo, script);
        if (found.Code == -1) return;
        Assert.True(found.Code == 0, found.Output);
        Assert.Equal(Kit.ToolCommand, found.Output.Trim());
        File.WriteAllText(Path.Combine(repo, ".config", "dotnet-tools.json"), "{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {}\n}\n");
        var none = Sh(repo, script);
        Assert.Equal(1, none.Code);
        Assert.Contains("is not in the tool manifest (dotnet-tools.json)", none.Output);
    }

    static (int Code, string Output) Sh(string dir, string script)
    {
        var psi = new ProcessStartInfo("sh") { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add(script);
        TestKit.CleanEnvironment(psi);
        try
        {
            using var p = Process.Start(psi)!;
            var err = p.StandardError.ReadToEndAsync();
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o + err.Result);
        }
        catch (System.ComponentModel.Win32Exception) { return (-1, ""); }
    }

    static bool HasPwsh()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("pwsh", "-NoProfile -Command exit") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    static (int Code, string Output) Pwsh(string dir, string script, params string[] args)
    {
        var psi = new ProcessStartInfo("pwsh") { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-File", script }.Concat(args)) psi.ArgumentList.Add(a);
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o + err.Result);
    }

    [Fact]
    public void G_the_EF_init_reads_every_init_script_names_the_file_and_keeps_its_root()
    {
        if (!HasPwsh()) return;
        var c = Copy("c", "module EF on", "old-local-folder .old");
        var res = Path.Combine(TestKit.Gen(c), "Northwind.Build.EF", "res");
        Assert.True(File.Exists(Path.Combine(res, "apply-specific-migration.ps1")));
        Assert.Contains("--idempotent", File.ReadAllText(Path.Combine(res, "generate-migrations-sql-script.ps1")));
        var repo = scratch.Dir("ef");
        File.WriteAllText(Path.Combine(repo, "global.json"), "{}");
        var add = Path.Combine(res, "apply-migrations.ps1");

        var none = Pwsh(repo, add);
        Assert.Equal(1, none.Code);
        Assert.Contains("NWBEF001: No EF init script under", none.Output);

        var missing = Pwsh(repo, add, "-initFile", "nope.ps1");
        Assert.Equal(1, missing.Code);
        Assert.Contains($"NWBEF009: -initFile {Path.Combine(repo, "nope.ps1")} does not exist.", missing.Output);

        Directory.CreateDirectory(Path.Combine(repo, ".old", ".init"));
        var old = Pwsh(repo, add);
        Assert.Equal(1, old.Code);
        Assert.Contains("NWBEF008: The EF init files are in", old.Output);
        Directory.Delete(Path.Combine(repo, ".old"), true);

        var init = Path.Combine(repo, ".msbuild", ".init");
        Directory.CreateDirectory(init);
        File.WriteAllText(Path.Combine(init, "a.ps1"), "$dbContext = 'AppDbContext'\n");
        File.WriteAllText(Path.Combine(init, "b.ps1"), "$searchRoot = 'C:/elsewhere'\n");
        var half = Pwsh(repo, add);
        Assert.Equal(1, half.Code);
        Assert.Contains("NWBEF003: No $dbContextProj after the init files", half.Output);
        Assert.Contains("a.ps1", half.Output);
        Assert.Contains("b.ps1", half.Output);
        Assert.DoesNotContain("elsewhere", half.Output);
        Assert.Contains($"under {repo}", half.Output);

        File.WriteAllText(Path.Combine(init, "b.ps1"), "throw 'broken'\n");
        var broken = Pwsh(repo, add);
        Assert.Equal(1, broken.Code);
        Assert.Contains($"NWBEF002: The EF init file {Path.Combine(init, "b.ps1")} failed: broken", broken.Output);

        var d = Copy("d", "module EF on", "feature EF.SqlScript out", "feature EF.ApplySpecific out");
        var resD = Path.Combine(TestKit.Gen(d), "Northwind.Build.EF", "res");
        Assert.False(File.Exists(Path.Combine(resD, "apply-specific-migration.ps1")));
        Assert.False(File.Exists(Path.Combine(resD, "generate-migrations-sql-script.ps1")));
        Assert.DoesNotContain("EFSqlScriptScript", TestKit.Read(d, "Northwind.Build.EF/EF.props"));
    }
}
