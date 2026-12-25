using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The guard findings of the third company regeneration (K1..K3) and the rename side effect.</summary>
public sealed class Round4Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string Rp = TestKit.Kit.RetiredPropertyPrefix;
    static string CharRef(string name) => "&#" + (int)name[0] + ";" + name[1..];
    static int Count(string text, string what) => System.Text.RegularExpressions.Regex.Matches(text, System.Text.RegularExpressions.Regex.Escape(what)).Count;

    /// <summary>Runs the guard target of a copy on a probe project, with properties; the build's output.</summary>
    static (int Code, string Output) Guard(string config, params string[] properties)
    {
        var gen = TestKit.Gen(config);
        var dir = Path.Combine(Path.GetDirectoryName(gen)!, "guard-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        var sdk = TestKit.Sdk(config).Replace('\\', '/');
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in new[] { "msbuild", "Probe.csproj", "-nologo", "-tl:off", "-t:_NWB_ValidateRetiredNames" }.Concat(properties.Select(p => "-p:" + p))) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o);
    }

    [Fact]
    public void K1_a_retired_line_takes_its_name_out_of_the_prefix_group()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, $"retired-prefix {CharRef(Rp)}", $"retired {CharRef(Rp)}Branch NWB_Branch NWBREN001"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.Equal(1, Count(core, $"Include=\"{CharRef(Rp)}Branch\""));
        Assert.Contains($"<_NWB_RetiredNameSet_NWBREN001 Include=\"{CharRef(Rp)}Branch\"", core);
        Assert.Contains($"<_NWB_RetiredNameSet Include=\"{CharRef(Rp)}BuildNumber\"", core);
    }

    [Fact]
    public void K3_a_retired_prefix_a_character_away_from_a_known_one_warns_and_the_right_one_fires()
    {
        var wrong = TestKit.Config(scratch, "wrong", [.. TestKit.Minimal, "retired-prefix &#77;Kit_"]);
        var w = TestKit.Dasdk("generate", wrong);
        Assert.Equal(0, w.Code);
        Assert.Contains($"WARNING: retired-prefix MKit_ is not {Rp}, but close to it", w.Error);
        var right = TestKit.Config(scratch, "right", [.. TestKit.Minimal, $"retired-prefix M&#{(int)Rp[1]};Kit_"]);
        var r = TestKit.Dasdk("generate", right);
        Assert.Equal(0, r.Code);
        Assert.DoesNotContain("WARNING", r.Error);
        var (code, output) = Guard(right, $"{Rp}Branch=main");
        Assert.NotEqual(0, code);
        Assert.Contains($"{Rp}Branch (now NWB_Branch)", output);
    }

    [Fact]
    public void A_rename_refuses_the_kit_spelling_only_when_the_configuration_says_so()
    {
        var plain = TestKit.Config(scratch, "plain", [.. TestKit.Minimal, "rename MicrosoftPackagesVersion NWB_MsVersion", "module Microsoft on"]);
        Assert.Equal(0, TestKit.Dasdk("generate", plain).Code);
        Assert.DoesNotContain("ValidateRetiredNames", TestKit.Read(plain, "Northwind.Build.Core/Core.targets"));
        var refused = TestKit.Config(scratch, "refused", [.. TestKit.Minimal, "rename MicrosoftPackagesVersion NWB_MsVersion refuse", "module Microsoft on", "retired NW_X NWB_Branch"]);
        Assert.Equal(0, TestKit.Dasdk("generate", refused).Code);
        Assert.Contains("Include=\"&#78;WB_MicrosoftPackagesVersion\" Now=\"NWB_MsVersion\"", TestKit.Read(refused, "Northwind.Build.Core/Core.targets"));
        var both = TestKit.Config(scratch, "both", [.. TestKit.Minimal, "rename MicrosoftPackagesVersion NWB_MsVersion", "module Microsoft on", "retired NW_X NWB_Branch"]);
        Assert.Equal(0, TestKit.Dasdk("generate", both).Code);
        Assert.DoesNotContain("NWB_MicrosoftPackagesVersion\" Now", TestKit.Read(both, "Northwind.Build.Core/Core.targets"));
    }
}
