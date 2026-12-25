using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// da-sdk-gen verify: restores a packed SDK the way a consumer receives it (a local feed, a package folder of its own,
/// global.json) into scratch projects, and checks it against the configuration: package type, id and version, the
/// files of gen/ and the company files byte for byte, the module defaults, families and Microsoft lists, the
/// retired-name, old-part and old-folder guards with their codes, the custom files at their hooks in order (with
/// custom-hooks, every file the hook files reach) and their names, and the configuration's own checks
/// (verify &lt;file&gt;.sh|.ps1, run with the package and the scratch consumer). The scratch builds see no CI variable.
/// Exit 0 all passed, 1 a check failed.
/// </summary>
internal static class Verify
{
    /// <summary>The property prefixes a scratch consumer's environment loses: the copy's and the kit's own.</summary>
    static string[] cleanPrefixes = [];

    /// <summary>The copy's property for the user-secrets root: a scratch consumer never reads or writes the developer's own.</summary>
    static string secretsProperty = "";

    public static int Run(string? package, string? configPath, string? version, string? kitRoot, TextWriter output, TextWriter error)
    {
        if (package == null || configPath == null) throw new ConfigException("da-sdk-gen verify: name the package and --config (see da-sdk-gen --help)");
        if (!File.Exists(package)) throw new ConfigException($"da-sdk-gen verify: no package '{package}'");
        var config = Config.Load(configPath);
        var kit = Kit.Load(kitRoot);
        var selection = Selection.Of(kit, config);
        var genDir = config.GeneratedPath;
        if (!File.Exists(Path.Combine(genDir, "Sdk.props"))) throw new ConfigException($"{Config.Normal(genDir)}: no generated copy; run da-sdk-gen generate {configPath} first");
        cleanPrefixes = [config.PropertyPrefix, kit.OwnConfig.PropertyPrefix, kit.RetiredPropertyPrefix];
        secretsProperty = Generator.CopyName(config, "LocalSecretsBaseDirectory");

        var failed = 0;
        void Check(bool ok, string what, string? detail = null)
        {
            output.WriteLine((ok ? "ok:   " : "FAIL: ") + what + (ok || detail == null ? "" : "\n      " + detail.Trim().Replace("\n", "\n      ")));
            if (!ok) failed++;
        }

        var scratch = Path.Combine(Path.GetTempPath(), "da-sdk-gen-verify-" + Guid.NewGuid().ToString("N")[..12]);
        var view = Layout.View(config, genDir);
        var gen = Path.Combine(view, "Sdk");
        try
        {
            var unpacked = Path.Combine(scratch, "unpacked");
            ZipFile.ExtractToDirectory(package, unpacked);
            var nuspec = Directory.EnumerateFiles(unpacked, "*.nuspec").Select(File.ReadAllText).FirstOrDefault() ?? "";
            var id = Regex.Match(nuspec, "<id>([^<]+)</id>").Groups[1].Value;
            var pkgVersion = Regex.Match(nuspec, "<version>([^<]+)</version>").Groups[1].Value;
            Check(id == config.PackageId, $"package id {id}", $"the configuration's package is {config.PackageId}");
            Check(nuspec.Contains("<packageType name=\"MSBuildSdk\"", StringComparison.Ordinal), "package type MSBuildSdk");
            Check(version == null || version.TrimStart('v') == pkgVersion, $"version {pkgVersion}", $"expected {version}");
            var sdk = Path.Combine(unpacked, "Sdk");
            var diff = Directory.EnumerateFiles(gen, "*", SearchOption.AllDirectories).Select(f => Config.Normal(Path.GetRelativePath(gen, f)))
                .Concat(Directory.Exists(sdk) ? Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Select(f => Config.Normal(Path.GetRelativePath(sdk, f))) : [])
                .Distinct().Order(StringComparer.Ordinal)
                .Where(r => !File.Exists(Path.Combine(gen, r)) || !File.Exists(Path.Combine(sdk, r)) || !File.ReadAllBytes(Path.Combine(gen, r)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(sdk, r)))).ToList();
            Check(diff.Count == 0, $"the package's Sdk/ is {config.GeneratedFolder}/ of the configuration and the company's files, byte for byte", "differs: " + string.Join(", ", diff.Take(10)));
            var companyProblems = new List<string>();
            try { CustomFiles.Check(config, Generator.InventoryOf(sdk, config), CustomFiles.SdkPrivate(Directory.EnumerateFiles(sdk, "*.*", SearchOption.AllDirectories).Where(f => !Config.Normal(f).Contains("/custom/", StringComparison.Ordinal) && (f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))), config.PropertyPrefix)); }
            catch (ConfigException e) { companyProblems.Add(e.Message); }
            Check(companyProblems.Count == 0, "the company's files add to the SDK without redefining its targets or private names", string.Join("\n", companyProblems));
            foreach (var m in kit.Modules)
                Check(selection.Has(m.Name) == Directory.Exists(Path.Combine(sdk, "msbuild", $"{config.Prefix}.{m.Name}")),
                    $"module {m.Name} {(selection.Has(m.Name) ? "in" : "out")}");

