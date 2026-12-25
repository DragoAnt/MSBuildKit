namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The defects a real company copy found (G1..G4), the custom-file rule and the CI vendor rule.</summary>
public sealed class DefectTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    [Fact]
    public void G1_startup_targets_stay_whatever_the_order_of_a_targets_attributes()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.StartsWith("<Project InitialTargets=\"CreateLocalCompileFiles;CreateLocalSecretsTemplate;CreateLocalSecrets;CTSDK_CopySecretsToProject\">",
            TestKit.Read(c, "Contoso.Build.Locals/Locals.targets"));
        var m = TestKit.Config(scratch, "m", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", m).Code);
        Assert.StartsWith("<Project InitialTargets=\"CreateMTPTestConfigJson;CreateXUnitRunnerJson\">",
            TestKit.Read(m, "Northwind.Build.Testing/Testing.targets"));
        Assert.StartsWith("<Project>", TestKit.Read(c, "Contoso.Build.Testing/Testing.targets"));
        Assert.Matches("<Target Condition=\"[^\"]*LocalCompileFile[^\"]*\" Name=\"CreateLocalCompileFiles\">", TestKit.Read(c, "Contoso.Build.Locals/Locals.targets"));
    }

    [Fact]
    public void G1_a_target_left_out_with_its_feature_leaves_the_startup_list()
    {
        var c = TestKit.Sample(scratch, "c", "feature Locals.Compile out");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var locals = TestKit.Read(c, "Contoso.Build.Locals/Locals.targets");
        Assert.StartsWith("<Project InitialTargets=\"CreateLocalSecretsTemplate;CreateLocalSecrets;CTSDK_CopySecretsToProject\">", locals);
    }

    [Fact]
    public void G2_without_retired_lines_a_copy_has_no_guard_and_spells_no_retired_prefix()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.DoesNotContain("ValidateRetiredNames", core);
        Assert.DoesNotContain("ValidateModuleSwitches", core);
        Assert.DoesNotContain("NWBCORE005", core);
        var all = string.Concat(TestKit.Files(TestKit.Gen(c)).Where(f => !f.EndsWith(".png")).Select(f => File.ReadAllText(Path.Combine(TestKit.Gen(c), f))));
        Assert.DoesNotContain(TestKit.Kit.RetiredPropertyPrefix, all, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void G2_the_guard_names_what_the_configuration_retires_spelled_with_a_character_reference()
    {
        var retired = TestKit.Kit.RetiredPropertyPrefix;
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, $"retired-prefix {retired}", "retired NW_OldSwitch NWB_DeferredVersion"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        var spelled = "&#" + (int)retired[0] + ";" + retired[1..];
        Assert.Contains($"<_NWB_RetiredNameSet Include=\"{spelled}Branch\" Now=\"NWB_Branch\" Condition=\"'$({spelled}Branch)'!=''\"", core);
        Assert.Contains($"Include=\"{spelled}RestrictPackageReference\" Now=\"NWB_RestrictPackageReference\" Condition=\"'@({spelled}RestrictPackageReference)'!=''\"", core);
        Assert.Contains("Include=\"&#78;W_OldSwitch\" Now=\"NWB_DeferredVersion\"", core);
        Assert.DoesNotContain(retired, core);
    }

    [Fact]
    public void G2_a_company_keeps_an_old_part_switch_as_its_own_switch()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module EF on", "rename Module_EF NWB_Part_EF", "old-part-switches all"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.DoesNotContain("Include=\"NWB_Part_EF\"", core);
        Assert.Contains("Include=\"NWB_Part_Packaging\" Now=\"NWB_Module_Packaging\"", core);
        Assert.Contains("<NWB_Part_EF Condition=\"'$(NWB_Part_EF)'==''\">true</NWB_Part_EF>", TestKit.Read(c, "Sdk.props"));
        var d = TestKit.Config(scratch, "d", [.. TestKit.Minimal, "old-part-switches Vcs_GitLab"]);
        Assert.Equal(0, TestKit.Dasdk("generate", d).Code);
        var only = TestKit.Read(d, "Northwind.Build.Core/Core.targets");
        Assert.Contains("Include=\"NWB_Part_Vcs_GitLab\" Now=\"NWB_Module_GitLab\"", only);
        Assert.DoesNotContain("NWB_Part_Packaging", only);
    }

    [Fact]
    public void G3_a_copy_gets_none_of_the_kits_owner_defaults()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        var all = string.Concat(TestKit.Files(gen).Where(f => !f.EndsWith(".png")).Select(f => File.ReadAllText(Path.Combine(gen, f))));
        Assert.DoesNotContain("PackageLicenseExpression", all);
        // IsPackable, TreatWarningsAsErrors and the ReleaseTag strategy are the kit's or the configuration's own defaults, not the owner's.
        Assert.Contains("<IsPackable Condition=\"'$(IsPackable)'==''\">false</IsPackable>", TestKit.Read(c, "Sdk.props"));
        Assert.DoesNotContain("<IsPackable Condition=\"'$(IsPackable)'==''\">True</IsPackable>", all);
        Assert.DoesNotContain("Use NSubstitute for test doubles.", all);
        Assert.DoesNotContain("CS1591;xUnit1051", all);
        Assert.DoesNotContain("<TreatWarningsAsErrors Condition=\"'$(TreatWarningsAsErrors)'==''\">True", all);
        var d = TestKit.Config(scratch, "d", [.. TestKit.Minimal, "license Apache-2.0"]);
        Assert.Equal(0, TestKit.Dasdk("generate", d).Code);
        Assert.Contains("<PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>", TestKit.Read(d, "Northwind.Build.Sdk.csproj"));
        Assert.Contains(">Apache-2.0</PackageLicenseExpression>", TestKit.Read(d, "Sdk.props"));
    }

    [Fact]
    public void G4_messages_name_the_SDK_and_no_help_link_is_written_without_a_help_url()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var f in TestKit.Files(gen).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var text = File.ReadAllText(Path.Combine(gen, f));
            Assert.DoesNotContain("HelpLink=", text);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"(Text|Message)=""([^""]*)"""))
                Assert.DoesNotContain("the kit", m.Groups[2].Value, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Every_file_of_the_company_folder_is_listed()
    {
        var c = TestKit.Sample(scratch, "c");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "forgotten.props"), "<Project />");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("company/forgotten.props: a file of the company folder the configuration does not list", r.Error);
    }

    [Fact]
    public void A_custom_file_may_not_redefine_a_target_or_set_a_private_property()
    {
        var c = TestKit.Sample(scratch, "c");
        var file = Path.Combine(Path.GetDirectoryName(c)!, "company", "packaging.targets");
        File.WriteAllText(file, "<Project>\n  <PropertyGroup>\n    <_CTSDK_Ph_buildNumber>1</_CTSDK_Ph_buildNumber>\n  </PropertyGroup>\n  <Target Condition=\"true\" Name=\"CheckPrereleasePackages\" />\n  <Target Name=\"RenderVersionFromTemplate\" />\n</Project>\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("company/packaging.targets:3: sets _CTSDK_Ph_buildNumber, a private property of the SDK", r.Error);
        Assert.Contains("company/packaging.targets:6: redefines the SDK's target RenderVersionFromTemplate", r.Error);
        Assert.DoesNotContain("CheckPrereleasePackages", r.Error);
    }

    [Fact]
    public void A_gitlab_copy_holds_nothing_of_github_and_the_reverse()
    {
        var gl = TestKit.Config(scratch, "gl", TestKit.Minimal);
        var gh = TestKit.Config(scratch, "gh", [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ")), "ci github"]);
        Assert.Equal(0, TestKit.Dasdk("generate", gl).Code);
        Assert.Equal(0, TestKit.Dasdk("generate", gh).Code);
        foreach (var (config, other) in new[] { (gl, "github"), (gh, "gitlab") })
        {
            var gen = TestKit.Gen(config);
            foreach (var f in TestKit.Files(gen).Where(f => !f.EndsWith(".png") && f != "THIRD-PARTY-NOTICES.txt"))
            {
                Assert.DoesNotContain(other, f, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(other, File.ReadAllText(Path.Combine(gen, f)), StringComparison.OrdinalIgnoreCase);
            }
        }
        Assert.DoesNotContain("CI_PIPELINE_ID", TestKit.Read(gh, "Northwind.Build.Core/Core.props"));
        Assert.DoesNotContain("GITHUB_", TestKit.Read(gl, "Northwind.Build.Core/Core.props"));
    }

    [Fact]
    public void Deferred_build_is_a_feature_of_the_gitlab_module()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.Contains("<_NWB_Ph_branchSlug></_NWB_Ph_branchSlug>", TestKit.Read(c, "Northwind.Build.Core/Core.props"));
        var d = TestKit.Config(scratch, "d", [.. TestKit.Minimal, "feature GitLab.DeferredBuild out"]);
        Assert.Equal(0, TestKit.Dasdk("generate", d).Code);
        Assert.DoesNotContain("<_NWB_Ph_branchSlug></_NWB_Ph_branchSlug>", TestKit.Read(d, "Northwind.Build.Core/Core.props"));
    }
}
