using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Round 9: a flat gen/ with no copies, the hook files, the tool manifest, config-version, the changes page, tamper evidence, LF.</summary>
public sealed class Round9Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static List<string> Entries(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        return zip.Entries.Select(e => e.FullName).Where(e => !e.StartsWith("package/", StringComparison.Ordinal) && !e.StartsWith("_rels/", StringComparison.Ordinal) && e != "[Content_Types].xml").Order(StringComparer.Ordinal).ToList();
    }

    static string Entry(string nupkg, string name)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        using var r = new StreamReader(zip.GetEntry(name)!.Open());
        return r.ReadToEnd();
    }

    [Fact]
    public void Gen_is_flat_and_the_package_keeps_the_resolver_layout_with_each_company_file_and_the_icon_once()
    {
        var c = TestKit.Sample(scratch, "c");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var top = Directory.EnumerateFileSystemEntries(gen).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal([".features", ".manifest", "Contoso.Build.Catalog", "Contoso.Build.CiMetadata", "Contoso.Build.Core", "Contoso.Build.EF", "Contoso.Build.Families", "Contoso.Build.GitLab",
            "Contoso.Build.Locals", "Contoso.Build.Microsoft", "Contoso.Build.Packaging", "Contoso.Build.Roslyn", "Contoso.Build.Sdk.csproj", "Contoso.Build.Testing", "GENERATED.json",
            "README.md", "Sdk.props", "Sdk.targets", "THIRD-PARTY-NOTICES.txt", "changes.md", "ci", "modules.txt", "pack.sh", "res"], top);
        Assert.DoesNotContain(TestKit.Files(gen), f => f.Contains("company/") || f.Contains("custom/") || f.StartsWith("Sdk/") || f.Contains("msbuild/"));

        var p = TestKit.Dasdk("pack", c, "1.2.3");
        Assert.True(p.Code == 0, p.All);
        var nupkg = p.Output.Trim();
        var entries = Entries(nupkg);
        foreach (var e in new[] { "Sdk/Sdk.props", "Sdk/Sdk.targets", "Sdk/msbuild/Contoso.Build.Core/Core.props", "Sdk/msbuild/Contoso.Build.EF/res/init.ps1", "Sdk/custom/company/defaults.props",
                     "Sdk/custom/company/packaging.targets", "Sdk/res/package.icon.png", "README.md", "THIRD-PARTY-NOTICES.txt" })
            Assert.Single(entries, e);
        Assert.Single(entries, e => e.EndsWith(".png", StringComparison.Ordinal));
        Assert.Single(entries, e => e.EndsWith("defaults.props", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, e => e.StartsWith("Sdk/ci/", StringComparison.Ordinal) || e.EndsWith(".csproj", StringComparison.Ordinal) || e.Contains("GENERATED"));
        Assert.Contains("<icon>Sdk/res/package.icon.png</icon>", Entry(nupkg, "Contoso.Build.Sdk.nuspec"));
        Assert.Equal(File.ReadAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "defaults.props")), Entry(nupkg, "Sdk/custom/company/defaults.props"));
    }

    [Fact]
    public void Editing_a_company_file_needs_no_generate_and_the_next_package_carries_the_edit()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var defaults = Path.Combine(Path.GetDirectoryName(c)!, "company", "defaults.props");
        File.WriteAllText(defaults, File.ReadAllText(defaults).Replace("</Project>", "  <PropertyGroup>\n    <Round9Edit>yes</Round9Edit>\n  </PropertyGroup>\n</Project>"));
        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.True(check.Code == 0, check.All);
        Assert.Contains("no change", check.Output);
        var p = TestKit.Dasdk("pack", c, "1.2.4");
        Assert.True(p.Code == 0, p.All);
        Assert.Contains("<Round9Edit>yes</Round9Edit>", Entry(p.Output.Trim(), "Sdk/custom/company/defaults.props"));
        var v = TestKit.Dasdk("verify", p.Output.Trim(), "--config", c);
        Assert.True(v.Code == 0, v.All);
        Assert.Contains("ok:   the package's Sdk/ is gen/ of the configuration and the company's files, byte for byte", v.Output);
    }

    static string HooksCopy(Scratch scratch, string name, params (string File, string Text)[] files)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, "custom-hooks company/msbuild"]);
        var hooks = Path.Combine(Path.GetDirectoryName(c)!, "company", "msbuild");
        Directory.CreateDirectory(hooks);
        foreach (var (file, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(hooks, file))!);
            File.WriteAllText(Path.Combine(hooks, file), text);
        }
        return c;
    }

    [Fact]
    public void Hook_files_register_the_company_files_by_hand_and_the_checks_follow_their_imports()
    {
        var c = HooksCopy(scratch, "c",
            ("before-sdk.props", "<Project>\n  <Import Project=\"$(MSBuildThisFileDirectory)inner/defaults.props\" />\n</Project>\n"),
            ("inner/defaults.props", "<Project>\n  <PropertyGroup>\n    <NWB_DefaultPackageTags>northwind</NWB_DefaultPackageTags>\n  </PropertyGroup>\n</Project>\n"),
            ("after-sdk.targets", "<Project>\n  <Target Name=\"NorthwindHello\" />\n</Project>\n"));
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var props = TestKit.Read(c, "Sdk.props");
        Assert.Contains("<Import Project=\"$(MSBuildThisFileDirectory)custom/company/msbuild/before-sdk.props\" Condition=\"Exists('$(MSBuildThisFileDirectory)custom/company/msbuild/before-sdk.props')\" />", props);
        Assert.Contains("custom/company/msbuild/after-sdk.props", props);
        Assert.Contains("custom/company/msbuild/after-sdk.targets", TestKit.Read(c, "Sdk.targets"));
        Assert.Contains("<None Include=\"../company/msbuild/**\" Pack=\"true\" PackagePath=\"Sdk/custom/company/msbuild/\" />", TestKit.Read(c, "Northwind.Build.Sdk.csproj"));

        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "msbuild", "inner", "more.props"), "<Project />\n");
        var p = TestKit.Dasdk("pack", c, "1.0.0");
        Assert.True(p.Code == 0, p.All);
        Assert.Contains("Sdk/custom/company/msbuild/inner/more.props", Entries(p.Output.Trim()));
        var unreached = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, unreached.Code);
        Assert.Contains("company/msbuild/inner/more.props: under custom-hooks company/msbuild/, but no hook file imports it", unreached.All);
        File.Delete(Path.Combine(Path.GetDirectoryName(c)!, "company", "msbuild", "inner", "more.props"));
        var v = TestKit.Dasdk("verify", p.Output.Trim(), "--config", c);
        Assert.Contains("ok:   every custom file is imported", v.Output);

        var target = HooksCopy(scratch, "t", ("after-sdk.targets", "<Project>\n  <Target Name=\"_NWB_ValidateGuards\" />\n</Project>\n"));
        var t = TestKit.Dasdk("generate", target);
        Assert.Equal(1, t.Code);
        Assert.Contains("company/msbuild/after-sdk.targets:2: redefines the SDK's target _NWB_ValidateGuards", t.Error);
        var outside = HooksCopy(scratch, "o", ("before-sdk.props", "<Project>\n  <Import Project=\"../elsewhere.props\" />\n</Project>\n"));
        var o = TestKit.Dasdk("generate", outside);
        Assert.Equal(1, o.Code);
        Assert.Contains("imports ../elsewhere.props, outside custom-hooks company/msbuild/", o.Error);
        var both = TestKit.Config(scratch, "b", [.. TestKit.Minimal, "custom-hooks company", "custom props-before company/x.props"]);
        Assert.Contains("two ways to register the company's files", TestKit.Dasdk("generate", both).Error);
    }

    [Fact]
    public void Generate_names_the_released_tool_in_the_manifest_and_tells_a_local_build_apart()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("this tool is a local build", r.Output);
        Assert.Contains("dotnet tool install --local", r.Output);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(c)!, ".config", "dotnet-tools.json")));

        var pkg = TestKit.Kit.ToolPackage;
        var fresh = ToolManifest.Set(null, pkg, "11.2.0", Kit.ToolCommand);
        Assert.Contains($"\"{pkg.ToLowerInvariant()}\": {{", fresh);
        Assert.Contains("\"version\": \"11.2.0\"", fresh);
        Assert.DoesNotContain("\r", fresh);
        var withEf = "{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {\n    \"dotnet-ef\": { \"version\": \"10.0.1\", \"commands\": [\"dotnet-ef\"] }\n  }\n}\n";
        var both = ToolManifest.Set(withEf, pkg, "11.2.0", Kit.ToolCommand);
        Assert.Contains("\"dotnet-ef\"", both);
        Assert.Contains("\"11.2.0\"", both);
        Assert.Same(both, ToolManifest.Set(both, pkg, "11.2.0", Kit.ToolCommand));
        Assert.Contains("\"11.3.0\"", ToolManifest.Set(both, pkg, "11.3.0", Kit.ToolCommand));
        Assert.DoesNotContain("\"11.2.0\"", ToolManifest.Set(both, pkg, "11.3.0", Kit.ToolCommand));
    }

    [Fact]
    public void Generate_keeps_the_one_tool_manifest_a_repository_has()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        var config = DragoAnt.Build.Sdk.Gen.Config.Load(c);
        var dir = Path.GetDirectoryName(c)!;
        string Place(params string[] p) => Path.Combine([dir, .. p]);
        Assert.Equal(Place(".config", "dotnet-tools.json"), ToolManifest.PathOf(TestKit.Kit, config));
        File.WriteAllText(Place("dotnet-tools.json"), "{ \"version\": 1, \"isRoot\": true, \"tools\": {} }");
        Assert.Equal(Place("dotnet-tools.json"), ToolManifest.PathOf(TestKit.Kit, config));
        Directory.CreateDirectory(Place(".config"));
        File.WriteAllText(Place(".config", "dotnet-tools.json"), "{ \"version\": 1, \"isRoot\": true, \"tools\": {} }");
        Assert.Equal(Place(".config", "dotnet-tools.json"), ToolManifest.PathOf(TestKit.Kit, config));
        File.WriteAllText(Place("dotnet-tools.json"), ToolManifest.Set(null, TestKit.Kit.ToolPackage, "11.0.0", Kit.ToolCommand));
        Assert.Equal(Place("dotnet-tools.json"), ToolManifest.PathOf(TestKit.Kit, config));
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.Contains("generate sdk.conf --check", TestKit.Read(c, "ci/gitlab-ci.yml"));
    }

    [Fact]
    public void Config_version_is_written_and_a_changed_key_says_what_to_write_instead()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.EndsWith($"config-version {ConfigHistory.Current}\n", File.ReadAllText(c).Replace("\r\n", "\n"));
        Assert.Contains($"\"version\": {ConfigHistory.Current}", TestKit.Read(c, "GENERATED.json"));
        var before = File.ReadAllText(c);
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--check").Code);
        Assert.Equal(before, File.ReadAllText(c));

        var id = TestKit.Dasdk("generate", TestKit.Config(scratch, "id", [.. TestKit.Minimal, "package-id Northwind.Sdk"]));
        Assert.Equal(1, id.Code);
        Assert.Contains("line 6: 'package-id' is gone: the package id is <prefix>.Sdk; delete the line", id.Error);
        Assert.DoesNotContain("unknown key", id.Error);

        var old = TestKit.Config(scratch, "old", [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/", "deferred-text Run sdkgen generate first"]);
        var o = TestKit.Dasdk("generate", old);
        Assert.Equal(1, o.Code);
        Assert.Contains("line 6: help-url changed in config-version 3 (this file is 1): help-url names the codes page", o.Error);
        Assert.Contains("for the root of the docs site write docs-url <url> instead", o.Error);
        Assert.Contains($"line 7: the tool's command changed in config-version 4 (this file is 1): the tool's command is {Kit.ToolCommand} now", o.Error);
        Assert.DoesNotContain("config-version", File.ReadAllText(old));

        var current = TestKit.Config(scratch, "cur", [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/", $"config-version {ConfigHistory.Current}"]);
        Assert.Equal(0, TestKit.Dasdk("generate", current).Code);
        var newer = TestKit.Dasdk("generate", TestKit.Config(scratch, "new", [.. TestKit.Minimal, "config-version 99"]));
        Assert.Equal(1, newer.Code);
        Assert.Contains("this configuration is for a newer tool", newer.Error);
    }

    [Fact]
    public void A_regenerate_that_changes_names_writes_what_changed_for_repositories_into_the_docs_site()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.Contains("The first generation of Contoso.Build.Sdk", TestKit.Read(c, "changes.md"));
        var kit = TestKit.KitCopy(scratch, "kit");
        TestKit.Edit(Path.Combine(kit, "kit/msbuild/__N__.Packaging/Packaging.props"), "    <!--#if (Feature_Packaging_NuGetAudit) -->\n",
            "    <!--#if (Feature_Packaging_NuGetAudit) -->\n    <__P__NewSwitch Condition=\"'$(__P__NewSwitch)'==''\">true</__P__NewSwitch>\n");
        var r = TestKit.Dasdk("generate", c, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        var changes = TestKit.Read(c, "changes.md");
        Assert.Contains("| Packaging | `CTSDK_NewSwitch` | property added (feature Packaging.NuGetAudit) | new: see the properties page |", changes);
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--kit", kit).Code);
        Assert.Equal(changes, TestKit.Read(c, "changes.md"));
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--kit", kit, "--check").Code);

        var site = Path.Combine(Path.GetDirectoryName(c)!, "site");
        TemplateRunner.CopyTree(Path.Combine(TestKit.Root, "docs"), Path.Combine(kit, "docs"));
        var d = TestKit.Dasdk("docs", c, "--out", site, "--kit", kit);
        Assert.True(d.Code == 0, d.All);
        var html = File.ReadAllText(Path.Combine(site, "changes.html"));
        Assert.Contains("<code>CTSDK_NewSwitch</code>", html);
        Assert.Contains("href=\"changes.html\"", File.ReadAllText(Path.Combine(site, "index.html")));
    }

    [Fact]
    public void Check_names_a_hand_edited_generated_file_and_GENERATED_records_the_tool()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var json = TestKit.Read(c, "GENERATED.json");
        Assert.Matches("\"sha256\": \"[0-9a-f]{64}\",\\s*\"build\"", json);
        Assert.Contains($"\"version\": \"{Kit.ToolVersion}\"", json);
        TestKit.Edit(Path.Combine(TestKit.Gen(c), "Contoso.Build.Core", "Core.props"), "</Project>", "<!-- edit -->\n</Project>");
        File.Delete(Path.Combine(TestKit.Gen(c), "pack.sh"));
        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, check.Code);
        Assert.Contains("--check: gen/Contoso.Build.Core/Core.props was changed by hand since it was generated", check.Output);
        Assert.Contains("--check: gen/pack.sh was removed by hand since it was generated", check.Output);
    }

    [Fact]
    public void A_gen_in_the_nested_layout_of_earlier_tools_upgrades_to_the_flat_one_with_no_decision()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        var sdk = Path.Combine(gen, "Sdk");
        Directory.CreateDirectory(Path.Combine(sdk, "msbuild"));
        File.Move(Path.Combine(gen, "Sdk.props"), Path.Combine(sdk, "Sdk.props"));
        File.Move(Path.Combine(gen, "Sdk.targets"), Path.Combine(sdk, "Sdk.targets"));
        foreach (var d in Directory.EnumerateDirectories(gen, "Contoso.Build.*").ToList()) Directory.Move(d, Path.Combine(sdk, "msbuild", Path.GetFileName(d)));
        Directory.Move(Path.Combine(gen, "res"), Path.Combine(sdk, "res"));
        Directory.CreateDirectory(Path.Combine(sdk, "custom", "company"));
        File.Copy(Path.Combine(Path.GetDirectoryName(c)!, "company", "defaults.props"), Path.Combine(sdk, "custom", "company", "defaults.props"));
        Manifest.Write(gen);
        Assert.True(Layout.IsNested(gen));

        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("removed  Sdk/Sdk.props", r.Output);
        Assert.Contains("added    Sdk.props", r.Output);
        Assert.DoesNotContain("DECIDE", r.Output);
        Assert.False(Directory.Exists(sdk));
        Assert.Contains("changes no property, item or check code", TestKit.Read(c, "changes.md"));
    }

    [Fact]
    public void Gen_is_the_same_on_every_OS_LF_line_ends_and_a_sorted_manifest_even_from_a_CRLF_kit()
    {
        var a = TestKit.Sample(scratch, "a");
        Assert.Equal(0, TestKit.Dasdk("generate", a).Code);
        foreach (var f in TestKit.Files(TestKit.Gen(a)).Where(f => !f.EndsWith(".png")))
            Assert.DoesNotContain((byte)'\r', File.ReadAllBytes(Path.Combine(TestKit.Gen(a), f)));
        var manifest = File.ReadAllLines(Path.Combine(TestKit.Gen(a), ".manifest")).Select(l => l[(l.IndexOf("  ", StringComparison.Ordinal) + 2)..]).ToList();
        Assert.Equal(manifest.Order(StringComparer.Ordinal), manifest);

        var kit = TestKit.KitCopy(scratch, "kit");
        foreach (var f in new[] { "kit/msbuild/__N__.Core/Core.targets", "kit/Sdk.props", "kit/msbuild/__N__.EF/res/init.ps1" })
            File.WriteAllText(Path.Combine(kit, f), File.ReadAllText(Path.Combine(kit, f)).Replace("\r\n", "\n").Replace("\n", "\r\n"));
        var b = TestKit.Sample(scratch, "b");
        var r = TestKit.Dasdk("generate", b, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        Assert.Equal(File.ReadAllText(Path.Combine(TestKit.Gen(a), ".manifest")), File.ReadAllText(Path.Combine(TestKit.Gen(b), ".manifest")));
    }
}
