using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A name the generator cannot rename mechanically, or kit text left in the output (exit 2).</summary>
internal sealed class CannotException(string message) : Exception(message);

internal sealed record GenerateOptions(string Config, Kit Kit, bool Check, bool Force);

/// <summary>
/// da-sdk generate: a copy of the kit's SDK package project in &lt;config folder&gt;/Sdk, from the kit's template and one
/// configuration, with its reference pages in Sdk/docs. Exit: 0 written or unchanged, 1 a configuration error or (--check) Sdk/ differs, 2 a name it cannot
/// rename, 3 Sdk/ holds what a run would lose (nothing written).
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
        var kit = o.Kit;
        var config = Config.Load(o.Config);
        var selection = Selection.Of(kit, config);
        var own = kit.IsOwn(config);
        if (!own) CheckOwnNames(kit, config);
        // The first run for a company writes the file of its values, before the copy is made: its fixed values are in the copy.
        var starts = !o.Check && !File.Exists(config.Values) && !File.Exists(LockFile.PathOf(config.File));
        if (starts)
        {
            Directory.CreateDirectory(config.CompanyFolder);
            File.WriteAllText(config.Values, Starter(config).Replace("\r\n", "\n"));
        }
        if ((File.Exists(config.Values) || File.Exists(LockFile.PathOf(config.File))) && CompanyValues.Of(config, "ManufacturerName") == null)
            throw new ConfigException("company/init.props sets no ManufacturerName, the owner of every package: <ManufacturerName>Contoso</ManufacturerName>");

        const string folder = GeneratedFolder.Name;
        var stage = Path.Combine(Path.GetTempPath(), "da-sdk-gen-" + Guid.NewGuid().ToString("N"));
        try
        {
            TemplateRunner.Instantiate(kit, config, selection, stage);
            Layout.NormalizeLineEnds(stage);
            foreach (var file in MsBuildFilePaths(stage)) Rewrite(file, DropComments);
            var replaced = OwnChecks.Apply(kit, config, stage);
            Checks.Fill(kit.Checks, kit, config, selection, stage);
            Write(config, selection, stage);
            WritePackage(kit, config, selection, stage);
            Layout.NormalizeLineEnds(stage);
            GeneratedFolder.Mark(stage);
            WriteFolderReadme(kit, config, selection, stage);
            new DocsWriter(kit, config, stage).Write();
            CheckOutput(kit, config, selection, stage, own);

            var locked = LockFile.Read(config.File);
            if (File.Exists(config.GeneratedPath)) throw new ConfigException($"{config.GeneratedPath} is a file; the copy needs a folder of that name");
            var now = LockFile.Hashes(config.GeneratedPath);
            var fresh = new LockFile(Kit.ToolVersion, kit.Stamp, LockFile.Hashes(stage));
            if (GeneratedFolder.Refusal(locked, now, fresh.Files, o.Force && !o.Check) is { } refusal)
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
                output.WriteLine($"da-sdk generate: --check: {(changes.Count > 0 ? $"{folder}/ is not what {Path.GetFileName(config.File)} generates with tool {fresh.Tool} and {Content.Package} {fresh.Sdk}" : $"{lockName} is {(locked == null ? "missing" : $"of tool {locked.Tool} and {Content.Package} {locked.Sdk}, not of {fresh.Tool} and {fresh.Sdk}")}")}; run da-sdk generate {o.Config}");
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
                if (starts) output.WriteLine("  added    company/init.props, the company's values: fill it in");
                starts = false;
            }
            output.WriteLine(changes.Count == 0 ? $"da-sdk generate: no change in {folder}/" : $"da-sdk generate: wrote {folder}/ ({fresh.Files.Count} files, {changes.Count} changed)");
            return 0;
        }
        finally
        {
            if (starts) File.Delete(config.Values);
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
        foreach (var v in new[] { config.Prefix, config.HelpUrl })
            if (Holds(v)) errors.Add($"'{v}' must not contain the kit's names");
        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));
    }

    /// <summary>A kit property name (without the prefix) under the copy's names, renames applied.</summary>
    internal static string CopyName(Config config, string bare) =>
        config.Renames.FirstOrDefault(r => r.Name == bare) is { NewName: { } n } ? n : config.PropertyPrefix + bare;

    static void Write(Config config, Selection selection, string stage)
    {
        var pp = config.PropertyPrefix;

        // The flat import lists: the modules a copy has, in kit.modules order. The company's hook files stand in the template.
        string Imports(string ext, Func<ModuleInfo, bool> imports) => string.Concat(selection.Kept.Where(imports).Select(m =>
        {
            var path = $"$(MSBuildThisFileDirectory){config.Prefix}.{m.Name}/{m.Name}.{ext}";
            return m.Kind == "required"
                ? $"  <Import Project=\"{path}\" />\n"
                : $"  <Import Project=\"{path}\" Condition=\"'$(_{pp}Module_{m.Name})'=='true'\" />\n";
        }));
        var switchable = selection.Kept.Where(m => m.Kind != "required").ToList();
        var switches = string.Concat(switchable.Select(m =>
            $"    <{pp}Module_{m.Name} Condition=\"'$({pp}Module_{m.Name})'==''\">true</{pp}Module_{m.Name}>\n"))
            + (switchable.Count > 0 ? "\n" : "")
            + string.Concat(switchable.Select(m => $"    <_{pp}Module_{m.Name}>$({pp}Module_{m.Name})</_{pp}Module_{m.Name}>\n"));

        var fixedNames = CompanyValues.Fixed(config);
        string Group(Func<string, string> lines) => fixedNames.Count == 0 ? "" : "  <PropertyGroup>\n" + string.Concat(fixedNames.Select(lines)) + "  </PropertyGroup>\n";
        Placeholders(Path.Combine(stage, "Sdk.props"), new()
        {
            ["module-switches"] = switches,
            ["module-props"] = Imports("props", m => m.ImportsProps),
            ["fixed-before"] = Group(n =>
                // A variable of the environment goes, for every line of company/init.props; what an emptied property still holds is a -p:.
                $"    <_{pp}Given_{n} Condition=\"'$({n})'!='$([System.Environment]::GetEnvironmentVariable({n}))'\">$({n})</_{pp}Given_{n}>\n    <{n}></{n}>\n    <_{pp}Given_{n}>$(_{pp}Given_{n})$({n})</_{pp}Given_{n}>\n"),
            ["fixed-after"] = Group(n => $"    <_{pp}Company_{n}>$({n})</_{pp}Company_{n}>\n"),
        });
        var families = Path.Combine($"{config.Prefix}.ImplicitPackages", "families");
        Placeholders(Path.Combine(stage, "Sdk.targets"), new()
        {
            ["module-targets"] = Imports("targets", m => m.ImportsTargets),
            ["company-families"] = string.Concat(CustomFiles.Families(config).Select(f => $"  <Import Project=\"$(MSBuildThisFileDirectory)../{f}\" />\n")),
            ["families"] = !Directory.Exists(Path.Combine(stage, families)) ? "" : string.Concat(Directory.EnumerateFiles(Path.Combine(stage, families)).Order(StringComparer.Ordinal)
                .Select(f => $"  <Import Project=\"$(MSBuildThisFileDirectory){Config.Normal(families)}/{Path.GetFileName(f)}\" />\n")),
        });
        Placeholders(Path.Combine(stage, $"{config.Prefix}.Core", "Core.targets"), new()
        {
            ["fixed-items"] = string.Concat(fixedNames.Select(n => $"      <_{pp}FixedValue Include=\"{n}\" Given=\"$(_{pp}Given_{n})\" Company=\"$(_{pp}Company_{n})\" Now=\"$({n})\" />\n")),
        });

        // What both phases of Core need, as MSBuild imports a file once, and what each report of checks holds: the copy repeats the text.
        var parts = new Dictionary<string, string>();
        var core = Path.Combine(stage, $"{config.Prefix}.Core", "Core.");
        foreach (var ext in new[] { "props", "targets" })
            Rewrite(core + ext, text => Regex.Replace(text, @"^ *<!-- generator:part (\S+) -->\n(.*?)^ *<!-- generator:end -->\n", m => parts[m.Groups[1].Value] = m.Groups[2].Value, RegexOptions.Multiline | RegexOptions.Singleline));
        Placeholders(core + "targets", parts);

        var files = MsBuildFilePaths(stage);
        foreach (var file in files) Rewrite(file, t => RenameWhole(t, config.Renames.Select(r => (pp + r.Name, r.NewName))));
        foreach (var r in config.Renames)
        {
            var copyName = pp + r.Name;
            if (!files.Any(f => Regex.IsMatch(File.ReadAllText(f), $@"(?<![A-Za-z0-9_]){Regex.Escape(r.NewName)}(?![A-Za-z0-9_])")))
                throw new ConfigException($"rename {r.Name}: the copy has no property {copyName}");
        }

        if (CompanyValues.ChangedBySdk(config, files.Select(f => ($"{GeneratedFolder.Name}/{Config.Normal(Path.GetRelativePath(stage, f))}", File.ReadAllText(f))).Where(f => f.Item1 != $"{GeneratedFolder.Name}/Sdk.props")).ToList() is { Count: > 0 } changed)
            throw new ConfigException(string.Join(Environment.NewLine, changed));

        // The copy's own names, before the guard is written, so the guard names what the copy has.
        var inventory = Inventory.Of(files.Select(f => (Config.Normal(Path.GetRelativePath(stage, f)), File.ReadAllText(f))), pp, config.CodePrefix);
        PruneInitialTargets(files);
        if (config.HelpUrl.Length == 0)
            foreach (var file in files) Rewrite(file, t => Regex.Replace(t, @" HelpLink=""[^""]*""", ""));

        CustomFiles.Check(config, inventory);
    }

    /// <summary>The first run for a company writes the file of its values, to fill in; it is the company's from then on.</summary>
    static string Starter(Config config) => $"""
<Project>

  <!-- The company's values, in three forms:
       <X>value</X> is fixed, a repository that sets it stops: ManufacturerName, FullManufacturerName, Copyright.
       <X Condition="'$(X)'==''">value</X> is a default, a repository (above its Sdk.props import) and a team (teams/<team>.props)
       win over it: PackageLicenseExpression, IsPackable, {config.PropertyPrefix}VersionStrategy.
       <X>$(X);value</X> adds to a list: NoWarn, WarningsNotAsErrors, PackageTags. -->
  <PropertyGroup>
    <ManufacturerName>{config.Prefix.Split('.')[0]}</ManufacturerName>
    <TreatWarningsAsErrors Condition="'$(TreatWarningsAsErrors)'==''">true</TreatWarningsAsErrors>
    <!-- A vulnerability published overnight stays a warning, so it does not stop every repository at once. -->
    <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>
  </PropertyGroup>

</Project>

""";

    /// <summary>The README a repository's own folder gets: company/folder-readme.md, or the kit's text, finished here, so a build only copies it. Without a docs site its line goes.</summary>
    static void WriteFolderReadme(Kit kit, Config config, Selection selection, string stage)
    {
        var to = Path.Combine(stage, $"{config.Prefix}.Core", "res", "folder-readme.md");
        if (!selection.FeaturesIn.Contains("Core.LocalFolderReadme")) return;
        var own = Path.Combine(config.CompanyFolder, "folder-readme.md");
        var lines = File.ReadAllLines(File.Exists(own) ? own : Path.Combine(kit.Source, $"{Kit.N}.Core", "res", "folder-readme.md")).Where(l => config.DocsUrl.Length > 0 || !l.Contains("{docs-url}", StringComparison.Ordinal));
        File.WriteAllText(to, Checks.Names(string.Join("\n", lines).TrimEnd() + "\n", kit, config).Replace("{docs-url}", config.DocsUrl).Replace("{package}", config.PackageId).Replace("{folder}", config.LocalFolder));
    }

    /// <summary>The comments of the kit's source are for who changes the kit; the copy keeps the ones marked "keep:", for who reads it over a build problem.</summary>
    static string DropComments(string text)
    {
        const string dropped = @"[ \t]*<!--(?!\s*(?:keep|generator):)(?:(?!-->)[\s\S])*-->";
        // One blank line stays where a comment stood between two.
        text = Regex.Replace(text, $@"(?<=\n\n)(?:{dropped}[ \t]*\n|\n)+", "");
        text = Regex.Replace(text, $@"^{dropped}[ \t]*\n", "", RegexOptions.Multiline);
        text = Regex.Replace(text, dropped, "");
        return Regex.Replace(text, @"<!--\s*keep:\s*", "<!-- ");
    }

    static List<string> MsBuildFilePaths(string stage) =>
        Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();

    static void Rewrite(string file, Func<string, string> change)
    {
        var text = File.ReadAllText(file);
        var changed = change(text);
        if (!ReferenceEquals(text, changed) && text != changed) File.WriteAllText(file, changed);
    }

    /// <summary>A placeholder line "  &lt;!-- generator:&lt;name&gt; --&gt;" becomes its text wherever it stands (empty: the line goes).</summary>
    static void Placeholders(string file, Dictionary<string, string> values) => Rewrite(file, text =>
    {
        foreach (var (name, value) in values)
        {
            var line = new Regex($@"^[ \t]*<!-- generator:{Regex.Escape(name)} -->\r?\n", RegexOptions.Multiline);
            if (!line.IsMatch(text)) throw new CannotException($"{Path.GetFileName(file)}: no <!-- generator:{name} --> line for the generator");
            text = line.Replace(text, _ => value);
        }
        return text;
    });

    /// <summary>Whole names only; a %3C before one is the &lt; of a tag in the text of a check.</summary>
    internal static string RenameWhole(string text, IEnumerable<(string From, string To)> renames)
    {
        foreach (var (from, to) in renames)
            text = Regex.Replace(text, $@"(?:(?<=%3C)|(?<![A-Za-z0-9_])){Regex.Escape(from)}(?![A-Za-z0-9_])", to.Replace("$", "$$"));
        return text;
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

    /// <summary>
    /// The package project, a consumer of the SDK beside it: it states what no module of this copy gives. A module or
    /// feature left out moves its values here.
    /// </summary>
    static void WritePackage(Kit kit, Config config, Selection selection, string stage)
    {
        var (id, pp) = (config.PackageId, config.PropertyPrefix);
        bool In(string feature) => selection.FeaturesIn.Contains(feature);
        var branch = string.Concat(config.Ci.Select(vendor => vendor == "github" ? "$(GITHUB_REF_NAME)" : "$(CI_COMMIT_REF_NAME)"));
        (bool Stated, string Name, string Value)[] properties =
        [
            (true, "TargetFramework", "net10.0"),
            (true, "PackageType", "MSBuildSdk"),
            (true, "Description", "MSBuild SDK with the build defaults of the repositories that import it."),
            (true, "PackageTags", "$(PackageTags);msbuild;sdk"),
            (true, "PackageReadmeFile", "README.md"),
            (File.Exists(config.Icon) && !In("Packaging.Icon"), "PackageIcon", "company/package.icon.png"),
            (!selection.Has("Packaging"), "RepositoryType", "git"),
            (!selection.Has("CiMetadata"), "RepositoryUrl", $"$({CopyName(config, "CIRepositoryUrl")})"),
            (!In("CiMetadata.Branch") && branch.Length > 0, "RepositoryBranch", branch),
            (!In("CiMetadata.Commit"), "RepositoryCommit", $"$({CopyName(config, "CommitSha")})"),
            (true, "IsPackable", "true"),
            (true, "IncludeBuildOutput", "false"),
            (true, "SuppressDependenciesWhenPacking", "true"),
            (true, "NoDefaultExcludes", "true"),
            (true, "NoWarn", "$(NoWarn);NU5107;NU5110;NU5111"),
        ];
        void Write(string file, string text) => File.WriteAllText(Path.Combine(stage, file), text.Replace("\r\n", "\n"));
        Write(id + ".csproj", $"""
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
{string.Concat(properties.Where(p => p.Stated).Select(p => $"    <{p.Name}{(p.Name is "Description" ? $" Condition=\"'$({p.Name})'==''\"" : "")}>{p.Value}</{p.Name}>\n"))}  </PropertyGroup>
  <ItemGroup>
    <None Include="Sdk.*;{config.Prefix}.*/**" Pack="true" PackagePath="Sdk/" />
    <None Include="../company/**" Pack="true" PackagePath="company/" />
    <None Include="{(config.Readme != null ? "../" + Config.Normal(config.Readme) : "README.md")}" Pack="true" PackagePath="README.md" />
{(config.KeepNotice ? "    <None Include=\"THIRD-PARTY-NOTICES.txt\" Pack=\"true\" PackagePath=\"/\" />\n" : "")}  </ItemGroup>

</Project>

""");
        var strategy = CopyName(config, "VersionStrategy");
        Write("Directory.Build.props", $"""
<Project>
  <PropertyGroup>
    <{strategy}>SemVer</{strategy}>
{(config.Team.Length > 0 ? $"    <{pp}Team>{config.Team}</{pp}Team>\n" : "")}    <_{pp}IsSdkPackage>true</_{pp}IsSdkPackage>
  </PropertyGroup>
  <Import Project="$(MSBuildThisFileDirectory)Sdk.props" />
</Project>

""");
        Write("Directory.Build.targets", """
<Project>
  <Import Project="$(MSBuildThisFileDirectory)Sdk.targets" />
</Project>

""");
        if (config.Readme == null)
            Write("README.md", $"""
# {id}

An MSBuild project SDK with the build defaults of the repositories that import it: versioning, packaging, testing defaults and local files for every project of a repository.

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

""");
        if (config.KeepNotice) File.Copy(Path.Combine(kit.Root, "LICENSE"), Path.Combine(stage, "THIRD-PARTY-NOTICES.txt"));
    }

    static readonly Regex AnyMarker = new(@"__(P|C|c|N|HELP_URL|LOCAL_FOLDER)__|<!--\s*generator:|<!--#(if|else|elseif|endif)");

    /// <summary>The output holds no marker, no module left out, no other CI vendor and (a copy) no name of the kit, nor do the company's files in the package.</summary>
    static void CheckOutput(Kit kit, Config config, Selection selection, string stage, bool own)
    {
        var problems = new List<string>();
        var files = Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();
        foreach (var file in files)
        {
            var rel = Config.Normal(Path.GetRelativePath(stage, file));
            if (AnyMarker.IsMatch(rel)) problems.Add($"{GeneratedFolder.Name}/{rel}: a marker is left in the file name");
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                if (AnyMarker.IsMatch(lines[i])) problems.Add($"{GeneratedFolder.Name}/{rel}:{i + 1}: a marker is left: {lines[i].Trim()}");
        }
        foreach (var m in kit.Modules.Where(m => !selection.Has(m.Name)))
            foreach (var file in files)
            {
                var rel = Config.Normal(Path.GetRelativePath(stage, file));
                var text = File.ReadAllText(file);
                if (text.Contains($"{config.Prefix}.{m.Name}/") || Regex.IsMatch(text, $@"{Regex.Escape(config.PropertyPrefix)}Module_{m.Name}(?![A-Za-z0-9_])"))
                    problems.Add($"{GeneratedFolder.Name}/{rel}: the module {m.Name} is left out, but this file still names it");
            }
        foreach (var vendor in Selection.Vendors.Where(v => !selection.Has(v)))
            foreach (var file in files)
            {
                var rel = Config.Normal(Path.GetRelativePath(stage, file));
                if (rel == "THIRD-PARTY-NOTICES.txt") continue;
                // What the configuration says itself (a URL, a description) may name the vendor.
                var said = config.Lines.SelectMany(l => new[] { l.Value, System.Security.SecurityElement.Escape(l.Value) }).Distinct().Where(v => v.Contains(vendor, StringComparison.OrdinalIgnoreCase)).ToList();
                var lines = File.ReadAllLines(file).Select(l => said.Aggregate(l, (x, v) => x.Replace(v, "", StringComparison.Ordinal))).ToArray();
                for (var i = 0; i < lines.Length; i++)
                    if (lines[i].Contains(vendor, StringComparison.OrdinalIgnoreCase))
                        problems.Add($"{GeneratedFolder.Name}/{rel}:{i + 1}: names {vendor}, a CI vendor this copy leaves out: {lines[i].Trim()}");
            }
        if (problems.Count > 0) throw new CannotException(string.Join(Environment.NewLine, problems));
        if (!own)
        {
            var packed = files.Select(f => ($"{GeneratedFolder.Name}/" + Config.Normal(Path.GetRelativePath(stage, f)), f))
                .Concat(Layout.PackageFiles(config).Where(f => f.PackagePath.StartsWith("company/", StringComparison.Ordinal) && f.File != config.Icon))
                .Concat(config.Readme != null ? [(Config.Normal(config.Readme), config.FullPath(config.Readme))] : []);
            var found = Scan.Find(packed, kit.OwnNames(), strict: !config.KeepNotice).ToList();
            if (found.Count > 0)
                throw new CannotException("the kit's names are left in the package:" + Environment.NewLine + string.Join(Environment.NewLine, found.Select(f => "  " + f)));
        }
    }
}
