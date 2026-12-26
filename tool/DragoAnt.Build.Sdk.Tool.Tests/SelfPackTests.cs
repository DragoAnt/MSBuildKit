using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The SDK packs itself with its own rules: one layout in the repository and in the package, and no company value twice.</summary>
public sealed class SelfPackTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly byte[] Png = File.ReadAllBytes(Path.Combine(TestKit.Root, "tests", "fixtures", "Generate", "icon.png"));

    static readonly string[] Copy = [.. TestKit.Minimal, "readme README.md"];

    static readonly string Values = TestKit.Values(("ManufacturerName", "Northwind"), ("FullManufacturerName", "Northwind Traders"), ("Copyright", "(c) Northwind"), ("PackageLicenseExpression", "MIT"), ("NWB_GitLabHost", "git.northwind.example"));

    static readonly Dictionary<string, string> Ci = new()
    {
        ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_PROJECT_URL"] = "https://git.northwind.example/build/sdk",
        ["CI_COMMIT_REF_NAME"] = "feature/ab-1", ["CI_COMMIT_SHA"] = "0123456789012345678901234567890123456789",
    };

    string Generated(string name, params string[] extra)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, [.. Copy, .. extra]), ("init.props", Values), ("nested/data.txt", "data\n"));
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
        var c = Generated("c", "module EF on");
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
    public void The_package_project_is_a_consumer_of_the_SDK_beside_it()
    {
        var c = Generated("c");
        Assert.Equal(["$(MSBuildThisFileDirectory)Sdk.props"], TestKit.Imports(Path.Combine(TestKit.Gen(c), "Directory.Build.props")));
        Assert.Equal(["$(MSBuildThisFileDirectory)Sdk.targets"], TestKit.Imports(Path.Combine(TestKit.Gen(c), "Directory.Build.targets")));
        var csproj = TestKit.Read(c, "Northwind.Build.Sdk.csproj");
        Assert.DoesNotMatch("<(PackageId|Version|Authors|Company|Copyright|PackageLicenseExpression|PackageIcon|RepositoryUrl|RepositoryType|PackageProjectUrl)>", csproj);
    }

    /// <summary>What the SDK's modules give the package is there too when the copy leaves them out.</summary>
    [Theory]
    [InlineData]
    [InlineData("module Packaging off")]
    [InlineData("module CiMetadata off")]
    [InlineData("module Packaging off", "module CiMetadata off")]
    [InlineData("feature Packaging.Icon off", "feature Packaging.Readme off", "feature CiMetadata.Branch off", "feature CiMetadata.Commit off")]
    public void A_copy_without_a_module_packs_the_same_metadata(params string[] without)
    {
        var c = Generated("c", without);
        var into = Dir(c, "packed");
        var p = ConsumerWinsTests.Run(TestKit.Gen(c), Ci, "pack", "Northwind.Build.Sdk.csproj", "-nologo", "-p:Version=1.2.3", "-o", into);
        Assert.True(p.Code == 0, p.Output);
        var entries = Entries(Path.Combine(into, "Northwind.Build.Sdk.1.2.3.nupkg"));
        var nuspec = System.Text.Encoding.UTF8.GetString(entries["Northwind.Build.Sdk.nuspec"]);
        foreach (var line in new[] { "<version>1.2.3</version>", "<authors>Northwind</authors>", "<license type=\"expression\">MIT</license>", "<readme>README.md</readme>",
                     "<copyright>(c) Northwind</copyright>", "<description>MSBuild SDK with the build defaults of the repositories that import it.</description>", "<tags>msbuild sdk</tags>",
                     "<packageType name=\"MSBuildSdk\" />", "<repository type=\"git\" url=\"https://git.northwind.example/build/sdk\" branch=\"feature/ab-1\" commit=\"0123456789012345678901234567890123456789\" />" })
            Assert.Contains(line, nuspec);
        Assert.DoesNotContain("<dependencies>", nuspec);
        Assert.Equal(Png, entries[Regex.Match(nuspec, "<icon>(.+)</icon>").Groups[1].Value]);
        Assert.Equal("# The company's readme\n", System.Text.Encoding.UTF8.GetString(entries["README.md"]));
    }

    [Fact]
    public void A_company_value_is_written_once_and_never_by_the_generator()
    {
        (string Name, string Value)[] values = [("ManufacturerName", "Nwnd"), ("FullManufacturerName", "Traders of the North"), ("PackageLicenseExpression", "Zlib"), ("NWB_GitLabHost", "git.nwnd.example"),
            ("PackageProjectUrl", "https://nwnd.example/packages"), ("NWB_IsStableBranchRegex", "^trunk$"), ("NWB_VersionStrategy", "SemVer4"),
            ("Description", "What the package is."), ("PackageTags", "of-the-package")];
        var c = TestKit.Company(TestKit.Config(scratch, "c", [.. TestKit.Minimal, "docs-url https://sdk.nwnd.example"]), ("init.props", TestKit.Values(values)));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var generated = string.Concat(TestKit.Files(TestKit.Gen(c)).Where(f => !f.StartsWith("docs/", StringComparison.Ordinal)).Select(f => TestKit.Read(c, f)));
        var all = File.ReadAllText(c) + File.ReadAllText(Dir(c, "company/init.props")) + generated;
        // The strategy names are the version engine's own.
        foreach (var (name, value) in values.Where(v => v.Name != "NWB_VersionStrategy")) Assert.Equal((name, 0, 1), (name, generated.Split(value).Length - 1, all.Split(value).Length - 1));
        // The address of the docs is a key: the EF scripts print it, and they read no property; the folder README is a finished text.
        var scripts = TestKit.Files(TestKit.Gen(c)).Where(f => f.EndsWith(".ps1", StringComparison.Ordinal) || f.EndsWith("folder-readme.md", StringComparison.Ordinal) || f.StartsWith("docs/", StringComparison.Ordinal)).ToList();
        Assert.Equal(1, string.Concat(TestKit.Files(TestKit.Gen(c)).Except(scripts).Select(f => TestKit.Read(c, f))).Split("https://sdk.nwnd.example").Length - 1);

        var nuspec = System.Text.Encoding.UTF8.GetString(Entries(Pack(c))["Northwind.Build.Sdk.nuspec"]);
        foreach (var line in new[] { "<authors>Nwnd</authors>", "Traders of the North</copyright>", "<license type=\"expression\">Zlib</license>", "<description>What the package is.</description>", "<tags>of-the-package msbuild sdk</tags>" })
            Assert.Contains(line, nuspec);
    }

    [Theory]
    [InlineData("manufacturer Northwind")]
    [InlineData("full-manufacturer Northwind")]
    [InlineData("copyright (c) Northwind")]
    [InlineData("license MIT")]
    [InlineData("ci-host git.northwind.example")]
    [InlineData("build-number id")]
    [InlineData("deferred-version version-prefix")]
    [InlineData("version-strategy SemVer")]
    [InlineData("stable-branches ^main$")]
    [InlineData("packable true")]
    [InlineData("warnings-as-errors true")]
    [InlineData("owner-defaults none")]
    [InlineData("package-description Ours")]
    [InlineData("package-tags ours")]
    public void A_value_MSBuild_reads_is_no_key(string line) => A_key_the_company_folder_replaces_is_unknown(line);

    [Theory]
    [InlineData("icon company/package.icon.png")]
    [InlineData("package-props company/init.props")]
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
        TestKit.Company(c, ("init.props", "<Project>\n  <PropertyGroup>\n    <NWB_ScaffoldPackageFiles>True</NWB_ScaffoldPackageFiles>\n    <PackageChangesFileEnabled>true</PackageChangesFileEnabled>\n  </PropertyGroup>\n</Project>\n"));
        Directory.CreateDirectory(Dir(c, ".msbuild/.local"));
        File.WriteAllText(Dir(c, "global.json"), "{}\n");
        TestKit.Git(Path.GetDirectoryName(c)!, "init", "-q");
        TestKit.Git(Path.GetDirectoryName(c)!, "add", "-A");
        var p = TestKit.DaSdk("pack", c, "1.2.3", "--out", scratch.Dir("out"));
        Assert.True(p.Code == 0, p.All);
        Assert.Equal("", TestKit.Git(Path.GetDirectoryName(c)!, "ls-files", "-o"));
        Assert.Equal("", TestKit.Git(Path.GetDirectoryName(c)!, "diff", "--name-only"));
    }

    /// <summary>What a company sets for its repositories is no trouble for the one package that is no library.</summary>
    [Theory]
    [InlineData]
    [InlineData("feature Core.TfmRoutine off", "module Packaging off")]
    public void A_company_default_does_not_disturb_the_package(params string[] without)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", [.. TestKit.Minimal, .. without]), ("init.props", TestKit.Values(("ManufacturerName", "Northwind"),
            ("RestorePackagesWithLockFile", "true"), ("IncludeSymbols", "true"), ("IncludeSource", "true"), ("SymbolPackageFormat", "snupkg"), ("UseArtifactsOutput", "true"), ("TargetFrameworks", "net8.0;net10.0"),
            ("EnablePackageValidation", "true"), ("PackageValidationBaselineVersion", "1.0.0"), ("GenerateDocumentationFile", "true"), ("DocumentationFile", "docs.xml"),
            ("TreatWarningsAsErrors", "true"), ("MSBuildTreatWarningsAsErrors", "true"), ("GeneratePackageOnBuild", "true"), ("IsPackable", "false"), ("ManagePackageVersionsCentrally", "true"))));
        var g = TestKit.DaSdk("generate", c);
        Assert.True(g.Code == 0, g.All);
        var before = TestKit.Files(Path.GetDirectoryName(c)!).ToList();
        var packed = Path.GetRelativePath(Path.GetDirectoryName(c)!, Pack(c)).Replace('\\', '/');
        Assert.Equal([packed], TestKit.Files(Path.GetDirectoryName(c)!).Except(before));
        Assert.Equal(0, TestKit.DaSdk("generate", c, "--check").Code);
    }

    [Fact]
    public void A_version_a_company_file_gives_is_the_SDKs()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.targets", "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Acme.Lib\" Version=\"1.0.0\" />\n  </ItemGroup>\n</Project>\n"));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var repo = ConsumerWinsTests.Repo(c, "repo", [("ManagePackageVersionsCentrally", "true")]);
        File.WriteAllText(Path.Combine(repo, "Directory.Packages.props"), "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Acme.Lib\" Version=\"2.0.0\" />\n  </ItemGroup>\n</Project>\n");
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_CheckImplicitPackageDuplicates", "-getItem:PackageVersion");
        Assert.Contains("\"Version\": \"2.0.0\"", r.Output);
        Assert.DoesNotContain("\"Version\": \"1.0.0\"", r.Output);
        Assert.Matches(@"warning NWBDUP001: .*init\.targets", ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:NWB_CheckImplicitPackageDuplicates").Output);
    }
}
