using System.IO.Compression;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The content, the package DragoAnt.Build.Sdk at the version sdk.yml pins: an ordinary restore finds it, and its tool-version says which tool reads it.</summary>
public sealed class ContentTests : IDisposable
{
    static int last = 9000;

    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    /// <summary>A version no other test uses: with NUGET_PACKAGES set they share a packages folder.</summary>
    static string NewVersion(string suffix = "") => $"11.0.{Interlocked.Increment(ref last)}{suffix}";

    static TestKit.Result Cli(params string[] args)
    {
        var (o, e) = (new StringWriter(), new StringWriter());
        return new TestKit.Result(Program.Run(args, o, e), o.ToString(), e.ToString());
    }

    static void Ok(TestKit.Result r) => Assert.True(r.Code == 0, r.All);

    string Feed => scratch.Dir("feed");

    string Publish(string version, string toolVersion = "1.0", Action<string>? change = null)
    {
        var kit = TestKit.KitCopy(scratch, "content-" + version);
        File.WriteAllText(Path.Combine(kit, "template", "tool-version"), toolVersion + "\n");
        change?.Invoke(kit);
        File.WriteAllText(Path.Combine(kit, "DragoAnt.Build.Sdk.nuspec"), $"<package><metadata><id>DragoAnt.Build.Sdk</id><version>{version}</version><authors>a</authors><description>d</description><packageTypes><packageType name=\"MSBuildSdk\" /></packageTypes></metadata></package>");
        ZipFile.CreateFromDirectory(kit, Path.Combine(Feed, $"DragoAnt.Build.Sdk.{version}.nupkg"));
        return version;
    }

    /// <summary>A configuration in a repository whose nuget.config, one folder up, knows the feed alone.</summary>
    string Repo(string name, string version, params string[] extra)
    {
        File.WriteAllText(Path.Combine(scratch.Dir(name), "nuget.config"), NuGetConfig);
        return TestKit.Config(scratch, name + "/build", [.. TestKit.Minimal, "sdk " + version, .. extra]);
    }

    string NuGetConfig => $"<configuration>\n  <config><add key=\"globalPackagesFolder\" value=\"{scratch.Dir("packages")}\" /></config>\n  <packageSources><clear /><add key=\"feed\" value=\"{Feed}\" /></packageSources>\n  <packageSourceMapping><clear /></packageSourceMapping>\n  <fallbackPackageFolders><clear /></fallbackPackageFolders>\n</configuration>\n";

    static Dictionary<string, string> Snapshot(string dir) => TestKit.Files(dir).ToDictionary(f => f, f => File.ReadAllText(Path.Combine(dir, f)));

    static string Beside(string config, string file) => Path.Combine(Path.GetDirectoryName(config)!, file);

    [Fact]
    public void The_pinned_content_comes_from_the_repositorys_own_feed_and_offline_from_the_cache()
    {
        var c = Repo("c", Publish(NewVersion("-local.1")));
        Ok(Cli("generate", c));
        Assert.Matches($"\ntool: {Kit.ToolVersion}\nsdk: 11\\.0\\.\\d+-local\\.1\nfiles:\n", TestKit.Lock(c));
        var other = TestKit.Config(scratch, "other", TestKit.Minimal);
        Ok(TestKit.DaSdk("generate", other));
        Assert.Equal(Snapshot(TestKit.Gen(other)), Snapshot(TestKit.Gen(c)));
        foreach (var f in Directory.GetFiles(Feed)) File.Delete(f);
        Ok(Cli("generate", c, "--check"));
    }

    [Theory]
    [InlineData("100%25")]
    [InlineData("a%3Bb")]
    [InlineData("$(b)")]
    [InlineData("@(b)")]
    [InlineData("it's")]
    [InlineData("a&b")]
    public void The_repositorys_feed_is_found_whatever_its_path(string folder)
    {
        var c = Repo(folder, Publish(NewVersion()));
        Ok(Cli("generate", c));
    }

    [Fact]
    public void A_pack_needs_no_content()
    {
        var c = Repo("c", Publish(NewVersion()));
        Ok(Cli("generate", c));
        Directory.Delete(scratch.Dir("packages"), recursive: true);
        Directory.Delete(Feed, recursive: true);
        Ok(Cli("pack", c, "1.2.3"));
    }

