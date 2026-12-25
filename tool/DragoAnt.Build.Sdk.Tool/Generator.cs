using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A name the generator cannot rename mechanically, or kit text left in the output (exit 2).</summary>
internal sealed class CannotException(string message) : Exception(message);

internal sealed record GenerateOptions(string Config, string? Kit, bool Check, bool Force);

/// <summary>
/// da-sdk generate: a copy of the kit's SDK package project in &lt;config folder&gt;/gen (generated-folder), from the kit's template and one
/// configuration. Exit: 0 written or unchanged, 1 a configuration error or (--check) gen/ differs, 2 a name it cannot
/// rename, 3 gen/ holds what a run would lose (nothing written).
/// </summary>
internal static class Generator
{
    public static int Run(GenerateOptions o, TextWriter output, TextWriter error)
    {
        try
        {
            return Generate(o, output, error);
        }
        catch (ConfigException e)
        {
            error.WriteLine(Indent("da-sdk generate: ", e.Message));
            return 1;
        }
        catch (CannotException e)
        {
            error.WriteLine(Indent("da-sdk generate: cannot generate: ", e.Message));
            return 2;
        }
    }

    static string Indent(string head, string message) => head + message.Replace("\n", "\n  ");

    static int Generate(GenerateOptions o, TextWriter output, TextWriter error)
    {
        var kit = Kit.Load(o.Kit);
        var config = Config.Load(o.Config);
        var selection = Selection.Of(kit, config);
        var own = kit.IsOwn(config);
        if (!own) CheckOwnNames(kit, config);

        var folder = config.GeneratedFolder;
        var stage = Path.Combine(Path.GetTempPath(), "da-sdk-gen-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sdk = Path.Combine(stage, "Sdk");
            TemplateRunner.Instantiate(kit, config, selection, sdk);
            Layout.NormalizeLineEnds(sdk);
            var replaced = OwnChecks.Apply(kit, config, sdk);
            Checks.Fill(kit.Checks, kit, config, selection, sdk);
            Write(kit, config, selection, stage);
            Layout.Flatten(stage);
            Layout.NormalizeLineEnds(stage);
            GeneratedFolder.Mark(config, stage);
            CheckOutput(kit, config, selection, stage, own);

            var locked = LockFile.Read(config.File);
            if (File.Exists(config.GeneratedPath)) throw new ConfigException($"{config.GeneratedPath} is a file; the copy needs a folder of that name");
            var now = LockFile.Hashes(config.GeneratedPath);
            var fresh = new LockFile(kit.ToolStamp, LockFile.Hashes(stage));
            if (GeneratedFolder.Refusal(config, locked, now, fresh.Files, o.Force && !o.Check) is { } refusal)
            {
                error.WriteLine("da-sdk generate: nothing was written: " + refusal);
                return 3;
            }
            var changes = fresh.Files.Where(f => now.GetValueOrDefault(f.Key) != f.Value).Select(f => (Kind: now.ContainsKey(f.Key) ? "changed" : "added", Path: f.Key))
                .Concat(now.Keys.Where(f => !fresh.Files.ContainsKey(f)).Select(f => (Kind: "removed", Path: f))).ToList();
            var lockText = fresh.Text(config.File);
            var lockName = Path.GetFileName(LockFile.PathOf(config.File));
            var stale = locked?.Text(config.File) != lockText;
            if (!o.Check) foreach (var line in replaced) output.WriteLine(line);
            foreach (var (kind, path) in changes) output.WriteLine($"  {kind,-8} {folder}/{path}");
            if (o.Check && (changes.Count > 0 || stale))
            {
                output.WriteLine($"da-sdk generate: --check: {(changes.Count > 0 ? $"{folder}/ is not what {Path.GetFileName(config.File)} and this tool generate" : $"{lockName} is {(locked == null ? "missing" : $"of tool {locked.Tool}, not of this one, {kit.ToolStamp}")}")}; run da-sdk generate {o.Config}");
                return 1;
            }
            if (!o.Check)
            {
                try { GeneratedFolder.Write(stage, config.GeneratedPath, changes); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new ConfigException($"{folder}/ is written in part: {e.Message} Close what holds the file open, then generate again");
                }
                File.WriteAllText(LockFile.PathOf(config.File), lockText);
            }
            output.WriteLine(changes.Count == 0 ? $"da-sdk generate: no change in {folder}/" : $"da-sdk generate: wrote {folder}/ ({fresh.Files.Count} files, {changes.Count} changed)");
            return 0;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    /// <summary>A copy carries no name of the kit: its prefixes and names are its own.</summary>
    static void CheckOwnNames(Kit kit, Config config)
    {
        var errors = new List<string>();
        var names = kit.OwnNames();
        bool Holds(string value) => names.Any(n => value.Contains(n, StringComparison.OrdinalIgnoreCase));
        if (Holds(config.PropertyPrefix)) errors.Add($"property-prefix {config.PropertyPrefix} must not contain the kit's names ({string.Join(", ", names)})");
        if (Holds(config.CodePrefix)) errors.Add($"code-prefix {config.CodePrefix} must not contain the kit's names ({string.Join(", ", names)})");
        foreach (var v in new[] { config.Prefix, config.Manufacturer, config.FullManufacturer, config.HelpUrl, config.GeneratedFolder })
            if (Holds(v)) errors.Add($"'{v}' must not contain the kit's names");
        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));
    }