            var feed = Path.Combine(scratch, "feed");
            Directory.CreateDirectory(feed);
            File.Copy(package, Path.Combine(feed, Path.GetFileName(package)));
            var consumer = Consumer(scratch, "consumer", feed, id, pkgVersion);
            var pp = config.PropertyPrefix;
            var switched = selection.Kept.Where(m => selection.Modules[m.Name] != "required").ToList();
            var mods = Evaluate(consumer, scratch, switched.Select(m => $"_{pp}Module_{m.Name}").ToArray(), []);
            Check(mods.Code == 0, "a consumer restores the SDK from a feed into a package folder of its own", mods.Output);
            if (mods.Code == 0)
                foreach (var m in switched)
                {
                    var want = selection.Modules[m.Name] == "on" ? "true" : "false";
                    var got = mods.Json?["Properties"]?[$"_{pp}Module_{m.Name}"]?.ToString() ?? "";
                    Check(got == want, $"module {m.Name} defaults to {want}", $"got '{got}'");
                }

            if (config.Families.Count > 0 || config.MicrosoftLists.Count > 0)
            {
                var items = Evaluate(consumer, scratch, [], ["PackageVersion"],
                    [.. config.Families.Where(f => f.DefaultVersion == null).Select(f => $"-p:{f.VersionProperty}=1.0.0"), "-p:ManagePackageVersionsCentrally=true"]);
                var versions = (items.Json?["Items"]?["PackageVersion"] as JsonArray ?? []).Select(n => ((string)n!["Identity"]!, (string?)n!["VersionProperty"] ?? "")).ToList();
                foreach (var f in config.Families)
                    foreach (var pid in config.FamilyPackages[f.Name])
                        Check(versions.Contains((pid, f.VersionProperty)), $"family {f.Name}: {pid} pinned by {f.VersionProperty}");
                foreach (var (list, pid) in config.MicrosoftLists)
                    Check(versions.Any(v => v.Item1 == pid), $"microsoft {list}: {pid} has a central version");
            }

