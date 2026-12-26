namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>A repository whose projects and version file lie below its root, and projects that reference each other.</summary>
public sealed class SourceTreeTests : IDisposable
{
    const string Settings = "<TargetFramework>net10.0</TargetFramework><NWB_VersionStrategy>SemVer</NWB_VersionStrategy><NWB_PrereleasePackagePrefix>Acme.</NWB_PrereleasePackagePrefix>";

    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Repo(params (string File, string Text)[] files)
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var sdk = TestKit.Sdk(c).Replace('\\', '/');
        var dir = scratch.Dir("repo");
        (string File, string Text)[] all =
        [
            ("global.json", "{}\n"), ("Directory.Build.targets", $"<Project><Import Project=\"{sdk}/Sdk.targets\" /></Project>"),
            ("Directory.Build.props", $"<Project><PropertyGroup>{Settings}</PropertyGroup><Import Project=\"{sdk}/Sdk.props\" /></Project>"), .. files,
        ];
        foreach (var (file, text) in all)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, file))!);
            File.WriteAllText(Path.Combine(dir, file), text);
        }
        return dir;
    }

    static string Version(string prefix) => $"<Project><PropertyGroup><VersionPrefix>{prefix}</VersionPrefix></PropertyGroup></Project>";

    static string Project(string references = "") => $"<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>{references}</ItemGroup></Project>";

    [Theory]
    [InlineData("1.7.3", "src/Directory.Version.props")]
    [InlineData("2.0.0", "src/Directory.Version.props", "Directory.Version.props")]
    public void The_version_file_may_lie_below_the_root(string expected, params string[] files)
    {
        var dir = Repo([("src/A/A.csproj", Project()), .. files.Select(f => (f, Version(f.StartsWith("src/", StringComparison.Ordinal) ? "1.7.3" : "2.0.0")))]);
        Assert.Equal(expected, ConsumerWinsTests.Evaluate(dir, null, ["NWB_DeclaredVersionPrefix"], "src/A/A.csproj")["NWB_DeclaredVersionPrefix"]);
    }

    [Fact]
    public void A_project_brought_by_another_is_no_prerelease_package()
    {
        var dir = Repo(("Acme.A/Acme.A.csproj", Project()), ("Acme.B/Acme.B.csproj", Project("<ProjectReference Include=\"../Acme.A/Acme.A.csproj\" />")),
            ("Acme.C/Acme.C.csproj", Project("<ProjectReference Include=\"../Acme.B/Acme.B.csproj\" />")), ("Directory.Version.props", Version("1.0.0-ci")));
        var r = ConsumerWinsTests.Run(dir, null, "build", "Acme.C/Acme.C.csproj", "-nologo", "-p:NWB_IsStableBranch=true", "-p:Version=1.0.0-ci.7");
        Assert.True(r.Code == 0, r.Output);
        Assert.DoesNotContain("NWBPRE001", r.Output);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void A_pinned_package_without_a_dll_that_another_package_brings_is_a_prerelease_package(string pinning, bool reported)
    {
        var dir = Repo(("App/App.csproj", Project("<PackageReference Include=\"Acme.Lib\" />")), ("Directory.Packages.props",
            $"<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally><CentralPackageTransitivePinningEnabled>{pinning}</CentralPackageTransitivePinningEnabled></PropertyGroup>"
            + "<ItemGroup><PackageVersion Include=\"Acme.Lib\" Version=\"1.0.0\" /><PackageVersion Include=\"Acme.Tool\" Version=\"2.0.0-rc.1\" /></ItemGroup></Project>"));
        var feed = Directory.CreateDirectory(Path.Combine(dir, "feed")).FullName;
        Pack(feed, "Acme.Lib", "1.0.0", "<dependency id=\"Acme.Tool\" version=\"1.0.0\" />");
        Pack(feed, "Acme.Tool", "1.0.0");
        Pack(feed, "Acme.Tool", "2.0.0-rc.1");
        var r = ConsumerWinsTests.Run(dir, null, "build", "App/App.csproj", "-nologo", "-p:NWB_IsStableBranch=true", "-p:RestoreSources=" + feed, "-p:RestorePackagesPath=" + Path.Combine(dir, "packages"));
        Assert.True(r.Code == 0, r.Output);
        Assert.Equal(reported, r.Output.Contains("warning NWBPRE001") && r.Output.Contains("Acme.Tool 2.0.0-rc.1"));
    }

    static void Pack(string feed, string id, string version, string dependency = "")
    {
        using var zip = System.IO.Compression.ZipFile.Open(Path.Combine(feed, $"{id}.{version}.nupkg"), System.IO.Compression.ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry(id + ".nuspec").Open());
        writer.Write($"<package><metadata><id>{id}</id><version>{version}</version><authors>a</authors><description>d</description><dependencies>{dependency}</dependencies></metadata></package>");
    }
}