    /// <summary>A kit property name (without the prefix) under the copy's names, renames applied.</summary>
    internal static string CopyName(Config config, string bare) =>
        config.Renames.FirstOrDefault(r => r.Name == bare) is { NewName: { } n } ? n : config.PropertyPrefix + bare;

    static void Write(Kit kit, Config config, Selection selection, string stage)
    {
        var sdk = Path.Combine(stage, "Sdk");
        var msbuild = Path.Combine(sdk, "msbuild");
        var pp = config.PropertyPrefix;

        // The flat import lists: the modules a copy keeps, in kit.modules order. The company's hook files stand in the template.
        string Imports(string ext, Func<ModuleInfo, bool> imports) => string.Concat(selection.Kept.Where(imports).Select(m =>
        {
            var path = $"$(MSBuildThisFileDirectory)msbuild/{config.Prefix}.{m.Name}/{m.Name}.{ext}";
            return m.Kind == "required"
                ? $"  <Import Project=\"{path}\" />\n"
                : $"  <Import Project=\"{path}\" Condition=\"'$(_{pp}Module_{m.Name})'=='true'\" />\n";
        }));
        var switchable = selection.Kept.Where(m => m.Kind != "required").ToList();
        var switches = string.Concat(switchable.Select(m =>
            $"    <{pp}Module_{m.Name} Condition=\"'$({pp}Module_{m.Name})'==''\">{(selection.Modules[m.Name] == "on" ? "true" : "false")}</{pp}Module_{m.Name}>\n"))
            + (switchable.Count > 0 ? "\n" : "")
            + string.Concat(switchable.Select(m => $"    <_{pp}Module_{m.Name}>$({pp}Module_{m.Name})</_{pp}Module_{m.Name}>\n"));

        Placeholders(Path.Combine(sdk, "Sdk.props"), new()
        {
            ["configured-defaults"] = ConfiguredDefaults(config),
            ["module-switches"] = switches,
            ["module-props"] = Imports("props", m => m.ImportsProps),
        });
        Placeholders(Path.Combine(sdk, "Sdk.targets"), new()
        {
            ["module-targets"] = Imports("targets", m => m.ImportsTargets),
        });


        var files = MsBuildFilePaths(sdk);
        foreach (var file in files) Rewrite(file, t => RenameWhole(t, config.Renames.Select(r => (pp + r.Name, r.NewName))));
        foreach (var r in config.Renames)
        {
            var copyName = pp + r.Name;
            if (!files.Any(f => Regex.IsMatch(File.ReadAllText(f), $@"(?<![A-Za-z0-9_]){Regex.Escape(r.NewName)}(?![A-Za-z0-9_])")))
                throw new ConfigException($"rename {r.Name}: the copy has no property {copyName}");
        }

        // The copy's own names, before the guard is written, so the guard names what the copy has.
        var inventory = Inventory.Of(files.Select(f => (Config.Normal(Path.GetRelativePath(stage, f)), File.ReadAllText(f))), pp, config.CodePrefix);
        var core = Path.Combine(msbuild, $"{config.Prefix}.Core", "Core.targets");
        Placeholders(core, new()
        {
            ["local-folder-readme"] = LocalFolderReadme(config),
        }, "local-folder-readme");
        PruneInitialTargets(files);
        if (config.HelpUrl.Length == 0)
            foreach (var file in files) Rewrite(file, t => Regex.Replace(t, @" HelpLink=""[^""]*""", ""));

        // The company's files and icon stay where the company keeps them: the package project packs them from there.
        if (config.Icon != null)
        {
            File.Delete(Path.Combine(sdk, "res", "package.icon.png"));
            if (!Directory.EnumerateFileSystemEntries(Path.Combine(sdk, "res")).Any()) Directory.Delete(Path.Combine(sdk, "res"));
            Rewrite(Path.Combine(sdk, "Sdk.props"), t => t.Replace("res/package.icon.png", "res/" + Path.GetFileName(config.Icon)));
        }
        CustomFiles.Check(config, inventory);

        WritePackage(kit, config, selection, stage);
    }

