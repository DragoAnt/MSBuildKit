using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 8: one shape for every check, repository tags, protected values with a warning, N1-N6, EF.</summary>
public sealed class Round8Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Help = "help-url https://docs.northwind.example/sdk/codes.html";

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, Help, .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static (int Code, string Output) Run(string dir, params string[] args) => ConsumerWinsTests.Run(dir, null, args);

    [Fact]
    public void Every_check_of_a_copy_has_the_one_shape_with_its_docs_url_in_the_text()
    {
        var c = Copy("c", "module Roslyn on", "module EF on");
        var sdk = TestKit.Gen(c);
        var (count, reports) = (0, 0);
        foreach (var f in Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"<(?<k>Error|Warning)\b(?<a>(?:[^""/>]|""[^""]*"")*)/>", RegexOptions.Singleline))
            {
                if (m.Value.Contains("Code=\"%(")) { reports++; continue; }
                count++;
                var code = Regex.Match(m.Value, @"Code=""(NWB[A-Z]+[0-9]{3})""").Groups[1].Value;
                var text = Regex.Match(m.Value, @"Text=""([^""]*)""").Groups[1].Value;
                Assert.Matches($@"^<{m.Groups["k"].Value}( Condition=""[^""]*"")?\s+Code=""{code}""\s+HelpLink=""\$\(NWB_CodesHelpBaseUrl\)#{code.ToLowerInvariant()}""\s+File=""(\$\((MSBuildProjectFullPath|ParityFile)\)|%\(_NWB_Duplicate\.RepositoryFile\))""(\s+ContinueOnError=""[^""]*"")?\s+Text=", Regex.Replace(m.Value, @"\s+", " "));
                Assert.Contains(" Fix: ", text);
                Assert.EndsWith($" Docs: $(NWB_CodesHelpBaseUrl)#{code.ToLowerInvariant()}", text);
                if (m.Groups["k"].Value == "Warning") Assert.Contains($"Silence: &lt;NoWarn&gt;%24(NoWarn);{code}&lt;/NoWarn&gt;", text);
                else Assert.True(text.Contains("Cannot be switched off.") || text.Contains("Skip: &lt;NWB_SkipErrors&gt;%24(NWB_SkipErrors);"), $"{code}: {text}");
            }
        foreach (var f in Directory.EnumerateFiles(sdk, "*.targets", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"<_NWB_(?<k>Error|Warning) Include=""(?<c>[^""]*)""( Condition=""[^""]*"")? Text=""(?<t>[^""]*)"" />"))
            {
                count++;
                Assert.Matches("^NWB[A-Z]+[0-9]{3}$", m.Groups["c"].Value);
                Assert.Contains(" Fix: ", m.Groups["t"].Value);
                Assert.DoesNotMatch("&lt;| Docs: ", m.Groups["t"].Value);
                Assert.Equal(m.Groups["k"].Value == "Error", Regex.IsMatch(m.Groups["t"].Value, @" Cannot be switched off\.$| Skip: %3CNWB_SkipErrors&gt;%24\(NWB_SkipErrors\);"));
            }
        Assert.Equal(6, reports);
        Assert.True(count >= 30, $"{count} checks");
        foreach (var f in Directory.EnumerateFiles(Path.Combine(sdk, "Northwind.Build.EF", "res"), "*.ps1"))
            foreach (var line in File.ReadLines(f).Where(l => l.Contains("WriteErrorLine", StringComparison.Ordinal)))
                Assert.Matches(@"WriteErrorLine\(""NWBEF[0-9]{3}: .* Fix: .* Docs: https://docs\.northwind\.example/sdk/codes\.html#nwbef[0-9]{3}""\)", line);
    }

    /// <summary>A report takes the warnings it raised away, so the next one does not say them again.</summary>
    [Fact]
    public void Every_warning_shows_once_then_the_first_error_and_a_text_keeps_lists_and_markup()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", "<Project>\n  <PropertyGroup>\n    <ManufacturerName>Northwind</ManufacturerName>\n    <NWB_One>1</NWB_One>\n    <NWB_Two>2</NWB_Two>\n  </PropertyGroup>\n</Project>\n"));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        const string Two = "<Version>3.2.1</Version><TreatWarningsAsErrors>false</TreatWarningsAsErrors>";
        string Of(string name, string set) => Run(RepositoryWinsTests.Repo(c, name, "App.csproj", "<TargetFramework>net10.0</TargetFramework><NWB_VersionStrategy>SemVer</NWB_VersionStrategy><TreatWarningsAsErrors>true</TreatWarningsAsErrors>", "", set), "msbuild", "App.csproj", "-nologo", "-t:_NWB_CheckBuild;_NWB_CheckPackage", "-p:NWB_IsDevEnv=True").Output;
        string Codes(string output) => string.Join(" ", Regex.Matches(output, "(?<=(error|warning) NWB)[A-Z]+[0-9]{3}").Select(m => m.Value).Order());

        var warned = Of("warned", Two);
        Assert.Equal("SHARED020 VER001", Codes(warned));
        Assert.Contains("App.csproj sets <Version>3.2.1</Version>, which wins", warned);
        var stopped = Of("stopped", Two + "<NWB_One>x</NWB_One><NWB_Two>y</NWB_Two><TargetFrameworks>net10.0</TargetFrameworks><TargetFramework>net10.0</TargetFramework>");
        Assert.Equal("SHARED010 SHARED020 VER001", Codes(stopped).Replace("SHARED006 ", ""));
        var changed = Of("changed", "<NWB_One>x</NWB_One><NWB_Two>y</NWB_Two>");
        Assert.Contains("error NWBFIX001: App sets NWB_One, NWB_Two, which company/init.props", changed);
        Assert.Contains("<Name Condition=\"'$(Name)'==''\">value</Name>", changed);
    }

    [Fact]
    public void A_warning_says_its_NoWarn_line_and_NoWarn_silences_it()
    {
        var c = Copy("c");
        var dir = ConsumerWinsTests.Repo(c, "repo", [("NWB_TestsDir", "/no/such/folder")]);
        var loud = Run(dir, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_CheckBuild");
        Assert.Contains("warning NWBTEST031:", loud.Output);
        Assert.Contains("Silence: <NoWarn>$(NoWarn);NWBTEST031</NoWarn> in the csproj or Directory.Build.props.", loud.Output);
        var quiet = ConsumerWinsTests.Repo(c, "quiet", [("NWB_TestsDir", "/no/such/folder"), ("NoWarn", "$(NoWarn);NWBTEST031")]);
        Assert.DoesNotContain("warning NWBTEST031", Run(quiet, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_CheckBuild").Output);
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
        (string Name, (string, string)[] Set, string Csproj, string Tags)[] cases =
        [
            ("default", [("PackageTags", "team-a")], "", "<tags>team-a ticket:ABC-123</tags>"),
            ("own", [("PackageTags", "team-a")], "    <PackageTags>mine</PackageTags>\n", "<tags>mine</tags>"),
            ("noticket", [("PackageTags", "team-a"), ("NWB_TicketPackageTag", "")], "", "<tags>team-a ticket:ABC-123</tags>"),
        ];
        foreach (var (name, set, csproj, tags) in cases)
        {
            var dir = ConsumerWinsTests.Repo(c, name, [.. set, ("RepositoryUrl", "https://git.example/repo"), ("IsPackable", "True"), ("TreatWarningsAsErrors", "False"), ("EnablePackageValidation", "False")], csproj);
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
        (string Code, (string, string)[] Set, string Project, string DevEnv, string Property, string Want)[] cases =
        [
            ("NWBOVR001", [("NWB_VersionStrategy", "SemVer"), ("VersionPrefix", "5.0.0")], "Probe.csproj", "True", "Version", "5.0.0"),
            ("NWBOVR004", [("NWB_VersionStrategy", "DateBased"), ("VersionPrefix", "5.0.0")], "Probe.csproj", "False", "VersionPrefix", "5.0.0"),
        ];
        foreach (var (code, set, project, dev, property, want) in cases)
        {
            foreach (var silenced in new[] { false, true })
            {
                var dir = ConsumerWinsTests.Repo(c, code + silenced, silenced ? [.. set, ("NoWarn", $"$(NoWarn);{code}")] : set);
                File.WriteAllText(Path.Combine(dir, project), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
                Assert.Equal(want, ConsumerWinsTests.Evaluate(dir, null, [property], project)[property]);
                var r = Run(dir, "msbuild", project, "-nologo", "-t:_NWB_CheckProject", $"-p:NWB_IsDevEnv={dev}");
                if (silenced) Assert.DoesNotContain($"warning {code}", r.Output);
                else Assert.Contains($"warning {code}:", r.Output);
            }
        }
    }

    static string Manifest(string version) =>
        $"{{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {{\n    \"{Kit.ToolPackage.ToLowerInvariant()}\": {{\n      \"version\": \"{version}\",\n      \"commands\": [\n        \"{Kit.ToolCommand}\"\n      ]\n    }}\n  }}\n}}\n";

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
        foreach (var a in new[] { "-NoProfile", "-NonInteractive" }.Concat(script == "-Command" ? [script] : ["-File", script]).Concat(args)) psi.ArgumentList.Add(a);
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
        var c = Copy("c", "module EF on");
        var res = Path.Combine(TestKit.Gen(c), "Northwind.Build.EF", "res");
        Assert.True(File.Exists(Path.Combine(res, "apply-specific-migration.ps1")));
        var repo = scratch.Dir("ef");
        File.WriteAllText(Path.Combine(repo, "global.json"), "{}");
        var add = Path.Combine(res, "apply-migrations.ps1");

        var none = Pwsh(repo, add);
        Assert.Equal(1, none.Code);
        Assert.Contains("NWBEF001: No EF init script under", none.Output);

        var missing = Pwsh(repo, add, "-initFile", "nope.ps1");
        Assert.Equal(1, missing.Code);
        Assert.Contains($"NWBEF009: -initFile {Path.Combine(repo, "nope.ps1")} does not exist.", missing.Output);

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

        var d = Copy("d", "module EF on", "feature EF.SqlScript off", "feature EF.ApplySpecific off");
        var resD = Path.Combine(TestKit.Gen(d), "Northwind.Build.EF", "res");
        Assert.False(File.Exists(Path.Combine(resD, "apply-specific-migration.ps1")));
        Assert.False(File.Exists(Path.Combine(resD, "generate-migrations-sql-script.ps1")));
        Assert.DoesNotContain("EFSqlScriptScript", TestKit.Read(d, "Northwind.Build.EF/EF.props"));
    }

    [Fact]
    public void G_the_EF_scripts_run_dotnet_ef_on_the_repository_root()
    {
        if (!HasPwsh()) return;
        var res = Path.Combine(TestKit.Gen(Copy("c", "module EF on")), "Northwind.Build.EF", "res");
        var repo = scratch.Dir(Path.Combine("ef-run", "repo"));
        const string empty = "protected override void Up(MigrationBuilder migrationBuilder) { }";
        foreach (var (file, text) in new[]
        {
            (".msbuild/.init/ef.ps1", "$dbContext = 'X'\n$dbContextProj = 'data/App.csproj'\n$efToolMajorVersion = 10\nfunction dotnet { Write-Host \"ran $args\"; if ($args[0] -eq 'new') { New-Item -ItemType File -Force .config/dotnet-tools.json | Out-Null }; $global:LASTEXITCODE = if ($args -contains 'Bad' -or $args[0] -eq $env:EF_FAILS) { 3 } else { 0 } }\n"),
            ("../global.json", "{}"), ("../Directory.Build.props", "<Project><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>"),
            ("data/App.csproj", "<Project />"), ("data/20240101000000_Sync_Orders.cs", empty), ("data/20250101000000_Orders.cs", empty), ("src/deep/x", ""),
        })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(repo, file))!);
            File.WriteAllText(Path.Combine(repo, file), text);
        }
        (int Code, string Output) Run(string script, params string[] args) => Pwsh(Path.Combine(repo, "src", "deep"), Path.Combine(res, script), args);

        var added = Run("add-migration.ps1", "-migrationName", "Orders");
        Assert.Equal(0, added.Code);
        Assert.Contains($"ran build {Path.Combine(repo, "data", "App.csproj")} --no-restore", added.Output);
        Assert.Equal(["20240101000000_Sync_Orders.cs"], Directory.GetFiles(Path.Combine(repo, "data"), "*.cs").Select(Path.GetFileName));

        var failed = Run("add-migration.ps1", "-migrationName", "Bad");
        Assert.Equal(3, failed.Code);
        Assert.Contains("NWBEF006: 'dotnet ef migrations add Bad' failed with exit code 3", failed.Output);

        // The manifest is the repository's, not the one of a root above it, and the tool has to install.
        Assert.True(File.Exists(Path.Combine(repo, ".config", "dotnet-tools.json")));
        Assert.False(File.Exists(Path.Combine(repo, "..", ".config", "dotnet-tools.json")));
        var tool = Pwsh(repo, "-Command", "$env:EF_FAILS = 'tool'; & '" + Path.Combine(res, "apply-migrations.ps1") + "'; exit $LASTEXITCODE");
        Assert.Contains("NWBEF011: Installing dotnet-ef 10.* failed", tool.Output);
        Assert.Equal(1, tool.Code);
        foreach (var command in new[] { "apply-migrations.ps1", "apply-specific-migration.ps1' -migrationName 'A", "remove-migration.ps1", "generate-migrations-sql-script.ps1' -fromMigration '0" })
        {
            var ef = Pwsh(repo, "-Command", "$env:EF_FAILS = 'ef'; & '" + Path.Combine(res, command) + "'; exit $LASTEXITCODE");
            Assert.Equal((command, 3), (command, ef.Code));
            Assert.Contains("NWBEF006: 'dotnet ef ", ef.Output);
        }

        Assert.DoesNotContain("--idempotent", Run("generate-migrations-sql-script.ps1", "-fromMigration", "0").Output);
        Assert.Contains("ran ef migrations script 0 --idempotent -o " + Path.Combine(repo, "generatedEfMigrationsScript.sql"), Run("generate-migrations-sql-script.ps1", "-fromMigration", "0", "-idempotent").Output);
    }
}