    [Fact]
    public void A_pin_the_lock_does_not_name_fails_the_check_until_it_is_generated()
    {
        var (one, two) = (Publish(NewVersion()), Publish(NewVersion()));
        var c = Repo("c", one);
        Ok(Cli("generate", c));
        TestKit.Edit(c, one, two);
        var r = Cli("generate", c, "--check");
        Assert.Equal(1, r.Code);
        Assert.Contains($"sdk.lock is of tool {Kit.ToolVersion} and DragoAnt.Build.Sdk {one}, not of {Kit.ToolVersion} and {two}", r.Output);
        Ok(Cli("generate", c));
        Ok(Cli("generate", c, "--check"));
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("11.*")]
    [InlineData("[11.0.0]")]
    [InlineData("11.0")]
    [InlineData("")]
    public void The_pin_is_one_exact_version(string version)
    {
        var r = Cli("generate", version.Length > 0 ? Repo("c", version) : TestKit.Config(scratch, "c", TestKit.Minimal));
        Assert.Equal(1, r.Code);
        Assert.Contains("'sdk' is one exact version of DragoAnt.Build.Sdk, 'sdk: 11.0.0'", r.Error);
    }

    [Fact]
    public void A_version_no_source_has_is_named_with_what_NuGet_says()
    {
        Publish(NewVersion());
        var r = Cli("generate", Repo("c", "11.0.8999"));
        Assert.Equal(1, r.Code);
        Assert.Contains("DragoAnt.Build.Sdk 11.0.8999 does not restore", r.Error);
        Assert.Contains("NU1101", r.Error.Replace("NU1102", "NU1101"));
    }