    /// <summary>The defaults the configuration names for every repository; a value set above the import, or by a company file, wins.</summary>
    static string ConfiguredDefaults(Config config)
    {
        var pp = config.PropertyPrefix;
        (string Name, string? Value)[] defaults = [("TreatWarningsAsErrors", config.WarningsAsErrors), ("IsPackable", config.Packable),
            (pp + "IsStableBranchRegex", config.StableBranches), (pp + "VersionStrategy", config.VersionStrategy)];
        // An advisory published overnight is a warning, so it does not stop every repository at once.
        var advisories = config.WarningsAsErrors == "true" ? "    <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>\n" : "";
        return string.Concat(defaults.Where(d => !string.IsNullOrEmpty(d.Value))
            .Select(d => $"    <{d.Name} Condition=\"'$({d.Name})'==''\">{System.Security.SecurityElement.Escape(d.Value)}</{d.Name}>\n")) + advisories;
    }

    static List<string> MsBuildFilePaths(string sdk) =>
        Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))
            .Where(f => !Config.Normal(Path.GetRelativePath(sdk, f)).StartsWith("custom/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();

    static void Rewrite(string file, Func<string, string> change)
    {
        var text = File.ReadAllText(file);
        var changed = change(text);
        if (!ReferenceEquals(text, changed) && text != changed) File.WriteAllText(file, changed);
    }

    /// <summary>A placeholder line "  &lt;!-- generator:&lt;name&gt; --&gt;" becomes its text (empty: the line goes).</summary>
    static void Placeholders(string file, Dictionary<string, string> values, params string[] optional) => Rewrite(file, text =>
    {
        foreach (var (name, value) in values)
        {
            var m = Regex.Match(text, $@"^[ \t]*<!-- generator:{Regex.Escape(name)} -->\r?\n", RegexOptions.Multiline);
            if (!m.Success && optional.Contains(name)) continue;
            if (!m.Success) throw new CannotException($"{Path.GetFileName(file)}: no <!-- generator:{name} --> line for the generator");
            text = text[..m.Index] + value + text[(m.Index + m.Length)..];
        }
        return text;
    });

    internal static string RenameWhole(string text, IEnumerable<(string From, string To)> renames)
    {
        foreach (var (from, to) in renames)
            text = Regex.Replace(text, $@"(?<![A-Za-z0-9_]){Regex.Escape(from)}(?![A-Za-z0-9_])", to.Replace("$", "$$"));
        return text;
    }

    /// <summary>The public names of a generated copy, read from its Sdk/ folder in the package layout (Layout.View).</summary>
    internal static Inventory InventoryOf(string sdk, Config config) =>
        Inventory.Of(MsBuildFilePaths(sdk).Select(f => (Config.Normal(Path.GetRelativePath(Path.GetDirectoryName(sdk)!, f)), File.ReadAllText(f))), config.PropertyPrefix, config.CodePrefix);

    /// <summary>The company's README text for the repository folder, as one item whose escaped line breaks MSBuild writes back.</summary>
    static string LocalFolderReadme(Config config)
    {
        if (config.LocalFolderReadme == null) return "";
        var text = File.ReadAllText(config.FullPath(config.LocalFolderReadme)).Replace("\r\n", "\n").TrimEnd('\n')
            .Replace("{docs-url}", config.DocsUrl).Replace("{package}", config.PackageId).Replace("{folder}", config.LocalFolder);
        var escaped = new StringBuilder();
        foreach (var ch in text)
            escaped.Append(ch switch { '\n' => "%0A", '%' => "%25", ';' => "%3B", '$' => "%24", '@' => "%40", '\'' => "%27", '*' => "%2A", '?' => "%3F", _ => ch.ToString() });
        return $"      <_{config.PropertyPrefix}LocalFolderReadmeLine Include=\"{System.Security.SecurityElement.Escape(escaped.ToString())}\" />\n";
    }

    /// <summary>InitialTargets keeps only the targets the copy defines, whatever the order of a Target's attributes.</summary>
    static void PruneInitialTargets(List<string> files)
    {
        var defined = new HashSet<string>(files.SelectMany(f =>
            Regex.Matches(Inventory.StripComments(File.ReadAllText(f)), @"<Target\b[^>]*?\bName=""([^""]+)""", RegexOptions.Singleline).Select(m => m.Groups[1].Value)));
        foreach (var file in files)
            Rewrite(file, text => Regex.Replace(text, @"<Project(\s+)InitialTargets=""([^""]*)""", m =>
            {
                var kept = m.Groups[2].Value.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(defined.Contains).ToList();
                return kept.Count == 0 ? "<Project" : $"<Project{m.Groups[1].Value}InitialTargets=\"{string.Join(";", kept)}\"";
            }));
    }

    static void WritePackage(Kit kit, Config config, Selection selection, string stage)
    {
        var id = config.PackageId;
        var sdk = Path.Combine(stage, "Sdk");
        var items = new StringBuilder("    <None Include=\"Sdk.props;Sdk.targets\" Pack=\"true\" PackagePath=\"Sdk/\" />\n");
        foreach (var module in Directory.EnumerateDirectories(Path.Combine(sdk, "msbuild")).Select(Path.GetFileName).Order(StringComparer.Ordinal))
            items.Append($"    <None Include=\"{module}/**\" Pack=\"true\" PackagePath=\"Sdk/msbuild/{module}/\" />\n");
        if (Directory.Exists(Path.Combine(sdk, "res"))) items.Append("    <None Include=\"res/**\" Pack=\"true\" PackagePath=\"Sdk/res/\" />\n");
        var company = new StringBuilder();
        if (Directory.Exists(config.CompanyFolder)) company.Append("    <None Include=\"../company/**\" Pack=\"true\" PackagePath=\"Sdk/custom/company/\" />\n");
        if (config.Icon != null) company.Append($"    <None Include=\"../{Config.Normal(config.Icon)}\" Pack=\"true\" PackagePath=\"Sdk/res/\" />\n");
        var readmeName = config.Readme != null ? Path.GetFileName(config.Readme) : "README.md";
        var root = new List<string> { config.Readme != null ? "../" + Config.Normal(config.Readme) : "README.md" };
        if (config.KeepNotice) root.Add("THIRD-PARTY-NOTICES.txt");
        var packageProps = config.PackageProps != null ? $"\n  <Import Project=\"../{Config.Normal(config.PackageProps)}\" />\n" : "";
        var license = config.License.Length > 0 ? $"    <PackageLicenseExpression>{config.License}</PackageLicenseExpression>\n" : "";
        var tfm = "net10.0";
        var repository = config.PackageUrl.Length == 0 || config.PackageUrlFromCi ? "" :
            $"    <PackageProjectUrl>{config.PackageUrl}</PackageProjectUrl>\n    <RepositoryUrl>{config.PackageUrl}</RepositoryUrl>\n    <RepositoryType>git</RepositoryType>\n";
        var fromCi = new StringBuilder();
        if (config.PackageUrlFromCi)
        {
            if (config.Ci.Contains("github"))
                fromCi.Append("""

  <!-- package-url ci: the packing run's repository, branch and commit (GitHub Actions). -->
  <PropertyGroup Condition="'$(GITHUB_REPOSITORY)'!=''">
    <RepositoryUrl>$(GITHUB_SERVER_URL)/$(GITHUB_REPOSITORY).git</RepositoryUrl>
    <RepositoryType>git</RepositoryType>
    <RepositoryBranch>$(GITHUB_REF_NAME)</RepositoryBranch>
    <RepositoryCommit>$(GITHUB_SHA)</RepositoryCommit>
  </PropertyGroup>
""");
            if (config.Ci.Contains("gitlab"))
                fromCi.Append("""

  <!-- package-url ci: the packing pipeline's project, branch and commit (GitLab CI). -->
  <PropertyGroup Condition="'$(CI_PROJECT_URL)'!=''">
    <RepositoryUrl>$(CI_PROJECT_URL).git</RepositoryUrl>
    <RepositoryType>git</RepositoryType>
    <RepositoryBranch>$(CI_COMMIT_REF_NAME)</RepositoryBranch>
    <RepositoryCommit>$(CI_COMMIT_SHA)</RepositoryCommit>
  </PropertyGroup>
""");
        }
        File.WriteAllText(Path.Combine(stage, id + ".csproj"), $"""
<Project Sdk="Microsoft.NET.Sdk">

  <!-- Generated: {config.GeneratedFolder}/ is rewritten on every run. Package settings of your own go into the configuration's
       package-props file. The company's files are packed from where the company keeps them. -->
  <PropertyGroup>
    <TargetFramework>{tfm}</TargetFramework>
    <PackageId>{id}</PackageId>
    <PackageType>MSBuildSdk</PackageType>
    <Version Condition="'$(Version)'==''">0.0.0-local</Version>
    <Authors>{config.Manufacturer}</Authors>
    <Company>{config.FullManufacturer}</Company>
    <Description>{System.Security.SecurityElement.Escape(config.PackageDescription.Length > 0 ? config.PackageDescription : $"MSBuild SDK with the build defaults of {config.FullManufacturer}.")}</Description>
    <PackageTags>{System.Security.SecurityElement.Escape(config.PackageTags.Length > 0 ? config.PackageTags : "msbuild sdk")}</PackageTags>
{license}{repository}    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <EnableDefaultItems>false</EnableDefaultItems>
    <NoDefaultExcludes>true</NoDefaultExcludes>
    <PackageReadmeFile>{readmeName}</PackageReadmeFile>
    <PackageIcon>{Layout.IconPackagePath(config)}</PackageIcon>
    <NoWarn>$(NoWarn);NU5128;NU5107;NU5110;NU5111</NoWarn>
  </PropertyGroup>
{fromCi}
  <ItemGroup>
{items}{company}    <None Include="{string.Join(";", root)}" Pack="true" PackagePath="/" />
  </ItemGroup>
{packageProps}
</Project>

""".Replace("\r\n", "\n"));
        var readme = Path.Combine(stage, "README.md");
        if (config.Readme == null)
            File.WriteAllText(readme, $"""
# {id}

An MSBuild project SDK with the build defaults of {config.FullManufacturer}: versioning, packaging, testing defaults and local files for every project of a repository.

`global.json`:

```json
{"{"}
  "msbuild-sdks": {"{"} "{id}": "<version>" {"}"}
{"}"}
```

`Directory.Build.props` and `Directory.Build.targets`:

```xml
<Import Project="Sdk.props" Sdk="{id}" />
<Import Project="Sdk.targets" Sdk="{id}" />
```

Modules switch with `{config.PropertyPrefix}Module_<Name>` properties; the docs site of this SDK lists the modules it has.{(config.KeepNotice ? " Parts of it are under the MIT licence; see `THIRD-PARTY-NOTICES.txt`." : "")}

""".Replace("\r\n", "\n"));
        if (config.KeepNotice) File.Copy(Path.Combine(kit.Root, "LICENSE"), Path.Combine(stage, "THIRD-PARTY-NOTICES.txt"));
    }

    static readonly Regex AnyMarker = new(@"__(P|C|c|N|MANUFACTURER|FULL_MANUFACTURER|LICENSE|HELP_URL|COPYRIGHT|CI_HOST|LOCAL_FOLDER|DOCS_URL)__|<!--\s*generator:|<!--#(if|else|elseif|endif)");

    /// <summary>The output holds no marker, no module left out, no other CI vendor and (a copy) no name of the kit, nor do the company's files in the package.</summary>
    static void CheckOutput(Kit kit, Config config, Selection selection, string stage, bool own)
    {
        var problems = new List<string>();
        var files = Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();
        foreach (var file in files)
        {
            var rel = Config.Normal(Path.GetRelativePath(stage, file));
            if (AnyMarker.IsMatch(rel)) problems.Add($"{config.GeneratedFolder}/{rel}: a marker is left in the file name");
            if (rel.EndsWith(".png", StringComparison.Ordinal)) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                if (AnyMarker.IsMatch(lines[i])) problems.Add($"{config.GeneratedFolder}/{rel}:{i + 1}: a marker is left: {lines[i].Trim()}");
        }
        foreach (var m in kit.Modules.Where(m => !selection.Has(m.Name)))
            foreach (var file in files.Where(f => !f.EndsWith(".png")))
            {
                var rel = Config.Normal(Path.GetRelativePath(stage, file));
                var text = File.ReadAllText(file);
                if (text.Contains($"{config.Prefix}.{m.Name}/") || Regex.IsMatch(text, $@"{Regex.Escape(config.PropertyPrefix)}Module_{m.Name}(?![A-Za-z0-9_])"))
                    problems.Add($"{config.GeneratedFolder}/{rel}: the module {m.Name} is left out, but this file still names it");
            }
        foreach (var vendor in Selection.Vendors.Where(v => !selection.Has(v)))
            foreach (var file in files.Where(f => !f.EndsWith(".png")))
            {
                var rel = Config.Normal(Path.GetRelativePath(stage, file));
                if (rel == "THIRD-PARTY-NOTICES.txt") continue;
                // What the configuration says itself (a URL, a description) may name the vendor.
                var said = config.Lines.SelectMany(l => new[] { l.Value, System.Security.SecurityElement.Escape(l.Value) }).Distinct().Where(v => v.Contains(vendor, StringComparison.OrdinalIgnoreCase)).ToList();
                var lines = File.ReadAllLines(file).Select(l => said.Aggregate(l, (x, v) => x.Replace(v, "", StringComparison.Ordinal))).ToArray();
                for (var i = 0; i < lines.Length; i++)
                    if (lines[i].Contains(vendor, StringComparison.OrdinalIgnoreCase))
                        problems.Add($"{config.GeneratedFolder}/{rel}:{i + 1}: names {vendor}, a CI vendor this copy leaves out: {lines[i].Trim()}");
            }
        if (problems.Count > 0) throw new CannotException(string.Join(Environment.NewLine, problems));
        if (!own)
        {
            var packed = files.Select(f => ($"{config.GeneratedFolder}/" + Config.Normal(Path.GetRelativePath(stage, f)), f))
                .Concat(Layout.CompanyFiles(config).Select(f => f.Source).Where(f => config.Icon == null || f != Config.Normal(config.Icon))
                    .Concat(new[] { config.Readme, config.PackageProps, config.LocalFolderReadme }.OfType<string>().Select(Config.Normal)).Select(f => (f, config.FullPath(f))));
            var found = Scan.Find(packed, kit.OwnNames(), strict: !config.KeepNotice).ToList();
            if (found.Count > 0)
                throw new CannotException("the kit's names are left in the package:" + Environment.NewLine + string.Join(Environment.NewLine, found.Select(f => "  " + f)));
        }
    }
}