            var byCode = new Dictionary<string, string>();
            foreach (var (old, _, item, code, _) in Generator.RetiredNames(config, Generator.InventoryOf(sdk, config)))
                if (!item) byCode.TryAdd(code ?? config.CodePrefix + "CORE005", old);
            foreach (var (code, old) in byCode)
            {
                var r = Build(consumer, $"-t:{config.TargetName($"_{pp}ValidateRetiredNames")}", $"-p:{old}=x");
                Check(r.Code != 0 && r.Output.Contains($"error {code}", StringComparison.Ordinal), $"retired {old} fails with {code}", r.Output);
            }
            var oldPart = Regex.Match(File.ReadAllText(Path.Combine(sdk, "msbuild", $"{config.Prefix}.Core", "Core.targets")), $@"<_{Regex.Escape(pp)}OldPartSwitch Include=""([^""]+)""");
            if (oldPart.Success)
            {
                var r = Build(consumer, $"-t:{config.TargetName($"_{pp}ValidateModuleSwitches")}", $"-p:{oldPart.Groups[1].Value}=true");
                Check(r.Code != 0 && r.Output.Contains($"error {config.CodePrefix}CORE007", StringComparison.Ordinal), $"old part switch {oldPart.Groups[1].Value} fails with {config.CodePrefix}CORE007", r.Output);
            }
            if (selection.FeaturesIn.Contains("Core.LegacyLocalFolders") && selection.Has("Locals"))
            {
                var legacy = Consumer(scratch, "legacy", feed, id, pkgVersion);
                Directory.CreateDirectory(Path.Combine(legacy, ".toolkit", ".local"));
                var r = Build(legacy, $"-t:{config.TargetName($"_{pp}ValidateLocalFilesFolder")}");
                Check(r.Code != 0 && r.Output.Contains($"error {config.CodePrefix}CORE003", StringComparison.Ordinal), $"the old local-file folder fails with {config.CodePrefix}CORE003", r.Output);
            }
            foreach (var (old, _, code, _, _) in config.RetiredFolders)
            {
                var repo = Consumer(scratch, "folder-" + Guid.NewGuid().ToString("N")[..6], feed, id, pkgVersion);
                Directory.CreateDirectory(Path.Combine(repo, old));
                var want = code ?? config.CodePrefix + "CORE006";
                var r = Build(repo, $"-t:{config.TargetName($"_{pp}ValidateRetiredFolders")}");
                Check(r.Code != 0 && r.Output.Contains($"error {want}", StringComparison.Ordinal), $"the retired folder {old}/ fails with {want}", r.Output);
            }
            foreach (var (old, _, code, _, text) in config.OldLocalFolders)
            {
                var repo = Consumer(scratch, "old-" + Guid.NewGuid().ToString("N")[..6], feed, id, pkgVersion);
                Directory.CreateDirectory(Path.Combine(repo, old));
                var want = code ?? config.CodePrefix + "CORE006";
                var r = Build(repo, $"-t:{config.TargetName($"_{pp}ValidateRetiredFolders")}");
                Check(r.Code != 0 && r.Output.Contains($"error {want}", StringComparison.Ordinal) && (text != null || r.Output.Contains($"git mv {old} {config.LocalFolder}", StringComparison.Ordinal)),
                    $"the old repository folder {old}/ fails with {want} and the move command", r.Output);
            }
            if (selection.FeaturesIn.Contains("Core.LocalFolderReadme"))
            {
                var repo = Consumer(scratch, "readme", feed, id, pkgVersion);
                Directory.CreateDirectory(Path.Combine(repo, config.LocalFolder));
                var r = Build(repo, $"-t:{config.TargetName($"_{pp}WriteLocalFolderReadme")}", $"-p:{pp}IsDevEnv=True");
                var readme = Path.Combine(repo, config.LocalFolder, "README.md");
                Check(r.Code == 0 && File.Exists(readme) && (config.DocsUrl.Length == 0 || File.ReadAllText(readme).Contains(config.DocsUrl, StringComparison.Ordinal)),
                    $"{config.LocalFolder}/README.md is written, with the docs link", r.Output);
            }
            var always = new HashSet<string>(StringComparer.Ordinal);
            var reached = CustomFiles.Files(config, [], always);
            if (reached.Count > 0)
            {
                var pre = Path.Combine(scratch, "preprocessed.xml");
                var r = Build(consumer, $"-preprocess:{pre}");
                var text = File.Exists(pre) ? File.ReadAllText(pre).Replace('\\', '/') : "";
                var at = (config.CustomHooks == null
                        ? config.Custom.OrderBy(c => Array.IndexOf(Config.Hooks, c.Hook)).ThenBy(c => c.Line).Select(c => Config.Normal(c.Path))
                        : reached.Where(always.Contains))
                    .Select(p => (Path: p, Index: text.IndexOf("/custom/" + p, StringComparison.OrdinalIgnoreCase))).ToList();
                Check(r.Code == 0 && at.All(x => x.Index >= 0), "every custom file is imported", r.Output + string.Concat(at.Where(x => x.Index < 0).Select(x => "\nnot imported: " + x.Path)));
                if (config.CustomHooks == null)
                    Check(at.Zip(at.Skip(1)).All(p => p.First.Index < p.Second.Index), "the custom files are imported at their hooks in order");
            }
            foreach (var script in config.VerifyChecks)
            {
                var full = config.FullPath(script);
                var r = script.EndsWith(".ps1", StringComparison.Ordinal)
                    ? Exec("pwsh", consumer, null, "-NoProfile", "-File", full, Path.GetFullPath(package), consumer)
                    : Exec("sh", consumer, null, full, Path.GetFullPath(package), consumer);
                Check(r.Code == 0, $"company check {script}", r.Output);
            }
        }
        finally
        {
            try { Directory.Delete(scratch, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { Directory.Delete(view, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        output.WriteLine(failed == 0 ? "da-sdk-gen verify: every check passed" : $"da-sdk-gen verify: {failed} check(s) failed");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>A consumer repository: a nuget.config with the feed only, global.json pinning the SDK, one project.</summary>
    static string Consumer(string scratch, string name, string feed, string id, string version)
    {
        var dir = Path.Combine(scratch, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "nuget.config"), $"""
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="sdk" value="{feed}" />
  </packageSources>
  <packageSourceMapping><clear /></packageSourceMapping>
  <disabledPackageSources><clear /></disabledPackageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>

""");
        File.WriteAllText(Path.Combine(dir, "global.json"), "{\n  \"msbuild-sdks\": { \"" + id + "\": \"" + version + "\" }\n}\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <Import Project=\"Sdk.props\" Sdk=\"{id}\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"Sdk.targets\" Sdk=\"{id}\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        return dir;
    }

    static (int Code, string Output, JsonNode? Json) Evaluate(string dir, string scratch, string[] properties, string[] items, params string[] extra)
    {
        var args = new List<string> { "Probe.csproj" };
        args.AddRange(properties.Select(p => "-getProperty:" + p));
        args.AddRange(items.Select(i => "-getItem:" + i));
        if (properties.Length + items.Length <= 1) args.Add("-getProperty:MSBuildProjectName");
        args.AddRange(extra);
        var r = Build(dir, [.. args.Skip(1)]);
        JsonNode? json = null;
        var start = r.Output.IndexOf('{');
        if (r.Code == 0 && start >= 0)
            try { json = JsonNode.Parse(r.Output[start..]); } catch (System.Text.Json.JsonException) { }
        return (r.Code, r.Output, json);
    }

    static (int Code, string Output) Build(string dir, params string[] args) =>
        Exec("dotnet", dir, Path.Combine(Path.GetDirectoryName(dir)!, "packages"), ["msbuild", "Probe.csproj", "-nologo", "-tl:off", .. args]);

    static (int Code, string Output) Exec(string file, string dir, string? packages, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
        foreach (var a in args) psi.ArgumentList.Add(a);
        CiEnvironment.Clean(psi, cleanPrefixes);
        psi.Environment[secretsProperty] = Path.Combine(Path.GetDirectoryName(dir)!, "user-secrets") + Path.DirectorySeparatorChar;
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["NUGET_PACKAGES"] = packages ?? Path.Combine(Path.GetDirectoryName(dir)!, "packages");
        try
        {
            using var p = Process.Start(psi)!;
            var stderr = p.StandardError.ReadToEndAsync();
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o + stderr.Result);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return (127, $"{file}: {e.Message}");
        }
    }
}
