using System.Diagnostics;
using System.Text.Json.Nodes;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The findings of regenerating a real company copy with the tool (H1..H5) and the private namespace rule.</summary>
public sealed class Round3Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string Rp = TestKit.Kit.RetiredPropertyPrefix;
    static string CharRef(string name) => "&#" + (int)name[0] + ";" + name[1..];

    [Fact]
    public void H1_a_copy_names_its_maintenance_command_and_its_tool_manifest_and_its_scan_stays_clean()
    {
        var c = TestKit.Sample(scratch, "c", "# check: the generator of .config/dotnet-tools.json, generate sdk.conf --check");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var repo = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(repo, ".config"));
        File.WriteAllText(Path.Combine(repo, ".config", "dotnet-tools.json"),
            $"{{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {{\n    \"{TestKit.Kit.ToolPackage.ToLowerInvariant()}\": {{\n      \"version\": \"11.0.0\",\n      \"commands\": [\"da-sdk-gen\"]\n    }}\n  }}\n}}\n");
        File.WriteAllText(Path.Combine(repo, "README.md"), "Regenerate with `dotnet tool run \"$(sh gen/ci/tool-command.sh)\" generate sdk.conf`.\n");
        File.Delete(Path.Combine(TestKit.Gen(c), "THIRD-PARTY-NOTICES.txt"));
        var scan = TestKit.Dasdk("scan", repo, "--strict");
        Assert.True(scan.Code == 0, scan.All);
        File.AppendAllText(Path.Combine(repo, ".config", "dotnet-tools.json"), $"// {TestKit.Kit.OwnConfig.Prefix}\n");
        Assert.Equal(1, TestKit.Dasdk("scan", repo, "--strict").Code);
        File.WriteAllText(Path.Combine(repo, ".config", "dotnet-tools.json"), "{}\n");
        File.WriteAllText(Path.Combine(repo, "README.md"), $"Regenerate with `{Kit.ToolCommand} generate sdk.conf`.\n");
        Assert.Equal(1, TestKit.Dasdk("scan", repo, "--strict").Code);
    }

    [Fact]
    public void H2a_a_retired_prefix_is_written_with_a_character_reference_in_the_configuration()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, $"retired-prefix {CharRef(Rp)}"]);
        Assert.DoesNotContain(Rp, File.ReadAllText(c));
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains($"Include=\"{CharRef(Rp)}Branch\" Now=\"NWB_Branch\"", TestKit.Read(c, "Northwind.Build.Core/Core.targets"));
        Assert.Equal(0, TestKit.Dasdk("scan", Path.GetDirectoryName(c)!).Code);
    }

    [Fact]
    public void H2b_each_group_of_retired_names_reports_with_the_code_the_configuration_gives()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "help-url https://northwind.example/codes.md", $"retired-prefix {CharRef(Rp)} NWBREN001",
            "retired NW_OldSwitch NWB_DeferredVersion NWBREN002", "retired NW_Gone - NWBREN002", "retired NW_Kept NWB_Branch"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.Contains($"<_NWB_RetiredNameSet_NWBREN001 Include=\"{CharRef(Rp)}Branch\"", core);
        Assert.Contains("<_NWB_RetiredNameSet_NWBREN002 Include=\"&#78;W_OldSwitch\" Now=\"NWB_DeferredVersion\"", core);
        Assert.Contains("<_NWB_RetiredNameSet_NWBREN002 Include=\"&#78;W_Gone\" Now=\"nothing: it was removed\"", core);
        Assert.Contains("<_NWB_RetiredNameSet Include=\"&#78;W_Kept\" Now=\"NWB_Branch\"", core);
        Assert.Contains("<Error Condition=\"'@(_NWB_RetiredNameSet_NWBREN001)'!=''\" Code=\"NWBREN001\" HelpLink=\"$(NWB_CodesHelpBaseUrl)#nwbren001\"", core);
        Assert.Contains("<Error Condition=\"'@(_NWB_RetiredNameSet_NWBREN002)'!=''\" Code=\"NWBREN002\"", core);
        Assert.Contains("@(_NWB_RetiredNameSet_NWBREN002-&gt;'%(Identity) (now %(Now))', ', ')", core);
        Assert.Contains("Code=\"NWBCORE005\"", core);
        var bad = TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "retired NW_X NWB_Branch OTHER001"]);
        Assert.Contains("code OTHER001: NWB<FAMILY><nnn>", TestKit.Dasdk("generate", bad).Error);
    }

    [Fact]
    public void H2c_a_name_a_CI_exports_is_refused_only_when_its_value_is_not_the_environments()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, $"retired-prefix {CharRef(Rp)}", $"retired-env-exempt {CharRef(Rp)}BuildDateTimeUtc"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        var spelled = CharRef(Rp) + "BuildDateTimeUtc";
        Assert.Contains($"Include=\"{spelled}\" Now=\"NWB_BuildDateTimeUtc\" Condition=\"'$({spelled})'!='' and '$({spelled})'!='$([System.Environment]::GetEnvironmentVariable(&quot;{spelled}&quot;))'\"", core);
        Assert.Contains($"Include=\"{CharRef(Rp)}Branch\" Now=\"NWB_Branch\" Condition=\"'$({CharRef(Rp)}Branch)'!=''\"", core);
    }

    [Fact]
    public void H3_a_guard_of_the_companys_that_refuses_a_removed_name_is_no_use_of_it()
    {
        var c = TestKit.Sample(scratch, "c", "custom targets-before company/guards.targets");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "guards.targets"), """
<Project>
  <Target Name="ContosoGuards" BeforeTargets="Build">
    <ItemGroup>
      <ContosoRefused Include="CTSDK_BeforeInitProps" Condition="'$(CTSDK_BeforeInitProps)'!=''" />
      <ContosoRefused Include="CTSDK_AfterInitTargets" Condition="'$(CTSDK_AfterInitTargets)'!=''" />
    </ItemGroup>
  </Target>
</Project>

""");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        File.AppendAllLines(c, ["feature Core.InitHooks out"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("property removed  CTSDK_BeforeInitProps (feature Core.InitHooks)", r.Output);
        Assert.DoesNotContain("DECIDE", r.Output);
    }

    static JsonNode Evaluate(string gen, string tfm, params string[] properties)
    {
        var dir = Path.Combine(Path.GetDirectoryName(gen)!, "eval-" + tfm + "-" + properties.Length);
        Directory.CreateDirectory(dir);
        var sdk = TestKit.Sdk(Path.Combine(Path.GetDirectoryName(gen)!, "sdk.conf")).Replace('\\', '/');
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"),
            $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>{tfm}</TargetFramework>\n    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>\n  </PropertyGroup>\n</Project>\n");
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in new[] { "msbuild", "Probe.csproj", "-nologo", "-getItem:PackageVersion" }.Concat(properties.Select(p => "-p:" + p))) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var json = p.StandardOutput.ReadToEnd();
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, json + err);
        return JsonNode.Parse(json)!;
    }

    static string? VersionOf(JsonNode items, string id) =>
        items["Items"]!["PackageVersion"]!.AsArray().FirstOrDefault(i => i!["Identity"]!.GetValue<string>() == id)?["Version"]?.GetValue<string>();

    [Fact]
    public void H4_one_version_for_every_target_keeps_the_net10_line_for_the_packages_without_an_11_release()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module Microsoft on"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var one = Evaluate(TestKit.Gen(c), "net11.0", "NWB_MicrosoftPackagesVersion=11.0.1");
        Assert.Equal("11.0.1", VersionOf(one, "Microsoft.AspNetCore.Authentication.JwtBearer"));
        Assert.Equal("10.0.16", VersionOf(one, "Microsoft.AspNetCore.ConcurrencyLimiter"));
        Assert.Equal("10.0.16", VersionOf(one, "Microsoft.Extensions.ApiDescription.Client"));
        var perTarget = Evaluate(TestKit.Gen(c), "net11.0");
        Assert.Equal("10.0.16", VersionOf(perTarget, "Microsoft.AspNetCore.ConcurrencyLimiter"));
        Assert.Equal("11.0.1", VersionOf(perTarget, "Microsoft.Extensions.Caching.Memory"));
    }

    [Fact]
    public void H5_the_configuration_moves_ids_between_the_microsoft_lists()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module Microsoft on",
            "microsoft framework Microsoft.Extensions.Validation Microsoft.EntityFrameworkCore.Tasks",
            "microsoft runtime System.Drawing.Common Microsoft.Net.Http.Headers", "microsoft runtime Contoso.Not.In.The.Module"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var ms = TestKit.Read(c, "Northwind.Build.Microsoft/Microsoft.targets");
        Assert.Contains("Include=\"Microsoft.Extensions.Validation\" Version=\"$(_NWB_MicrosoftPackagesVersion)\"", ms);
        Assert.Contains("Include=\"Microsoft.EntityFrameworkCore.Tasks\" Version=\"$(_NWB_MicrosoftPackagesVersion)\"", ms);
        Assert.Contains("Include=\"System.Drawing.Common\" Version=\"$(_NWB_MicrosoftRuntimePackagesVersion)\"", ms);
        Assert.Contains("Include=\"Contoso.Not.In.The.Module\" Version=\"$(_NWB_MicrosoftRuntimePackagesVersion)\"", ms);
        Assert.Equal(211, System.Text.RegularExpressions.Regex.Matches(ms, "<PackageVersion Include=").Count);
        var net8 = Evaluate(TestKit.Gen(c), "net8.0");
        Assert.Equal("8.0.34", VersionOf(net8, "Microsoft.Extensions.Validation"));
        Assert.Equal("10.0.16", VersionOf(net8, "System.Drawing.Common"));
    }

    [Fact]
    public void H5_the_configuration_replaces_the_microsoft_lists()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module Microsoft on", "microsoft-lists replace",
            "microsoft framework Microsoft.AspNetCore.OpenApi", "microsoft runtime Microsoft.Extensions.Http"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var ms = TestKit.Read(c, "Northwind.Build.Microsoft/Microsoft.targets");
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(ms, "<PackageVersion Include=").Count);
        var out_ = TestKit.Config(scratch, "out", [.. TestKit.Minimal, "module Microsoft out", "microsoft runtime Microsoft.Extensions.Http"]);
        Assert.Contains("the Microsoft module is out", TestKit.Dasdk("generate", out_).Error);
    }

    [Fact]
    public void A_custom_file_defines_private_names_in_the_reserved_namespace_but_never_the_SDKs_own()
    {
        var c = TestKit.Sample(scratch, "c", "custom-private Co_", "custom targets-before company/guards.targets");
        var guards = Path.Combine(Path.GetDirectoryName(c)!, "company", "guards.targets");
        File.WriteAllText(guards, "<Project>\n  <PropertyGroup>\n    <_CTSDK_Co_Refused>x</_CTSDK_Co_Refused>\n  </PropertyGroup>\n  <ItemGroup>\n    <_CTSDK_Co_Name Include=\"a\" />\n  </ItemGroup>\n</Project>\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        File.WriteAllText(guards, "<Project>\n  <PropertyGroup>\n    <_CTSDK_Co_Refused>x</_CTSDK_Co_Refused>\n    <_CTSDK_Ph_buildNumber>1</_CTSDK_Ph_buildNumber>\n  </PropertyGroup>\n</Project>\n");
        var bad = TestKit.Dasdk("generate", c);
        Assert.Equal(1, bad.Code);
        Assert.Contains("company/guards.targets:4: sets _CTSDK_Ph_buildNumber, a private property of the SDK", bad.Error);
        var clash = TestKit.Sample(scratch, "clash", "custom-private Ph_");
        Assert.Contains("custom-private Ph_: the SDK has a private name of its own there", TestKit.Dasdk("generate", clash).Error);
    }
}