    /// <summary>Whatever else a newer content or its configuration holds, an older tool says only that it is too old.</summary>
    [Fact]
    public void A_tool_too_old_for_the_content_writes_nothing_and_says_what_to_do()
    {
        var version = Publish(NewVersion(), "99.1", kit => File.WriteAllText(Path.Combine(kit, "template", "kit.modules"), "a form of tomorrow\n"));
        var c = Repo("c", version, "key-of-tomorrow x");
        File.WriteAllText(Beside(c, "migration.yml"), "key-of-tomorrow: x\n");
        TestKit.Git(Path.GetDirectoryName(c)!, "init", "-q");
        var before = Snapshot(Path.GetDirectoryName(c)!);
        foreach (var args in new string[][] { ["generate", c], ["generate", c, "--check"], ["generate", c, "--force"], ["test", c], ["docs", c], ["update", c, version], ["migrate", Path.GetDirectoryName(c)!, "--config", c] })
        {
            var r = Cli(args);
            Assert.Equal((args[0], 1), (args[0], r.Code));
            Assert.Contains($"DragoAnt.Build.Sdk {version} needs the tool 99.1 or later, and this one is {Kit.ToolVersion}: dotnet tool update dragoant.build.sdk.tool", r.Error);
            Assert.Equal(before, Snapshot(Path.GetDirectoryName(c)!));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData("1.0.0-beta.1")]
    [InlineData("v1.0")]
    public void A_content_without_the_line_is_none(string? line)
    {
        var version = Publish(NewVersion(), line ?? "", kit => { if (line == null) File.Delete(Path.Combine(kit, "template", "tool-version")); });
        var r = Cli("generate", Repo("c", version));
        Assert.Equal(1, r.Code);
        Assert.Contains($"DragoAnt.Build.Sdk {version} has no template/tool-version, one line such as 1.0", r.Error);
    }

    [Fact]
    public void Update_takes_the_newest_stable_content_or_the_one_named()
    {
        var one = Publish(NewVersion());
        var c = Repo("c", one);
        File.WriteAllText(c, File.ReadAllText(c).Replace($"sdk: '{one}'", $"sdk: {one}   # the content"));
        Ok(Cli("generate", c));
        var two = Publish(NewVersion(), change: kit => File.AppendAllText(Path.Combine(kit, "template", "Sdk.props"), "<!-- two -->\n"));
        var beta = Publish(NewVersion("-beta.1"));
        var r = Cli("update", c);
        Ok(r);
        Assert.Contains($"sdk: {one} -> {two}", r.Output);
        Assert.Contains($"\nsdk: {two}   # the content\n", File.ReadAllText(c).Replace("\r\n", "\n"));
        Assert.EndsWith("<!-- two -->\n", TestKit.Read(c, "Sdk.props"));
        Ok(Cli("generate", c, "--check"));

        Ok(Cli("update", c, beta));
        Assert.Contains($"\nsdk: {beta}\n", TestKit.Lock(c));
        var back = Cli("update", c);
        Assert.Equal(1, back.Code);
        Assert.Contains($"the newest stable DragoAnt.Build.Sdk is {two}, older than {beta}; name a version to go back", back.Error);
    }

    [Fact]
    public void Update_leaves_the_configuration_when_there_is_no_stable_version_or_the_copy_cannot_be_written()
    {
        var beta = Publish(NewVersion("-beta.1"));
        var c = Repo("c", beta);
        Ok(Cli("generate", c));
        var r = Cli("update", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("no stable version of DragoAnt.Build.Sdk restores; a prerelease has to be named", r.Error);
        var next = Publish(NewVersion());
        File.AppendAllText(Path.Combine(TestKit.Gen(c), "Sdk.props"), "<!-- by hand -->\n");
        var before = File.ReadAllText(c);
        Assert.Equal(3, Cli("update", c, next).Code);
        Assert.Equal(before, File.ReadAllText(c));
    }

    [Fact]
    public void Migrate_without_a_configuration_reads_the_version_the_repository_pins()
    {
        var version = Publish(NewVersion(), change: kit => File.WriteAllText(Path.Combine(kit, "migration.yml"), "names:\n  Old_Name: New_Name\n"));
        var repo = scratch.Dir("repo");
        File.WriteAllText(Path.Combine(repo, "nuget.config"), NuGetConfig);
        File.WriteAllText(Path.Combine(repo, "a.props"), "<Project><PropertyGroup><Old_Name>1</Old_Name></PropertyGroup></Project>\n");
        TestKit.Git(repo, "init", "-q");
        TestKit.Git(repo, "add", "-A");
        TestKit.Git(repo, "commit", "-q", "-m", "a");
        var none = Cli("migrate", repo);
        Assert.Equal(1, none.Code);
        Assert.Contains("pin DragoAnt.Build.Sdk under msbuild-sdks in its global.json first", none.Error);
        File.WriteAllText(Path.Combine(repo, "global.json"), $"{{\n  // the build\n  \"msbuild-sdks\": {{ \"DragoAnt.Build.Sdk\": \"{version}\" }}\n}}\n");
        Ok(Cli("migrate", repo));
        Assert.Contains("<New_Name>", File.ReadAllText(Path.Combine(repo, "a.props")));
    }

    /// <summary>The kit's own package is the content.</summary>
    [Fact]
    public void The_kits_package_generates_a_company_copy()
    {
        var own = TestKit.OwnCopy(scratch);
        TemplateRunner.CopyTree(TestKit.KitCopy(scratch, "kit"), Path.GetDirectoryName(own)!);
        var version = NewVersion("-local.1");
        Ok(TestKit.DaSdk("pack", own, version, "--out", Feed));
        using (var zip = ZipFile.OpenRead(Path.Combine(Feed, $"DragoAnt.Build.Sdk.{version}.nupkg")))
        {
            using var nuspec = new StreamReader(zip.GetEntry("DragoAnt.Build.Sdk.nuspec")!.Open());
            Assert.Matches("<tags>[^<]* da-sdk-tool-1\\.0[ <]", nuspec.ReadToEnd());
            var template = TestKit.Files(Path.Combine(TestKit.Root, "template")).Select(f => "template/" + f).ToList();
            Assert.Equal(template, zip.Entries.Select(e => Uri.UnescapeDataString(e.FullName)).Where(e => e.StartsWith("template/", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        }
        File.WriteAllText(Path.Combine(scratch.Path, "nuget.config"), NuGetConfig);
        var (a, b) = (TestKit.Sample(scratch, "a"), TestKit.Sample(scratch, "b"));
        Ok(TestKit.DaSdk("generate", a));
        TestKit.Edit(b, "sdk: '", $"sdk: '{version}' # '");
        Ok(Cli("generate", b));
        Assert.Equal(Snapshot(TestKit.Gen(a)), Snapshot(TestKit.Gen(b)));
        Ok(Cli("docs", b));
    }
}
