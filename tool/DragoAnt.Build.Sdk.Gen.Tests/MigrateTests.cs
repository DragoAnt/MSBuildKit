using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>
/// da-sdk-gen migrate on scratch git repositories: names, codes, folders, links and switches of a migration.yml; what it
/// leaves alone, what it lists, line ends, --dry-run, a second run that changes nothing, and the kit's own names.
/// </summary>
public sealed class MigrateTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Data = """
old-prefixes:
  - Old
  - OLD
vendored:
  - .tool
  - .trial
folders:
  .tool/.local: .nw/.local
  .tool/.init: .nw/.init
  .trial/.local: .nw/.local
  .trial/.init: .nw/.init
  .first/Compile: .nw/.local/Compile
  .first/Secrets/*/secrets.json: .nw/.local/*.secrets.json
names:
  Old_Branch: NW_Branch
  Old_SkipFrame: NW_SkipFrame
  Old_Root: NW_Root
  Strategy: NW_Strategy
msbuild-names:
  TestsDir: NW_TestsDir
codes:
  OLDPKG001: NWPKG001
  TOOL_1: NWGRPC001
removed:
  Old_Gone: 'delete it'
switches:
  NW_SkipFrame:
    'true': nowarn NWSHARED008;NWSHARED009
    'false': delete
  NW_AsWarning:
    'false': warnaserror NWPRE001
  NW_CleanUp:
    '*': delete
  NoUsings:
    'true': set NW_Usings=False
metadata:
  SkipRestriction:
    Google.Protobuf: NoWarn NWRES002
    '*': NW_SkipErrors NWRES001
""";

    string Repo(string name, params (string File, string Text)[] files)
    {
        var dir = scratch.Dir(name);
        TestKit.Git(dir, "init", "-q");
        TestKit.Git(dir, "config", "core.autocrlf", "false");
        TestKit.Git(dir, "config", "core.symlinks", "true");
        foreach (var (file, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, file))!);
            File.WriteAllText(Path.Combine(dir, file), text.Replace("\r\n", "\n").Replace("¶", "\r\n"));
        }
        TestKit.Git(dir, "add", "-A", "-f");
        TestKit.Git(dir, "commit", "-q", "-m", "init");
        return dir;
    }

    string Conf()
    {
        var c = TestKit.Config(scratch, "conf", TestKit.Minimal);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "migration.yml"), Data);
        return c;
    }

    static string Read(string repo, string file) => File.ReadAllText(Path.Combine(repo, file));

    static string Tree(string repo) => string.Join("\n", TestKit.Files(repo).Where(f => !f.StartsWith(".git/", StringComparison.Ordinal)).Select(f => f + " " + Convert.ToHexString(File.ReadAllBytes(Path.Combine(repo, f)))));

    /// <summary>A dry run that writes nothing, the run with the same lines, and a second one that changes nothing.</summary>
    string Migrated(string repo, int code)
    {
        var c = Conf();
        var before = Tree(repo);
        var dry = TestKit.Dasdk("migrate", repo, "--config", c, "--dry-run");
        Assert.True(dry.Code == code, dry.All);
        Assert.Equal(before, Tree(repo));
        var run = TestKit.Dasdk("migrate", repo, "--config", c, "--force");
        Assert.True(run.Code == code, run.All);
        var after = Tree(repo);
        TestKit.Git(repo, "add", "-A");
        var again = TestKit.Dasdk("migrate", repo, "--config", c, "--force");
        Assert.Contains(" 0 change(s) in 0 file(s)", again.Output);
        Assert.DoesNotMatch("(?m)^(move|drop|link):", again.Output);
        Assert.Equal(after, Tree(repo));
        return run.Output.Replace("\r\n", "\n");
    }

    [Fact]
    public void Whole_names_change_by_file_kind_and_look_alikes_changelogs_sources_and_shipped_files_stay()
    {
        var repo = Repo("r",
            ("Directory.Build.props", "<Project><PropertyGroup>\n  <Old_Branch>a</Old_Branch>\n  <NoWarn>$(NoWarn);OLDPKG001;TOOL_1;TOOL_2;OLDPKG999</NoWarn>\n  <X>$(MyOld_Branch)$(TestsDir)$(MyTestsDir)$(Old_Gone)</X>\n</PropertyGroup></Project>\n"),
            (".editorconfig", "dotnet_diagnostic.OLDPKG001.severity = none\n"), (".gitlab-ci.yml", "variables: { Old_Branch: x, Old_Else: y, TestsDir: t, Strategy: z }\n"),
            ("run.sh", "echo \"$MyOld_Branch ${Old_Branch}\"\n"), ("README.md", "[OLDPKG001](https://x/codes.md#oldpkg001), old-image\n"),
            ("CHANGES.md", "Old_Branch\n"), ("package.CHANGES.md", "Old_Branch\n"), ("Program.cs", "// Old_Branch\n"), ("bin/a.props", "Old_Branch"), (".tool/x.props", "<Old_Branch />\n"), ("sub/.tool/x.props", "<Old_Branch />\n"),
            ("crlf.props", "<Old_Branch>a</Old_Branch>¶<Old_Branch>é</Old_Branch>¶"), ("no-eol.txt", "Old_Branch"),
            ("Pkg/build/Pkg.targets", "$(Old_Branch)\n"), ("Pkg/pack/a.targets", "$(Old_Branch)\n"), ("Pkg/pack/b.props", "$(Old_Branch)\n"), ("Pkg/other/c.props", "$(Old_Branch)\n"), ("Shared/d.props", "$(Old_Branch)\n"),
            ("Pkg/Pkg.csproj", "<Project>\n  <None Update=\"pack\\a.targets\">\n    <PackagePath>build\\</PackagePath>\n  </None>\n  <None Include=\"pack/b*\" PackagePath=\"buildTransitive/\" />\n  <None Include=\"other/c.props\" PackagePath=\"content/\" />\n  <None Include=\"../Shared/d.props\" Pack=\"true\" PackagePath=\"buildMultiTargeting/\" />\n</Project>\n"));
        var said = Migrated(repo, 3);
        Assert.Equal("<Project><PropertyGroup>\n  <NW_Branch>a</NW_Branch>\n  <NoWarn>$(NoWarn);NWPKG001;NWGRPC001;TOOL_2;OLDPKG999</NoWarn>\n  <X>$(MyOld_Branch)$(NW_TestsDir)$(MyTestsDir)$(Old_Gone)</X>\n</PropertyGroup></Project>\n", Read(repo, "Directory.Build.props"));
        Assert.Equal("dotnet_diagnostic.NWPKG001.severity = none\n", Read(repo, ".editorconfig"));
        Assert.Equal("variables: { NW_Branch: x, Old_Else: y, TestsDir: t, NW_Strategy: z }\n", Read(repo, ".gitlab-ci.yml"));
        Assert.Equal("echo \"$MyOld_Branch ${NW_Branch}\"\n", Read(repo, "run.sh"));
        Assert.Equal("[NWPKG001](https://x/codes.md#nwpkg001), old-image\n", Read(repo, "README.md"));
        Assert.Equal("<NW_Branch>a</NW_Branch>\r\n<NW_Branch>é</NW_Branch>\r\n", Read(repo, "crlf.props"));
        Assert.Equal("NW_Branch", Read(repo, "no-eol.txt"));
        Assert.Equal("$(NW_Branch)\n", Read(repo, "Pkg/other/c.props"));
        foreach (var f in new[] { "CHANGES.md", "package.CHANGES.md", "Program.cs", "bin/a.props", ".tool/x.props", "sub/.tool/x.props", "Pkg/build/Pkg.targets", "Pkg/pack/a.targets", "Pkg/pack/b.props", "Shared/d.props" })
            Assert.Contains("Old_Branch", Read(repo, f));
        foreach (var f in new[] { "Pkg/build/Pkg.targets", "Pkg/pack/a.targets", "Pkg/pack/b.props", "Shared/d.props" }) Assert.Contains($"\nreview: {f}:1: Old_Branch -> NW_Branch\n", "\n" + said);
        Assert.Contains("\nDirectory.Build.props:2: Old_Branch -> NW_Branch\n", "\n" + said);
        Assert.Contains("left: Directory.Build.props:4: Old_Gone: delete it\n", said);
        Assert.Contains("left: Directory.Build.props:3: OLDPKG999 (no name of the SDK)\n", said);
        Assert.Contains("left: .gitlab-ci.yml:1: Old_Else (no name of the SDK)\n", said);
        Assert.Contains("left: .gitlab-ci.yml:1: TestsDir (a generic name: rename it by hand where it sets NW_TestsDir)\n", said);
        Assert.Contains("; 4 in files a package ships NOT made", said);
    }

    [Fact]
    public void Folders_move_at_every_build_root_with_their_paths_and_links()
    {
        var repo = Repo("r", ("global.json", "{}\n"), (".tool/.local/App.secrets.json", "{ \"a\": 1 }\n"), (".tool/.init/init.ps1", "Join-Path $PSScriptRoot '../../Dal' $env:Old_Root\n"),
            (".tool/scripts/init.ps1", "Join-Path $dir '.tool/.init' $env:Old_Root\n"), (".tool/scripts/forward.ps1", ". \"$PSScriptRoot/../.init/init.ps1\"\n"),
            (".gitignore", "/.tool/.local/*.user.json\n"), ("App.slnx", "<File Path=\".tool\\.local\\App.secrets.json\" />\n"), (".gitlab-ci.yml", "cache: [.tool/.init/, .tool/.localized]\n"),
            ("Pkg/build/Pkg.targets", ".tool/.local/\n"), ("pilots/P/global.json", "{}\n"), ("nested/global.json", "{}\n"), ("nested/.trial/.local/n.json", "n\n"));
        Link(repo, "pilots/P/.tool", "../../.tool");
        File.WriteAllText(Path.Combine(repo, ".tool", ".local", "Dev.user.json"), "{}\n");
        var said = Migrated(repo, 3);
        foreach (var f in new[] { ".nw/.local/App.secrets.json", ".nw/.local/Dev.user.json", ".nw/.init/init.ps1", "nested/.nw/.local/n.json", ".tool/scripts/init.ps1" }) Assert.True(File.Exists(Path.Combine(repo, f)), f);
        Assert.False(Directory.Exists(Path.Combine(repo, ".tool", ".local")));
        Assert.False(Directory.Exists(Path.Combine(repo, "nested", ".trial")));
        Assert.Contains("120000", TestKit.Git(repo, "ls-files", "-s", "pilots/P/.nw"));
        Assert.Equal("../../.nw", TestKit.Git(repo, "cat-file", "-p", ":pilots/P/.nw"));
        Assert.Contains("120000", TestKit.Git(repo, "ls-files", "-s", "pilots/P/.tool"));
        Assert.Contains(".nw/.init/init.ps1", TestKit.Git(repo, "diff", "--cached", "--name-status", "-M"));
        Assert.Equal("Join-Path $PSScriptRoot '../../Dal' $env:NW_Root\n", Read(repo, ".nw/.init/init.ps1"));
        Assert.Equal("/.nw/.local/*.user.json\n", Read(repo, ".gitignore"));
        Assert.Equal("<File Path=\".nw\\.local\\App.secrets.json\" />\n", Read(repo, "App.slnx"));
        Assert.Equal("cache: [.nw/.init/, .tool/.localized]\n", Read(repo, ".gitlab-ci.yml"));
        Assert.Equal("Join-Path $dir '.nw/.init' $env:Old_Root\n", Read(repo, ".tool/scripts/init.ps1"));
        Assert.Contains("review: Pkg/build/Pkg.targets:1: .tool/.local -> .nw/.local\n", said);
        Assert.Contains("left: .tool/scripts/forward.ps1:1: a path relative to .tool/ names .tool/.init: check it by hand\n", said);
        Assert.Contains("link: pilots/P/.nw -> ../../.nw\n", said);
    }

    [Fact]
    public void A_link_goes_with_the_folder_it_named()
    {
        var repo = Repo("r", ("global.json", "{}\n"), (".trial/.init/a.ps1", "a\n"), ("pilots/P/global.json", "{}\n"));
        Link(repo, "pilots/P/.trial", "../../.trial");
        Migrated(repo, 0);
        Assert.Empty(TestKit.Git(repo, "ls-files", "pilots/P/.trial"));
        Assert.Contains("120000", TestKit.Git(repo, "ls-files", "-s", "pilots/P/.nw"));
        Assert.False(Directory.Exists(Path.Combine(repo, ".trial")));
    }

    static void Link(string repo, string path, string target)
    {
        var sha = Migrate.Git(repo, target, ["hash-object", "-w", "--stdin"]).Out.Trim();
        TestKit.Git(repo, "update-index", "--add", "--cacheinfo", $"120000,{sha},{path}");
        TestKit.Git(repo, "checkout", "--", path);
        TestKit.Git(repo, "commit", "-q", "-m", "link");
    }

    [Fact]
    public void In_two_folders_the_same_file_is_dropped_and_a_different_one_stays()
    {
        var repo = Repo("r", (".tool/.local/same.json", "s\n"), (".tool/.local/differs.json", "old\n"), (".tool/.local/only.json", "o\n"), (".nw/.local/same.json", "s\n"), (".nw/.local/differs.json", "new\n"));
        var said = Migrated(repo, 4);
        Assert.Contains("conflict: .tool/.local/differs.json differs from .nw/.local/differs.json: left in place\nmove: .tool/.local/only.json -> .nw/.local/only.json\ndrop: .tool/.local/same.json (same as .nw/.local/same.json)\n", said);
        Assert.Equal("old\n", Read(repo, ".tool/.local/differs.json"));
        Assert.Equal("new\n", Read(repo, ".nw/.local/differs.json"));
        Assert.False(File.Exists(Path.Combine(repo, ".tool/.local/same.json")));
        Assert.Contains("1 file(s) differ between an old and a new folder", said);
    }

    [Fact]
    public void A_star_moves_file_by_file_and_the_rest_is_listed()
    {
        var repo = Repo("r", (".first/Secrets/My.App/secrets.json", "a\n"), (".first/Secrets/My.App/readme.txt", "x\n"), (".first/Secrets/Other/secrets.json", "o\n"), (".first/Compile/Dev.cs", "// dev\n"),
            ("My.sln", "\t.first\\Secrets\\My.App\\secrets.json = .first\\Secrets\\My.App\\secrets.json¶"));
        var said = Migrated(repo, 0);
        Assert.Equal("a\n", Read(repo, ".nw/.local/My.App.secrets.json"));
        Assert.Equal("o\n", Read(repo, ".nw/.local/Other.secrets.json"));
        Assert.Equal("// dev\n", Read(repo, ".nw/.local/Compile/Dev.cs"));
        Assert.Equal("\t.nw\\.local\\My.App.secrets.json = .nw\\.local\\My.App.secrets.json\r\n", Read(repo, "My.sln"));
        Assert.Contains("left: .first/Secrets/My.App/readme.txt: the SDK reads no such file", said);
        Assert.False(Directory.Exists(Path.Combine(repo, ".first/Secrets/Other")));
    }

    [Fact]
    public void Switches_become_what_replaces_them_and_another_shape_is_listed()
    {
        var repo = Repo("r", ("a.csproj", """
<Project>
    <Old_SkipFrame>True</Old_SkipFrame>
    <NW_SkipFrame>false</NW_SkipFrame>
    <NW_AsWarning> false </NW_AsWarning>
    <NW_AsWarning>true</NW_AsWarning>
    <NW_CleanUp>whatever</NW_CleanUp>
    <NoUsings>true</NoUsings>
    <NW_SkipFrame Condition="x">True</NW_SkipFrame>
    <PackageReference Include="Google.Protobuf" Allowed="True" SkipRestriction="True" />
    <PackageReference Include="Moq" SkipRestriction="True" Version="4" />
    <PackageReference Include="Google.Protobuf" NoWarn="NU1701" SkipRestriction="True" />
    <PackageReference Include="Moq" SkipRestriction="False" /><PackageReference Include="Google.Protobuf" SkipRestriction="True" />
    <PackageReference Include="Moq"><SkipRestriction>True</SkipRestriction></PackageReference>
</Project>

"""), ("crlf.props", "<Project>¶  <NW_SkipFrame>True</NW_SkipFrame>¶  <NW_CleanUp>x</NW_CleanUp>¶</Project>"));
        var said = Migrated(repo, 0);
        Assert.Equal("""
<Project>
    <NoWarn>$(NoWarn);NWSHARED008;NWSHARED009</NoWarn>
    <WarningsAsErrors>$(WarningsAsErrors);NWPRE001</WarningsAsErrors>
    <NW_AsWarning>true</NW_AsWarning>
    <NW_Usings>False</NW_Usings>
    <NW_SkipFrame Condition="x">True</NW_SkipFrame>
    <PackageReference Include="Google.Protobuf" Allowed="True" NoWarn="NWRES002" />
    <PackageReference Include="Moq" NW_SkipErrors="NWRES001" Version="4" />
    <PackageReference Include="Google.Protobuf" NoWarn="NU1701;NWRES002" />
    <PackageReference Include="Moq" /><PackageReference Include="Google.Protobuf" NoWarn="NWRES002" />
    <PackageReference Include="Moq"><SkipRestriction>True</SkipRestriction></PackageReference>
</Project>

""".Replace("\r\n", "\n"), Read(repo, "a.csproj"));
        Assert.Equal("<Project>\r\n  <NoWarn>$(NoWarn);NWSHARED008;NWSHARED009</NoWarn>\r\n</Project>", Read(repo, "crlf.props"));
        Assert.Contains("left: a.csproj:5: NW_AsWarning=true is no value the migration knows", said);
        Assert.Contains("NW_SkipFrame in a shape the migration does not change", said);
        Assert.Contains("SkipRestriction as an element", said);
    }

    [Fact]
    public void A_dirty_tree_no_repository_and_a_bad_file_are_refused()
    {
        var repo = Repo("r", ("a.props", "Old_Branch\n"));
        var c = Conf();
        File.AppendAllText(Path.Combine(repo, "a.props"), "x\n");
        Assert.Contains("has uncommitted changes", TestKit.Dasdk("migrate", repo, "--config", c).Error);
        Assert.Equal(1, TestKit.Dasdk("migrate", Path.Combine(repo, "none"), "--config", c).Code);
        var data = Path.Combine(Path.GetDirectoryName(c)!, "migration.yml");
        foreach (var (text, error) in new[] { ("colour:\n  a: b\n", "unknown key 'colour'"), ("names:\n  A: B\n  B: C\n", "A becomes B, which is an old name too"), ("switches:\n  A:\n    'true': maybe\n", "'nowarn <codes>'"),
                     ("folders:\n  a: ../b\n", "two paths inside the repository"), ("folders:\n  a/*: b\n", "one '*' on both sides") })
        {
            File.WriteAllText(data, text);
            var r = TestKit.Dasdk("migrate", repo, "--config", c, "--force");
            Assert.True(r.Code == 1 && r.Error.Contains(error), $"{text}: {r.All}");
        }
        File.Delete(data);
        Assert.Contains("no migration.yml beside the configuration", TestKit.Dasdk("migrate", repo, "--config", c).Error);
    }

    [Fact]
    public void Without_a_configuration_a_repository_moves_from_the_releases_before_11()
    {
        var (p, k) = (TestKit.Kit.RetiredPropertyPrefix, TestKit.Kit.RetiredCodePrefix);
        var repo = Repo("r", ("Directory.Build.props", $"<Project><PropertyGroup>\n  <{p}VersionStrategy>Manual</{p}VersionStrategy>\n  <NoWarn>$(NoWarn);{k}VER007;{k}_VER007</NoWarn>\n  <{p}SkipAudit_ReleaseTagPrefix>True</{p}SkipAudit_ReleaseTagPrefix>\n  <{p}VcsProvider>GitLab</{p}VcsProvider>\n</PropertyGroup></Project>\n"),
            (".toolkit/.local/a.json", "a\n"));
        var r = TestKit.Dasdk("migrate", repo);
        Assert.True(r.Code == 0, r.All);
        Assert.Equal($"<Project><PropertyGroup>\n  <DASDK_VersionStrategy>Manual</DASDK_VersionStrategy>\n  <NoWarn>$(NoWarn);DASDKVER007;DASDKVER007</NoWarn>\n  <NoWarn>$(NoWarn);DASDKVER007</NoWarn>\n  <{p}VcsProvider>GitLab</{p}VcsProvider>\n</PropertyGroup></Project>\n", Read(repo, "Directory.Build.props"));
        Assert.True(File.Exists(Path.Combine(repo, ".msbuild/.local/a.json")));
        Assert.Contains($"{p}VcsProvider: the package readme generator was removed", r.Output);
    }

    /// <summary>One list, in two forms: the names a repository migrates and the names the kit's guard stops on.</summary>
    [Fact]
    public void The_kits_guard_and_its_migration_have_the_same_names()
    {
        var m = Migration.Load(Path.Combine(TestKit.Root, "migration.yml"));
        var p = TestKit.Kit.RetiredPropertyPrefix;
        var guard = Regex.Matches(File.ReadAllText(Path.Combine(TestKit.Root, "company", "before-sdk.targets")), @"<_DASDK_RetiredName Include=""([^""]+)"" Now=""([^""]*)"" Condition=""'[$@]\(([^)]+)\)'!=''""");
        Assert.All(guard, g => Assert.Equal(g.Groups[1].Value, g.Groups[3].Value));
        Assert.All(m.Names.Where(n => n.Key.StartsWith(p, StringComparison.Ordinal)), n => Assert.Contains(guard, g => g.Groups[1].Value == n.Key && g.Groups[2].Value == "set " + n.Value));
        Assert.Equal(m.Names.Keys.Where(n => n.StartsWith(p, StringComparison.Ordinal)).Concat(m.Removed.Keys).Concat(m.Switches.Keys.Select(s => s.Name)).Distinct().Order(StringComparer.Ordinal), guard.Select(g => g.Groups[1].Value).Order(StringComparer.Ordinal));
        var kit = string.Concat(Directory.EnumerateFiles(Path.Combine(TestKit.Root, "kit"), "*.*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets").Select(File.ReadAllText));
        Assert.All(m.Names.Where(n => n.Value.StartsWith("DASDK_", StringComparison.Ordinal)), n => Assert.Matches($"__P__{n.Value["DASDK_".Length..]}\\b", kit));
        Assert.All(m.Names.Where(n => Regex.IsMatch(n.Value, "^DASDK[A-Z]")), n => Assert.NotNull(TestKit.Kit.Checks.Find(n.Value["DASDK".Length..], null)));
    }
}
