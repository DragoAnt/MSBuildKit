using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

public sealed class GenerateTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    [Fact]
    public void Sample_is_written_the_same_twice_and_says_it_is_the_first_generation()
    {
        var a = TestKit.Sample(scratch, "a");
        var b = TestKit.Sample(scratch, "b");
        var ra = TestKit.Dasdk("generate", a);
        var rb = TestKit.Dasdk("generate", b);
        Assert.True(ra.Code == 0, ra.All);
        Assert.Equal(0, rb.Code);
        Assert.Contains("its first generation", ra.Output);
        var fa = TestKit.Files(TestKit.Gen(a)).ToList();
        Assert.Equal(fa, TestKit.Files(TestKit.Gen(b)));
        foreach (var f in fa) Assert.Equal(File.ReadAllBytes(Path.Combine(TestKit.Gen(a), f)), File.ReadAllBytes(Path.Combine(TestKit.Gen(b), f)));
        Assert.Contains("Contoso.Build.Sdk.csproj", fa);
        Assert.Contains("Contoso.Build.Core/Core.props", fa);
    }

    [Fact]
    public void The_kit_inside_the_tool_generates_without_a_checkout()
    {
        var c = TestKit.Sample(scratch, "c");
        var o = new StringWriter();
        var e = new StringWriter();
        Assert.True(Program.Run(["generate", c], o, e) == 0, o + e.ToString());
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "kitroot", "kit", "kit.modules")));
        Assert.Contains("Contoso.Build.Core/Core.props", TestKit.Files(TestKit.Gen(c)));
    }

    [Fact]
    public void A_copy_holds_no_marker_and_no_name_of_the_kit()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var f in TestKit.Files(gen).Where(f => !f.EndsWith(".png")))
            Assert.DoesNotMatch(@"__(P|C|c|N|MANUFACTURER|FULL_MANUFACTURER|LICENSE|HELP_URL)__|<!--#|<!-- generator:", File.ReadAllText(Path.Combine(gen, f)));
        var scan = TestKit.Dasdk("scan", gen);
        Assert.True(scan.Code == 0, scan.All);
    }

    [Fact]
    public void The_scan_reports_a_name_in_content_and_in_a_file_name_and_the_notice_only_when_strict()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        Assert.Equal(1, TestKit.Dasdk("scan", gen, "--strict").Code);
        Assert.Equal(File.ReadAllText(Path.Combine(TestKit.Root, "LICENSE")), File.ReadAllText(Path.Combine(gen, "THIRD-PARTY-NOTICES.txt")));
        File.Delete(Path.Combine(gen, "THIRD-PARTY-NOTICES.txt"));
        var kitName = TestKit.Kit.OwnConfig.Prefix;
        File.AppendAllText(Path.Combine(gen, "Sdk.props"), $"<!-- {kitName} -->\n");
        File.WriteAllText(Path.Combine(gen, TestKit.Kit.OwnConfig.CodePrefix.ToLowerInvariant() + ".txt"), "x");
        File.AppendAllText(Path.Combine(gen, "README.md"), TestKit.Kit.RetiredPropertyPrefix + "Branch\n");
        var scan = TestKit.Dasdk("scan", gen);
        Assert.Equal(1, scan.Code);
        Assert.Contains("Sdk.props:", scan.Output);
        Assert.Contains(": the file name", scan.Output);
        Assert.Contains("README.md:", scan.Output);
    }

    [Fact]
    public void Icon_replaces_the_package_icon_and_a_resource_is_packed_under_custom_from_where_the_company_keeps_them()
    {
        var c = TestKit.Sample(scratch, "c", "icon company/icon.png", "resource company/extra/data.json");
        var dir = Path.GetDirectoryName(c)!;
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        File.WriteAllBytes(Path.Combine(dir, "company", "icon.png"), png);
        Directory.CreateDirectory(Path.Combine(dir, "company", "extra"));
        File.WriteAllText(Path.Combine(dir, "company", "extra", "data.json"), "{}");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.False(Directory.Exists(Path.Combine(TestKit.Gen(c), "res")));
        Assert.DoesNotContain(TestKit.Files(TestKit.Gen(c)), f => f.EndsWith(".png") || f.EndsWith("data.json"));
        var csproj = TestKit.Read(c, "Contoso.Build.Sdk.csproj");
        Assert.Contains("<None Include=\"../company/icon.png\" Pack=\"true\" PackagePath=\"Sdk/res/\" />", csproj);
        Assert.Contains("<None Include=\"../company/extra/data.json\" Pack=\"true\" PackagePath=\"Sdk/custom/company/extra/\" />", csproj);
        Assert.Contains("<PackageIcon>Sdk/res/icon.png</PackageIcon>", csproj);
        Assert.Contains("$(MSBuildThisFileDirectory)res/icon.png", TestKit.Read(c, "Sdk.props"));
        var sdk = TestKit.Sdk(c);
        Assert.Equal(png, File.ReadAllBytes(Path.Combine(sdk, "res", "icon.png")));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(sdk, "custom", "company", "extra", "data.json")));
    }

    [Fact]
    public void A_module_and_features_left_out_leave_no_file_property_or_target()
    {
        var c = TestKit.Sample(scratch, "c", "module CiMetadata out", "feature Locals.Secrets out");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var files = TestKit.Files(gen).ToList();
        Assert.DoesNotContain(files, f => f.Contains("Contoso.Build.CiMetadata"));
        var all = string.Concat(files.Where(f => !f.EndsWith(".png")).Select(f => File.ReadAllText(Path.Combine(gen, f))));
        Assert.DoesNotContain("CTSDK_Module_CiMetadata", all);
        Assert.DoesNotContain("CheckPrereleasePackages", all);
        Assert.DoesNotContain("CTSDK_PrereleasePackagePrefix", all);
        Assert.DoesNotContain("CreateLocalSecrets", all);
        Assert.DoesNotContain("CTSDK_ScaffoldTestConfig", all);
        var modules = TestKit.Read(c, "modules.txt");
        Assert.DoesNotContain("CiMetadata", modules);
        Assert.Contains("feature Locals.Compile", modules);
        Assert.DoesNotContain("feature Locals.Secrets", modules);
    }

    [Theory]
    [InlineData("Core.TfmRoutine")]
    [InlineData("Core.GlobalUsings")]
    [InlineData("Core.InitHooks")]
    [InlineData("GitLab.DeferredBuild")]
    [InlineData("CiMetadata.Branch")]
    [InlineData("Packaging.Readme")]
    [InlineData("Testing.Assertions")]
    [InlineData("Roslyn.GeneratedFiles")]
    public void Each_feature_can_be_left_out_alone(string feature)
    {
        var c = TestKit.Sample(scratch, "c", $"feature {feature} out");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains(feature, TestKit.Read(c, "GENERATED.json"));
    }

    [Fact]
    public void Sdk_props_and_targets_list_every_import_in_the_order_kit_modules_and_the_configuration_give()
    {
        var c = TestKit.Sample(scratch, "c", "custom props-before company/b.props", "custom targets-before company/t1.targets",
            "custom targets-before company/t0.targets", "module CiMetadata out");
        var dir = Path.GetDirectoryName(c)!;
        foreach (var f in new[] { "b.props", "t1.targets", "t0.targets" }) File.WriteAllText(Path.Combine(dir, "company", f), "<Project />\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var config = Config.Load(c);
        var selection = Selection.Of(TestKit.Kit, config);
        string Custom(string hook) => string.Join("|", config.Custom.Where(x => x.Hook == hook).Select(x => "$(MSBuildThisFileDirectory)custom/" + x.Path));
        string Modules(string ext, Func<ModuleInfo, bool> imports) =>
            string.Join("|", selection.Kept.Where(imports).Select(m => $"$(MSBuildThisFileDirectory)msbuild/Contoso.Build.{m.Name}/{m.Name}.{ext}"));
        var props = string.Join("|", new[] { Custom("props-before"), "$(CTSDK_BeforeInitProps)", Modules("props", m => m.ImportsProps), "$(CTSDK_AfterInitProps)", Custom("props-after") }.Where(s => s.Length > 0));
        var targets = string.Join("|", new[] { Custom("targets-before"), "$(CTSDK_BeforeInitTargets)", Modules("targets", m => m.ImportsTargets),
            "$(CTSDK_SlnFileDirectory)Directory.Packages.Metadata.targets", "$(CTSDK_AfterInitTargets)", Custom("targets-after") }.Where(s => s.Length > 0));
        Assert.Equal(props, string.Join("|", TestKit.Imports(Path.Combine(TestKit.Gen(c), "Sdk.props"))));
        Assert.Equal(targets, string.Join("|", TestKit.Imports(Path.Combine(TestKit.Gen(c), "Sdk.targets"))));
        Assert.Contains("custom/company/t1.targets\" />\n  <Import Project=\"$(MSBuildThisFileDirectory)custom/company/t0.targets", TestKit.Read(c, "Sdk.targets"));
        Assert.DoesNotContain(TestKit.Files(TestKit.Gen(c)), f => f.Contains("init.company") || f.EndsWith("init.props") || f.EndsWith("init.targets"));
    }

    [Theory]
    [InlineData("colour red", "unknown key 'colour'")]
    [InlineData("module Core out", "the SDK cannot work without it")]
    [InlineData("module GitHub on", "choose the CI vendor with 'ci'")]
    [InlineData("feature Core.NoSuch out", "feature Core.NoSuch: no such feature")]
    [InlineData("family Empty CTSDK_EmptyVersion", "family Empty: no family-packages line")]
    [InlineData("rename NoSuchProperty CTSDK_X", "rename NoSuchProperty: the copy has no property CTSDK_NoSuchProperty")]
    [InlineData("custom props-before company/missing.props", "custom company/missing.props: no such file")]
    [InlineData("resource ../outside.txt", "a path inside the configuration's folder")]
    [InlineData("package-id Contoso.Build.Sdk", "'package-id' is gone")]
    [InlineData("old-part-switches NoSuchPart", "old-part-switches NoSuchPart: no such part")]
    public void A_configuration_error_is_refused_with_its_reason(string line, string reason)
    {
        var c = TestKit.Sample(scratch, "c", line);
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains(reason, r.Error);
        Assert.False(Directory.Exists(TestKit.Gen(c)));
    }

    [Fact]
    public void A_copy_needs_prefixes_of_its_own()
    {
        var own = TestKit.Kit.OwnConfig;
        var c = TestKit.Config(scratch, "c", "prefix Northwind.Build", "manufacturer Northwind", $"property-prefix {own.PropertyPrefix}", "code-prefix NWB", "ci gitlab");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("must not contain the kit's names", r.Error);
        var d = TestKit.Config(scratch, "d", "prefix Northwind.Build", "manufacturer Northwind", $"property-prefix X{own.PropertyPrefix}", "code-prefix NWB", "ci gitlab");
        Assert.Equal(1, TestKit.Dasdk("generate", d).Code);
    }

    [Fact]
    public void Properties_and_targets_take_the_property_prefix_codes_and_help_anchors_the_code_prefix()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var core = TestKit.Read(c, "Contoso.Build.Core/Core.targets");
        Assert.Contains("Code=\"CTSDKVER006\" HelpLink=\"$(CTSDK_CodesHelpBaseUrl)#ctsdkver006\"", core);
        Assert.Contains("<Target Name=\"_CTSDK_ValidateLocalFilesFolder\"", core);
        Assert.Contains("<CTSDK_CodesHelpBaseUrl Condition=\"'$(CTSDK_CodesHelpBaseUrl)'==''\">https://contoso.example/build/codes.html</CTSDK_CodesHelpBaseUrl>",
            TestKit.Read(c, "Contoso.Build.Core/Core.props"));
    }

    [Fact]
    public void Every_MSBuild_condition_of_the_kit_survives_the_template_engine()
    {
        var c = TestKit.Config(scratch, "c", "prefix Fabrikam.Kit", "manufacturer X", "property-prefix PX_", "code-prefix PX", "ci github gitlab",
            "help-url https://example.test/codes.md", "retired-prefix Old_", "old-part-switches all", "module Roslyn on", "module EF on", "module Microsoft on", "module Families on");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var src in Directory.EnumerateFiles(Path.Combine(TestKit.Root, "kit", "msbuild"), "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var rel = Config.Normal(Path.GetRelativePath(Path.Combine(TestKit.Root, "kit"), src)).Replace("__N__", "Fabrikam.Kit");
            var text = Regex.Replace(File.ReadAllText(src), @"<!--#if \((?!Feature_|Module_|!)[^)]*\) -->(?:(?!<!--#).)*?(?:<!--#else -->(?<b>(?:(?!<!--#).)*?))?<!--#endif -->", "${b}", RegexOptions.Singleline);
            text = Regex.Replace(text, @"<!--#else -->.*?<!--#endif -->", "", RegexOptions.Singleline);
            var want = Regex.Matches(text, @"Condition=""[^""]*""").Count;
            var got = Regex.Matches(File.ReadAllText(Path.Combine(gen, rel["msbuild/".Length..])), @"Condition=""[^""]*""").Count;
            if (rel.EndsWith("Core.targets")) Assert.True(got >= want, rel);
            else if (!rel.EndsWith("Families.targets")) Assert.True(want == got, $"{rel}: {want} conditions in the kit, {got} in the copy");
        }
    }

    [Fact]
    public void The_custom_files_are_imported_at_their_hooks()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var props = TestKit.Read(c, "Sdk.props");
        var targets = TestKit.Read(c, "Sdk.targets");
        Assert.Contains("<Import Project=\"$(MSBuildThisFileDirectory)custom/company/defaults.props\" />", props);
        Assert.True(props.IndexOf("custom/company/defaults.props") < props.IndexOf("Contoso.Build.Core/Core.props"));
        Assert.True(targets.IndexOf("custom/company/packaging.targets") > targets.IndexOf("Directory.Packages.Metadata.targets"));
        Assert.False(Directory.Exists(Path.Combine(TestKit.Gen(c), "custom")));
        Assert.Contains("<None Include=\"../company/defaults.props\" Pack=\"true\" PackagePath=\"Sdk/custom/company/\" />", TestKit.Read(c, "Contoso.Build.Sdk.csproj"));
        Assert.Equal(File.ReadAllText(Path.Combine(TestKit.Root, "samples/CompanyCopy/company/defaults.props")), File.ReadAllText(Path.Combine(TestKit.Sdk(c), "custom", "company", "defaults.props")));
    }
}
