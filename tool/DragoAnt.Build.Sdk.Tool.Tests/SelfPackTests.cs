using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The SDK packs itself with its own rules: one layout in the repository and in the package, and no company value twice.</summary>
public sealed class SelfPackTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly byte[] Png = File.ReadAllBytes(Path.Combine(TestKit.Root, "tests", "fixtures", "Generate", "icon.png"));

    static readonly string[] Copy = [.. TestKit.Minimal, "full-manufacturer Northwind Traders", "license MIT", "copyright (c) Northwind", "ci-host git.northwind.example", "readme README.md"];

    static readonly Dictionary<string, string> Ci = new()
    {
        ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_PROJECT_URL"] = "https://git.northwind.example/build/sdk",
        ["CI_COMMIT_REF_NAME"] = "feature/ab-1", ["CI_COMMIT_SHA"] = "0123456789012345678901234567890123456789",
    };

    string Generated(string name, params string[] extra)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, [.. Copy, .. extra]), ("before-sdk.props", "<Project />\n"), ("nested/data.txt", "data\n"));
        File.WriteAllText(Dir(c, "README.md"), "# The company's readme\n");
        File.WriteAllBytes(Dir(c, "company/package.icon.png"), Png);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static Dictionary<string, byte[]> Entries(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var to = new MemoryStream();
            using var from = e.Open();
            from.CopyTo(to);
            return to.ToArray();
        });
    }

    static string Pack(string config)
    {
        var p = TestKit.DaSdk("pack", config, "1.2.3");
        Assert.True(p.Code == 0, p.All);
        return p.Output.Trim();
    }

    [Fact]
    public void The_package_has_the_layout_of_the_repository()
    {
        var c = Generated("c");
        var entries = Entries(Pack(c));
        var gen = TestKit.Files(TestKit.Gen(c)).Where(f => f.StartsWith("Northwind.Build.", StringComparison.Ordinal) && f.Contains('/') || f is "Sdk.props" or "Sdk.targets").ToList();
        Assert.Contains("Northwind.Build.EF/res/init.ps1", gen);
        foreach (var f in gen) Assert.Equal(File.ReadAllBytes(Path.Combine(TestKit.Gen(c), f)), entries["Sdk/" + f]);
        var company = TestKit.Files(Dir(c, "company")).ToList();
        foreach (var f in company) Assert.Equal(File.ReadAllBytes(Dir(c, "company/" + f)), entries["company/" + f]);
        Assert.Equal(gen.Count, entries.Keys.Count(e => e.StartsWith("Sdk/", StringComparison.Ordinal)));
        Assert.Equal(company.Count, entries.Keys.Count(e => e.StartsWith("company/", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_package_project_is_a_consumer_and_repeats_no_company_value()
    {
        var c = Generated("c");
        Assert.Equal(["$(MSBuildThisFileDirectory)Sdk.props"], TestKit.Imports(Path.Combine(TestKit.Gen(c), "Directory.Build.props")));
        Assert.Equal(["$(MSBuildThisFileDirectory)Sdk.targets"], TestKit.Imports(Path.Combine(TestKit.Gen(c), "Directory.Build.targets")));
        var csproj = TestKit.Read(c, "Northwind.Build.Sdk.csproj");
        Assert.DoesNotMatch("<(PackageId|Version|Authors|Company|Copyright|PackageLicenseExpression|PackageIcon|RepositoryUrl|RepositoryType|PackageProjectUrl)>", csproj);
        Assert.DoesNotContain("git.northwind.example", csproj);
    }

    /// <summary>What the SDK's modules give the package is there too when the copy leaves them out.</summary>
    [Theory]
    [InlineData]
    [InlineData("module Packaging out")]
    [InlineData("module CiMetadata out")]
    [InlineData("module Packaging out", "module CiMetadata out")]
    [InlineData("feature Packaging.Icon out", "feature Packaging.Readme out", "feature CiMetadata.Branch out", "feature CiMetadata.Commit out")]
    public void A_copy_without_a_module_packs_the_same_metadata(params string[] without)
    {
        var c = Generated("c", without);
        var into = Dir(c, "packed");
        var p = ConsumerWinsTests.Run(TestKit.Gen(c), Ci, "pack", "Northwind.Build.Sdk.csproj", "-nologo", "-p:Version=1.2.3", "-o", into);
        Assert.True(p.Code == 0, p.Output);
        var entries = Entries(Path.Combine(into, "Northwind.Build.Sdk.1.2.3.nupkg"));
        var nuspec = System.Text.Encoding.UTF8.GetString(entries["Northwind.Build.Sdk.nuspec"]);
        foreach (var line in new[] { "<version>1.2.3</version>", "<authors>Northwind</authors>", "<license type=\"expression\">MIT</license>", "<readme>README.md</readme>",
                     "<copyright>(c) Northwind</copyright>", "<description>MSBuild SDK with the build defaults of Northwind Traders.</description>", "<tags>msbuild sdk</tags>",
                     "<packageType name=\"MSBuildSdk\" />", "<repository type=\"git\" url=\"https://git.northwind.example/build/sdk\" branch=\"feature/ab-1\" commit=\"0123456789012345678901234567890123456789\" />" })
            Assert.Contains(line, nuspec);
        Assert.DoesNotContain("<dependencies>", nuspec);
        Assert.Equal(Png, entries[Regex.Match(nuspec, "<icon>(.+)</icon>").Groups[1].Value]);
        Assert.Equal("# The company's readme\n", System.Text.Encoding.UTF8.GetString(entries["README.md"]));
    }

    [Fact]
    public void An_SDK_that_gives_its_packages_no_owner_names_its_own()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "license MIT", "owner-defaults none"]);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var nuspec = System.Text.Encoding.UTF8.GetString(Entries(Pack(c))["Northwind.Build.Sdk.nuspec"]);
        Assert.Contains("<authors>Northwind</authors>", nuspec);
        Assert.Contains("<license type=\"expression\">MIT</license>", nuspec);
        Assert.DoesNotContain("<icon>", nuspec);
    }

    [Theory]
    [InlineData("icon company/package.icon.png")]
    [InlineData("package-props company/before-sdk.props")]
    [InlineData("local-folder-readme company/folder-readme.md")]
    [InlineData("package-url ci")]
    public void A_key_the_company_folder_replaces_is_unknown(string line)
    {
        var r = TestKit.DaSdk("generate", TestKit.Config(scratch, "c", [.. TestKit.Minimal, line]));
        Assert.Equal(1, r.Code);
        Assert.Contains($"unknown key '{line.Split(' ')[0]}'", r.Error);
    }

    [Fact]
    public void The_icon_of_the_company_folder_is_the_default_icon_of_a_package()
    {
        string Icon(string config) => Config.Normal(ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(config, "repo", []), null, ["PackageIconPath", "Version"])["PackageIconPath"]);
        Assert.EndsWith("/company/package.icon.png", Icon(Generated("c")));
        var none = TestKit.Config(scratch, "none", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", none).Code);
        Assert.Equal("", Icon(none));
    }

    [Fact]
    public void Packing_writes_nothing_into_the_repository()
    {
        var c = Generated("c");
        TestKit.Company(c, ("before-sdk.props", "<Project>\n  <PropertyGroup>\n    <NWB_ScaffoldPackageFiles>True</NWB_ScaffoldPackageFiles>\n    <PackageChangesFileEnabled>true</PackageChangesFileEnabled>\n  </PropertyGroup>\n</Project>\n"));
        Directory.CreateDirectory(Dir(c, ".msbuild/.local"));
        File.WriteAllText(Dir(c, "global.json"), "{}\n");
        TestKit.Git(Path.GetDirectoryName(c)!, "init", "-q");
        TestKit.Git(Path.GetDirectoryName(c)!, "add", "-A");
        var p = TestKit.DaSdk("pack", c, "1.2.3", "--out", scratch.Dir("out"));
        Assert.True(p.Code == 0, p.All);
        Assert.Equal("", TestKit.Git(Path.GetDirectoryName(c)!, "ls-files", "-o"));
        Assert.Equal("", TestKit.Git(Path.GetDirectoryName(c)!, "diff", "--name-only"));
    }

    [Fact]
    public void A_version_a_company_file_gives_is_the_SDKs()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("after-sdk.targets", "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Acme.Lib\" Version=\"1.0.0\" />\n  </ItemGroup>\n</Project>\n"));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var repo = ConsumerWinsTests.Repo(c, "repo", [("ManagePackageVersionsCentrally", "true")]);
        File.WriteAllText(Path.Combine(repo, "Directory.Packages.props"), "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Acme.Lib\" Version=\"2.0.0\" />\n  </ItemGroup>\n</Project>\n");
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_CheckImplicitPackageDuplicates", "-getItem:PackageVersion");
        Assert.Contains("\"Version\": \"2.0.0\"", r.Output);
        Assert.DoesNotContain("\"Version\": \"1.0.0\"", r.Output);
        Assert.Matches(@"warning NWBDUP001: .*after-sdk\.targets", ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_CheckImplicitPackageDuplicates").Output);
    }
}
