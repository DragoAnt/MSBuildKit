using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>A name the generator cannot rename mechanically, or kit text left in the output (exit 2).</summary>
internal sealed class CannotException(string message) : Exception(message);

internal sealed record GenerateOptions(string Config, string? Kit, bool Check, bool AcceptUpgrade, bool Force);

/// <summary>
/// da-sdk-gen generate: a copy of the kit's SDK package project in &lt;config folder&gt;/gen (generated-folder), from the kit's template and one
/// configuration. Exit: 0 written or unchanged, 1 a configuration error or (--check) gen/ differs, 2 a name it cannot
/// rename, 3 gen/ was changed by hand, 4 the upgrade needs a decision (nothing written).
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
            error.WriteLine(Indent("da-sdk-gen generate: ", e.Message));
            return 1;
        }
        catch (CannotException e)
        {
            error.WriteLine(Indent("da-sdk-gen generate: cannot generate: ", e.Message));
            return 2;
        }
    }

    static string Indent(string head, string message) => head + message.Replace("\n", "\n  ");

    static int Generate(GenerateOptions o, TextWriter output, TextWriter error)
    {
        var kit = Kit.Load(o.Kit);
        var config = Config.Load(o.Config);
        if (!o.Check && ConfigHistory.Write(config.File))
        {
            output.WriteLine($"da-sdk-gen generate: {Path.GetFileName(config.File)}: config-version {ConfigHistory.Current} written");
            config = Config.Load(o.Config);
        }
        var selection = Selection.Of(kit, config);
        var own = kit.IsOwn(config);
        if (!own) CheckOwnNames(kit, config);
        foreach (var w in NearMisses(kit, config)) error.WriteLine("da-sdk-gen generate: WARNING: " + w);

        var gen = config.GeneratedPath;
        var folder = config.GeneratedFolder;
        var previous = GeneratedFolder.Previous(config);
        var previousName = Path.GetFileName(previous);
        if (o.Check && previous != null)
        {
            output.WriteLine($"da-sdk-gen generate: --check: the generated copy is still in {previousName}/, but the configuration's folder is {folder}/; run da-sdk-gen generate {o.Config}, which moves it");
            return 1;
        }
        if (o.Check && File.Exists(Path.Combine(gen, ".manifest")))
        {
            var edits = GeneratedFolder.Edits(gen);
            foreach (var e in edits) output.WriteLine($"da-sdk-gen generate: --check: {folder}/{e.Path} was {e.Kind} by hand since it was generated");
            if (edits.Count > 0)
            {
                output.WriteLine($"da-sdk-gen generate: --check: {folder}/ is rewritten on every run; move the change into the configuration or a company file, then generate");
                return 1;
            }
            if (ToolMismatch(gen, folder) is { } tool)
            {
                output.WriteLine("da-sdk-gen generate: --check: " + tool);
                return 1;
            }
        }
        if (!o.Check) GeneratedFolder.CheckOwner(config, previous, o.Force);
        if (!o.Force && !o.Check && (previous != null || File.Exists(Path.Combine(gen, ".manifest"))))
        {
            // A move deletes only what the generator wrote, so an added or a missing file does not stop it.
            var edits = GeneratedFolder.Edits(previous ?? gen).Where(e => previous == null || e.Kind == "changed").ToList();
            if (edits.Count > 0)
            {
                var edited = previousName ?? folder;
                error.WriteLine($"da-sdk-gen generate: {edited}/ was changed since it was generated; nothing was written:");
                foreach (var e in edits) error.WriteLine($"  {e.Kind,-8} {edited}/{e.Path}");
                error.WriteLine($"da-sdk-gen generate: {edited}/ is regenerated on every run. Move your changes to a custom file of the configuration, or pass --force to discard them.");
                return 3;
            }
        }

        var stage = Path.Combine(Path.GetTempPath(), "da-sdk-gen-gen-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sdk = Path.Combine(stage, "Sdk");
            TemplateRunner.Instantiate(kit, config, selection, sdk);
            Layout.NormalizeLineEnds(sdk);
            OwnChecks.Apply(kit, config, sdk);
            Checks.Fill(kit.Checks, kit, config, selection, sdk);
            var features = FeatureMap(kit, config);
            Write(kit, config, selection, stage);
            var present = string.Concat(MsBuildFilePaths(sdk).Select(File.ReadAllText));
            File.WriteAllText(Path.Combine(stage, ".features"), string.Concat(features.Where(f => Regex.IsMatch(present, $@"(?<![A-Za-z0-9_]){Regex.Escape(f.Key)}(?![A-Za-z0-9_])"))
                .OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key} {f.Value}\n")));
            Layout.Flatten(stage);
            Layout.NormalizeLineEnds(stage);
            GeneratedFolder.Mark(config, stage);
            CheckOutput(kit, config, selection, stage, own);
            WriteGenerated(kit, config, selection, stage);
            Manifest.Write(stage);

            var rc = Upgrade.Report(kit, config, previous ?? gen, stage, features, o.Check, output, out var changes);
            if (o.Check)
            {
                switch (rc)
                {
                    case Upgrade.NoChange: return 0;
                    case Upgrade.Decide:
                        output.WriteLine("da-sdk-gen generate: --check: the upgrade needs a decision (DECIDE above)");
                        return 4;
                    case Upgrade.First:
                        throw new ConfigException($"--check: {gen} was never generated");
                    default:
                        output.WriteLine($"da-sdk-gen generate: --check: {folder}/ is not what {Path.GetFileName(config.File)} and this kit generate; regenerate with da-sdk-gen generate {o.Config}");
                        return 1;
                }
            }
            if (rc == Upgrade.Decide && !o.AcceptUpgrade)
            {
                error.WriteLine("da-sdk-gen generate: nothing was written: change the configuration or the custom files above, or pass --accept-upgrade");
                return 4;
            }
            var changesFile = Path.Combine(stage, Upgrade.ChangesFile);
            if (rc == Upgrade.NoChange && File.Exists(Path.Combine(gen, Upgrade.ChangesFile))) File.Copy(Path.Combine(gen, Upgrade.ChangesFile), changesFile, true);
            else File.WriteAllText(changesFile, Upgrade.ChangesPage(config, changes, rc == Upgrade.First));
            if (folder != GeneratedFolder.Default)
            {
                GeneratedFolder.Mark(config, stage, Upgrade.ChangesFile);
                GeneratedFolder.Seal(stage);
            }
            if (Directory.Exists(gen)) Directory.Delete(gen, recursive: true);
            TemplateRunner.CopyTree(stage, gen);
            ToolManifest.Update(kit, config, output);
            var count = File.ReadAllLines(Path.Combine(gen, ".manifest")).Length;
            output.WriteLine(rc switch
            {
                Upgrade.NoChange => $"da-sdk-gen generate: rewrote {gen} from {kit.Describe}: no generated file changed",
                Upgrade.First => $"da-sdk-gen generate: wrote {gen} ({count} files) from {kit.Describe}, its first generation",
                _ => $"da-sdk-gen generate: wrote {gen} ({count} files) from {kit.Describe}",
            });
            if (previous != null)
            {
                var kept = GeneratedFolder.Remove(previous);
                output.WriteLine($"da-sdk-gen generate: moved the generated copy from {previousName}/ to {folder}/; change what still names {previousName}/: the CI file that includes it, .gitignore, your scripts and readme");
                if (kept.Count > 0)
                    output.WriteLine($"da-sdk-gen generate: {previousName}/ keeps {kept.Count} file(s) the generator did not write: {string.Join(", ", kept.Take(10))}{(kept.Count > 10 ? ", ..." : "")}; move them out (your own MSBuild goes into a company file) and delete the folder");
            }
            return 0;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    /// <summary>
    /// A retired prefix a character or two away from a prefix the tool knows (the kit's retired one, the kit's own) is
    /// most likely a misspelling, often a character reference decoded to another letter: its guard would never fire. A
    /// warning, not a failure: a company's own earlier prefix is one the tool cannot know.
    /// </summary>
    internal static IEnumerable<string> NearMisses(Kit kit, Config config)
    {
        string[] known = [kit.RetiredPropertyPrefix, kit.OwnConfig.PropertyPrefix];
        foreach (var p in config.RetiredPrefixes)
            foreach (var k in known.Where(k => !string.Equals(k, p.Prefix, StringComparison.OrdinalIgnoreCase) && Distance(k.ToLowerInvariant(), p.Prefix.ToLowerInvariant()) <= 2))
                yield return $"retired-prefix {p.Prefix} is not {k}, but close to it; a guard under {p.Prefix} fires for nothing {k} named. Spell it as M&#83;Kit_ spells {kit.RetiredPropertyPrefix}: every character reference stands for one character.";
    }

    static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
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

    /// <summary>Each public name of the kit's source that only a feature's region sets, under the copy's names.</summary>
    static Dictionary<string, string> FeatureMap(Kit kit, Config config)
    {
        var inside = new Dictionary<string, string>();
        var outside = new HashSet<string>();
        var ifLine = new Regex(@"<!--#if \((\w+)\) -->");
        var name = new Regex(@"(?:<|[$@]\()(" + Kit.P + @"[A-Za-z0-9_]+)");
        foreach (var file in Directory.EnumerateFiles(kit.Source, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var stack = new Stack<string?>();
            foreach (var line in File.ReadLines(file))
            {
                var m = ifLine.Match(line);
                if (m.Success)
                {
                    var f = kit.Features.FirstOrDefault(x => x.Symbol == m.Groups[1].Value);
                    stack.Push(f?.Name);
                    continue;
                }
                if (line.Contains("<!--#endif")) { if (stack.Count > 0) stack.Pop(); continue; }
                var feature = stack.FirstOrDefault(s => s != null);
                foreach (Match n in name.Matches(line))
                {
                    if (feature == null) outside.Add(n.Groups[1].Value);
                    else inside.TryAdd(n.Groups[1].Value, feature);
                }
            }
        }
        var map = new Dictionary<string, string>();
        foreach (var (marker, feature) in inside)
            if (!outside.Contains(marker)) map[CopyName(config, marker[Kit.P.Length..])] = feature;
        return map;
    }

    /// <summary>A kit property name (without the prefix) under the copy's names, renames applied.</summary>
    internal static string CopyName(Config config, string bare) =>
        config.Renames.FirstOrDefault(r => r.Name == bare) is { NewName: { } n } ? n : config.PropertyPrefix + bare;

    static void Write(Kit kit, Config config, Selection selection, string stage)
    {
        var sdk = Path.Combine(stage, "Sdk");
        var msbuild = Path.Combine(sdk, "msbuild");
        var pp = config.PropertyPrefix;

        // The flat import lists: the modules a copy keeps, in kit.modules order, the custom files at their hooks
        // (custom-hooks: the hook file of each hook, when the company has it).
        string Hook(string hook)
        {
            if (config.CustomHooks == null)
                return string.Concat(config.Custom.Where(c => c.Hook == hook)
                    .Select(c => $"  <Import Project=\"$(MSBuildThisFileDirectory)custom/{Config.Normal(c.Path)}\" />\n"));
            var file = $"$(MSBuildThisFileDirectory)custom/{Config.Normal(config.CustomHooks)}/{Layout.HookFiles[Array.IndexOf(Config.Hooks, hook)]}";
            return $"  <Import Project=\"{file}\" Condition=\"Exists('{file}')\" />\n";
        }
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
            ["props-before"] = Hook("props-before"),
            ["configured-defaults"] = ConfiguredDefaults(config),
            ["module-switches"] = switches,
            ["module-props"] = Imports("props", m => m.ImportsProps),
            ["props-after"] = Hook("props-after"),
        });
        Placeholders(Path.Combine(sdk, "Sdk.targets"), new()
        {
            ["targets-before"] = Hook("targets-before"),
            ["module-targets"] = Imports("targets", m => m.ImportsTargets),
            ["targets-after"] = Hook("targets-after"),
        });

        if (selection.Has("Families")) WriteFamilies(config, Path.Combine(msbuild, $"{config.Prefix}.Families", "Families.targets"));
        if (config.PackageVersionsAlways && !selection.Has("Microsoft") && !selection.Has("Families")) throw new ConfigException("package-versions always is given, but the Microsoft and Families modules are out");
        if (config.MicrosoftLists.Count > 0 || config.MicrosoftReplace || config.PackageVersionsAlways && selection.Has("Microsoft"))
        {
            if (!selection.Has("Microsoft")) throw new ConfigException("microsoft lists are given, but the Microsoft module is out");
            MicrosoftLists(config, Path.Combine(msbuild, $"{config.Prefix}.Microsoft", "Microsoft.targets"));
        }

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
        var (guardLines, guardCodes) = Guard(config, inventory);
        Placeholders(core, new()
        {
            ["retired-guard"] = guardLines,
            ["retired-guard-errors"] = GuardErrors(File.ReadAllText(core), config, guardCodes),
            ["old-part-switches"] = OldParts(kit, config, selection),
            ["retired-folders"] = RetiredFolders(kit, config),
            ["local-folder-readme"] = LocalFolderReadme(config),
        }, "retired-guard", "retired-guard-errors", "old-part-switches", "retired-folders", "local-folder-readme");
        GuardOrder(core, pp);
        if (selection.Has("Catalog")) Placeholders(Path.Combine(msbuild, $"{config.Prefix}.Catalog", "Catalog.targets"), new()
        {
            ["catalog"] = Catalog(kit, config, selection, Inventory.Of(MsBuildFilePaths(sdk).Select(f => (Config.Normal(Path.GetRelativePath(stage, f)), File.ReadAllText(f))), pp, config.CodePrefix)),
        });
        var efInit = Path.Combine(msbuild, $"{config.Prefix}.EF", "res", "init.ps1");
        if (File.Exists(efInit)) Rewrite(efInit, text => text.Replace("# generator:ef-old-init-folders", OldInitFolders(kit, config)));
        if (config.BuildOnlyPackages != null) BuildOnlyPackages(config, core);
        var deferred = CopyName(config, "DeferredVersion");
        Placeholders(Path.Combine(msbuild, $"{config.Prefix}.Core", "Core.props"), new()
        {
            ["deferred-variables"] = string.Concat(config.DeferredVariables.Select(v =>
                $"    <{deferred} Condition=\"'$({deferred})'=='' AND '$({v})'=='true'\">true</{deferred}>\n"))
                + string.Concat(config.DeferredVariables.Select(v =>
                    $"    <{v} Condition=\"'$({v})'=='' AND '$({deferred})'=='true'\">True</{v}>\n")),
        }, "deferred-variables");
        if (config.DeferredText.Length > 0) Rewrite(core, text =>
        {
            var re = new Regex(@"(<Error Code=""" + Regex.Escape(config.CodePrefix) + @"VER008""(?:[^""/>]|""[^""]*"")*?\sText="")[^""]*("")", RegexOptions.Singleline);
            if (!re.IsMatch(text)) throw new CannotException("Core.targets: no VER008 message for deferred-text (is Core in the copy?)");
            var message = System.Security.SecurityElement.Escape(config.DeferredText)!
                .Replace("{prefix}", "$(VersionPrefix)").Replace("{version}", "$(Version)").Replace("{project}", "$(MSBuildProjectName)");
            return re.Replace(text, m => m.Groups[1].Value + message + m.Groups[2].Value);
        });
        foreach (var (name, now) in config.TargetRenames)
            if (!files.Any(f => Regex.IsMatch(File.ReadAllText(f), $@"<Target\b[^>]*\bName=""{Regex.Escape(name)}""")))
                throw new ConfigException($"rename-target {name}: the copy has no such target");
        if (config.TargetRenames.Count > 0)
            foreach (var file in MsBuildFilePaths(sdk)) Rewrite(file, t => RenameWhole(t, config.TargetRenames));
        RefuseRetiredNamesTheSdkSets(config, inventory, files);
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
        CustomFiles.Check(config, inventory, CustomFiles.SdkPrivate(files, pp));

        WritePackage(kit, config, selection, stage);
        if (config.PackingFiles) CiSnippets.Write(kit, config, stage);
    }

    /// <summary>A generated folder that a released tool wrote, checked by a different build of that version (its content hash), or null.</summary>
    static string? ToolMismatch(string gen, string folder)
    {
        var file = Path.Combine(gen, "GENERATED.json");
        if (!Kit.ToolIsRelease || !File.Exists(file)) return null;
        var tool = JsonNode.Parse(File.ReadAllText(file))?["tool"];
        var version = tool?["version"]?.GetValue<string>();
        var hash = tool?["sha256"]?.GetValue<string>();
        if (version != Kit.ToolVersion || hash == null || hash == Kit.ToolHash) return null;
        return $"{folder}/ was generated by a tool {version} whose content differs from this one (sha256 {hash[..12]}..., this one {Kit.ToolHash[..12]}...): restore the released tool from .config/dotnet-tools.json";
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

    /// <summary>
    /// The guard lines (CORE005, or a code of the configuration's): every public name of the copy under each retired
    /// prefix (unless a retired line names it), the kit's spelling of a property renamed with "refuse", and the
    /// configuration's own retired names. The old spelling is written with a character reference, so the copy never
    /// spells it; a name a CI may export is refused only when its value is not the environment's.
    /// </summary>
    /// <summary>The names the configuration retires, each with its new name (null: removed) and its code.</summary>
    internal static List<(string Old, string? New, bool Item, string? Code, string? Note)> RetiredNames(Config config, Inventory inventory)
    {
        var pp = config.PropertyPrefix;
        var list = new List<(string Old, string? New, bool Item, string? Code, string? Note)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string old, string? now, bool item, string? code, string? note = null) { if (seen.Add(old)) list.Add((old, now, item, code, note)); }
        foreach (var r in config.Retired)
            Add(r.Old, r.New, r.IsItem || r.New != null && inventory.Items.ContainsKey(r.New), r.Code, r.Note);
        var renamedFrom = config.Renames.ToDictionary(r => r.NewName, r => pp + r.Name);
        foreach (var prefix in config.RetiredPrefixes)
            foreach (var (name, item) in inventory.Properties.Keys.Select(n => (n, false)).Concat(inventory.Items.Keys.Select(n => (n, true))).OrderBy(x => x.Item1, StringComparer.Ordinal))
            {
                var bare = (renamedFrom.TryGetValue(name, out var kitName) ? kitName : name)[pp.Length..];
                Add(prefix.Prefix + bare, name, item, prefix.Code);
            }
        foreach (var r in config.Renames.Where(r => config.RefusedRenames.Contains(r.Name)))
            if (inventory.Properties.ContainsKey(r.NewName) || inventory.Items.ContainsKey(r.NewName))
                Add(pp + r.Name, r.NewName, inventory.Items.ContainsKey(r.NewName), null);
        return list;
    }

    /// <summary>A retired name that the copy's own files set stops every build of every repository, so generate refuses it.</summary>
    static void RefuseRetiredNamesTheSdkSets(Config config, Inventory inventory, IReadOnlyList<string> files)
    {
        var set = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var (name, item, line) in Inventory.Sets(text))
                set.TryAdd((item ? "@" : "") + name, $"{Path.GetFileName(Path.GetDirectoryName(file))}/{Path.GetFileName(file)}:{line}");
        }
        var problems = new List<string>();
        var pp = config.PropertyPrefix;
        foreach (var r in RetiredNames(config, inventory))
        {
            if (!set.TryGetValue((r.Item ? "@" : "") + r.Old, out var where)) continue;
            var bare = r.Old.StartsWith(pp, StringComparison.OrdinalIgnoreCase)
                ? inventory.Properties.Keys.Concat(inventory.Items.Keys).FirstOrDefault(n => n.Equals(r.Old, StringComparison.OrdinalIgnoreCase))?[pp.Length..] : null;
            problems.Add($"retired {r.Old}: the generated SDK sets it itself ({where}), so every build would stop with the message for it; "
                + (bare != null ? $"add 'rename {bare} {r.New ?? "<new name>"}', which gives the SDK's setting another name, or delete the retired line" : "delete the retired line"));
        }
        if (problems.Count > 0) throw new ConfigException(string.Join("\n", problems));
    }

    /// <summary>The public names of a generated copy, read from its Sdk/ folder in the package layout (Layout.View).</summary>
    internal static Inventory InventoryOf(string sdk, Config config) =>
        Inventory.Of(MsBuildFilePaths(sdk).Select(f => (Config.Normal(Path.GetRelativePath(Path.GetDirectoryName(sdk)!, f)), File.ReadAllText(f))), config.PropertyPrefix, config.CodePrefix);

    static (string Lines, List<string> Codes) Guard(Config config, Inventory inventory)
    {
        var pp = config.PropertyPrefix;
        var core005 = config.CodePrefix + "CORE005";
        var grouped = config.RetiredText.ContainsKey(core005) || config.RetiredPerName.Contains(core005);
        var sb = new StringBuilder();
        var codes = new List<string>();
        var firstOf = config.Retired.Where(r => r.First != null).GroupBy(r => r.Old).ToDictionary(g => g.Key, g => g.First().First!);
        static string Spell(string name) => "&#" + (int)name[0] + ";" + name[1..];
        foreach (var (old, retiredAs, item, given, note) in RetiredNames(config, inventory))
        {
            var now = retiredAs ?? "nothing: " + (note ?? "it was removed");
            var code = given ?? (grouped ? core005 : null);
            var spelled = Spell(old);
            var first = firstOf.GetValueOrDefault(old, old);
            var shown = first == old ? spelled : $"{spelled} ({Spell(first)})";
            var firstSpelled = Spell(first);
            var read = (item ? "@(" : "$(") + spelled + ")";
            var condition = $"'{read}'!=''";
            if (!item && config.RetiredEnvExempt.Contains(old))
                condition += $" and '{read}'!='$([System.Environment]::GetEnvironmentVariable(\"{spelled}\"))'";
            if (code != null && !codes.Contains(code)) codes.Add(code);
            sb.Append($"      <_{pp}RetiredNameSet{(code == null ? "" : "_" + code)} Include=\"{spelled}\" Now=\"{System.Security.SecurityElement.Escape(now)}\" Condition=\"{condition.Replace("\"", "&quot;")}\" Shown=\"{shown}\" First=\"{firstSpelled}\" Note=\"{System.Security.SecurityElement.Escape(note ?? retiredAs ?? "it was removed")}\" />\n");
        }
        return (sb.ToString(), codes);
    }

    /// <summary>
    /// One Error per code of the configuration's, for its group of guard lines: the CORE005 wording unless the code has
    /// a retired-text of its own ({old}, {new}, {list}, {pairs}, {removed}: each as "name (what to do)", the spelling set
    /// first and the current one after it, {list:&lt;format&gt;} with %(Identity), %(Shown), %(Now), %(Note)), one error listing the names unless the code is
    /// retired-per-name.
    /// </summary>
    static string GuardErrors(string coreTargets, Config config, List<string> codes)
    {
        var pp = config.PropertyPrefix;
        var m = Regex.Match(coreTargets, @"    <Error Condition=""'@\(_" + Regex.Escape(pp) + @"RetiredNameSet\)'!=''"" Code=""[^""]+""(?<rest>.*?)/>\r?\n", RegexOptions.Singleline);
        if (!m.Success) return "";
        var sb = new StringBuilder();
        foreach (var code in codes)
        {
            var set = $"_{pp}RetiredNameSet_{code}";
            var rest = m.Groups["rest"].Value.Replace($"@(_{pp}RetiredNameSet->", $"@({set}->").Replace($"@(_{pp}RetiredNameSet-&gt;", $"@({set}-&gt;");
            rest = Regex.Replace(rest, @"HelpLink=""\$\(" + Regex.Escape(pp) + @"CodesHelpBaseUrl\)#[a-z0-9]+""", $"HelpLink=\"$({pp}CodesHelpBaseUrl)#{code.ToLowerInvariant()}\"");
            var perName = config.RetiredPerName.Contains(code);
            string? text = config.RetiredText.TryGetValue(code, out var t) ? t : perName
                ? "{old} is set, but this SDK no longer reads it: set {new} instead, with the same value, where {old} is set (csproj, Directory.Build.props/.targets, -p: or an environment variable). This check cannot be switched off."
                : null;
            if (text != null)
            {
                var xml = System.Security.SecurityElement.Escape(text)!.Replace("\\n", "%0A")
                    .Replace("{old}", $"%({set}.Identity)").Replace("{new}", $"%({set}.Now)")
                    .Replace("{list}", $"@({set}->'%(Identity)', ', ')").Replace("{pairs}", $"@({set}->'%(Identity) is now %(Now)', '; ')")
                    .Replace("{removed}", $"@({set}->'%(Shown) (%(Note))', ', ')");
                xml = Regex.Replace(xml, @"\{list:(?<f>[^}|]*)(?:\|(?<s>[^}]*))?\}", m => $"@({set}->'{m.Groups["f"].Value}', '{(m.Groups["s"].Success ? m.Groups["s"].Value : ", ")}')");
                rest = Regex.Replace(rest, @"Text=""[^""]*""", _ => $"Text=\"{xml}\"");
            }
            sb.Append($"    <Error Condition=\"'@({set})'!=''\" Code=\"{code}\"{rest}/>\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// The folders the configuration retires and the earlier names of the repository folder (CORE006, or each line's
    /// own code): one error per folder still there, or only while the new one is missing; the line's text, else the
    /// kit's (kit.checks). Lines with one code and one text share one error, whose condition is any of theirs.
    /// </summary>
    static string RetiredFolders(Kit kit, Config config)
    {
        var pp = config.PropertyPrefix;
        var errors = new List<(string Code, string Text, List<string> Conditions)>();
        foreach (var (g, local) in config.RetiredFolders.Select(g => (g, false)).Concat(config.OldLocalFolders.Select(g => (g, true))))
        {
            var c = g.Code ?? config.CodePrefix + "CORE006";
            var oldPath = $"$({pp}SlnFileDirectory){g.Old}/";
            var newPath = $"$({pp}SlnFileDirectory){g.New}/";
            string Fill(string t) => t.Replace("{old-path}", oldPath).Replace("{new-path}", newPath).Replace("{old}", g.Old).Replace("{new}", g.New);
            var text = g.Text != null ? Checks.Xml(Fill(g.Text))
                : Checks.Xml(Checks.Names(Fill(Checks.Message(kit.Checks.Find("CORE006", local ? "local" : "retired")!, config.HelpUrl.Length > 0)), kit, config));
            var condition = $"Exists('$({pp}SlnFileDirectory){g.Old}')" + (g.WhenNewMissing ? $" AND !Exists('$({pp}SlnFileDirectory){g.New}')" : "")
                + (local && g.New.EndsWith("/.local", StringComparison.Ordinal) ? $" AND '$(_{pp}TemplatesDefaulted)'=='true'" : "");
            var same = errors.FindIndex(e => e.Code == c && e.Text == text);
            if (same >= 0) errors[same].Conditions.Add(condition);
            else errors.Add((c, text, [condition]));
        }
        var sb = new StringBuilder();
        foreach (var (code, text, conditions) in errors)
        {
            var condition = conditions.Count == 1 ? conditions[0] : string.Join(" OR ", conditions.Select(x => $"({x})"));
            sb.Append($"    <Error Condition=\"{condition}\" Code=\"{code}\" HelpLink=\"$({pp}CodesHelpBaseUrl)#{code.ToLowerInvariant()}\"\n");
            sb.Append($"           File=\"$(MSBuildProjectFullPath)\" ContinueOnError=\"ErrorAndContinue\" Text=\"{text}\" />\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Every guard error reports, and the last one that fires stops the build: ErrorAndContinue while a later guard
    /// will fire too, ErrorAndStop for the last. The conditions are chained from the last error back to the first.
    /// </summary>
    static void GuardOrder(string coreTargets, string pp) => Rewrite(coreTargets, text =>
    {
        var target = Regex.Match(text, $@"<Target Name=""_{Regex.Escape(pp)}ValidateGuards"">(?<body>.*?)</Target>", RegexOptions.Singleline);
        if (!target.Success) return text;
        var body = target.Groups["body"].Value;
        var errors = Regex.Matches(body, @"<Error Condition=""(?<c>[^""]*)""(?:[^""/>]|""[^""]*"")*/>", RegexOptions.Singleline).ToList();
        var chain = new StringBuilder();
        if (errors.Count > 0)
        {
            chain.Append("    <PropertyGroup>\n");
            for (var i = errors.Count - 1; i >= 0; i--)
            {
                var later = i == errors.Count - 1 ? "false" : $"'$(_{pp}GuardLater_{i + 1})'=='true' OR ({errors[i + 1].Groups["c"].Value})";
                chain.Append($"      <_{pp}GuardLater_{i} Condition=\"{later}\">true</_{pp}GuardLater_{i}>\n");
                chain.Append($"      <_{pp}GuardContinue_{i}>ErrorAndStop</_{pp}GuardContinue_{i}>\n");
                chain.Append($"      <_{pp}GuardContinue_{i} Condition=\"'$(_{pp}GuardLater_{i})'=='true'\">ErrorAndContinue</_{pp}GuardContinue_{i}>\n");
            }
            chain.Append("    </PropertyGroup>\n");
        }
        var index = 0;
        var newBody = Regex.Replace(body, @"<Error Condition=""[^""]*""(?:[^""/>]|""[^""]*"")*/>", m =>
            Regex.Replace(m.Value, @"ContinueOnError=""[^""]*""", $"ContinueOnError=\"$(_{pp}GuardContinue_{index++})\""), RegexOptions.Singleline);
        newBody = Regex.Replace(newBody, @"^[ \t]*<!-- generator:guard-order -->\r?\n", chain.ToString(), RegexOptions.Multiline);
        return text[..target.Groups["body"].Index] + newBody + text[(target.Groups["body"].Index + target.Groups["body"].Length)..];
    });

    /// <summary>The catalog: one item per check the copy reports, from kit.checks (the variant the configuration picks).</summary>
    static string Catalog(Kit kit, Config config, Selection selection, Inventory inventory)
    {
        var pp = config.PropertyPrefix;
        var cp = config.CodePrefix;
        var codes = inventory.Codes.Select(c => (Code: c.Key, Module: Regex.Match(c.Value, @"msbuild/[^/]+\.(?<m>[A-Za-z0-9]+)/") is { Success: true } m ? m.Groups["m"].Value : "Core")).ToList();
        if (selection.Has("EF")) codes.AddRange(kit.Checks.All.Where(c => c.IsScript).Select(c => (cp + c.Code, "EF")));
        var sb = new StringBuilder();
        var own = OwnChecks.Raised(config);
        foreach (var (kitCode, now) in config.OwnChecks.OrderBy(c => c.Value, StringComparer.Ordinal))
            if (own.TryGetValue(cp + now, out var raised) && codes.All(c => c.Code != cp + now))
            {
                var check = Docs.Writer.CheckOf(kit, config, kitCode)!;
                codes.Add((cp + now, kit.Checks.Families.First(f => f.Name == check.Family).Module));
            }
        foreach (var (code, module) in codes.Distinct().OrderBy(c => c.Item1, StringComparer.Ordinal))
        {
            var companys = config.OwnChecks.FirstOrDefault(c => cp + c.Value == code).Key;
            var check = code.StartsWith(cp, StringComparison.Ordinal) ? Docs.Writer.CheckOf(kit, config, companys ?? code[cp.Length..]) : null;
            // The company's check has a severity and a fix of its own; the fix is in its message.
            if (companys != null && own.TryGetValue(code, out var company)) check = check! with { Severity = company.Kind == "Error" ? "error" : "warning", Fix = "", Silence = company.Kind == "Error" ? "none" : "nowarn" };
            var title = Checks.Names(check?.Title ?? "A name or folder the configuration retired", kit, config).Replace("`", "");
            var fix = check == null ? "" : Checks.Names(check.Fix, kit, config).Replace("%24", "$");
            static string Literal(string v) => v.Replace("%", "%25").Replace("$", "%24").Replace("@", "%40").Replace(";", "%3B").Replace("*", "%2A").Replace("?", "%3F");
            title = Literal(title);
            fix = Literal(fix);
            sb.Append($"    <{pp}Diagnostic Include=\"{code}\" Severity=\"{check?.Severity ?? "error"}\" Module=\"{module}\" Title=\"{Checks.Xml(title)}\" HelpLink=\"$({pp}CodesHelpBaseUrl)#{code.ToLowerInvariant()}\" Silence=\"{Checks.Names(check?.Silence ?? "none", kit, config)}\" Fix=\"{Checks.Xml(fix)}\" />\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// The EF scripts refuse init folders of earlier layouts: .toolkit/.init/, the kit's before 11.0 (spelled in two
    /// pieces, so the copy holds no name of the kit), and the .init/ of each old-local-folder and retired-folder line.
    /// </summary>
    static string OldInitFolders(Kit kit, Config config)
    {
        var stem = kit.RetiredPropertyPrefix.TrimEnd('_').ToLowerInvariant();
        var list = new List<string> { "'.toolkit/.init'", $"('.' + '{stem[..1]}' + '{stem[1..]}/.init')" };
        foreach (var g in config.OldLocalFolders)
            list.Add(g.Old.EndsWith("/.init", StringComparison.Ordinal) ? $"'{g.Old}'" : g.Old.Contains('/') ? "" : $"'{g.Old}/.init'");
        foreach (var g in config.RetiredFolders.Where(g => g.New == config.LocalFolder + "/.init")) list.Add($"'{g.Old}'");
        return "$efOldInitFolders = @(" + string.Join(", ", list.Where(x => x.Length > 0).Distinct()) + ")";
    }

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

    /// <summary>Core.BuildOnlyPackages with the configuration's package list in place of the kit's.</summary>
    static void BuildOnlyPackages(Config config, string coreTargets) => Rewrite(coreTargets, text =>
    {
        var m = Regex.Match(text, @"(  <!-- Build-time-only packages[^\n]*\n  <ItemGroup>\r?\n)(?<items>.*?)(  </ItemGroup>)", RegexOptions.Singleline);
        if (!m.Success) throw new CannotException("Core.targets: no Build-time-only packages ItemGroup for build-only-packages (is Core.BuildOnlyPackages out?)");
        var kitItems = Regex.Matches(m.Groups["items"].Value, @"    <PackageReference Update=""(?<id>[^""]+)"">.*?</PackageReference>\r?\n", RegexOptions.Singleline)
            .ToDictionary(x => x.Groups["id"].Value, x => x.Value, StringComparer.OrdinalIgnoreCase);
        var items = string.Concat(config.BuildOnlyPackages!.Select(id => kitItems.TryGetValue(id, out var kept) ? kept :
            $"    <PackageReference Update=\"{id}\">\n      <PrivateAssets>all</PrivateAssets>\n    </PackageReference>\n"));
        return text[..m.Groups["items"].Index] + items + text[(m.Groups["items"].Index + m.Groups["items"].Length)..];
    });

    /// <summary>The old part switches the configuration refuses (CORE007), each naming its module or why it is gone.</summary>
    static string OldParts(Kit kit, Config config, Selection selection)
    {
        var pp = config.PropertyPrefix;
        var all = config.OldPartSwitches.Contains("all");
        foreach (var part in config.OldPartSwitches.Where(p => p != "all"))
            if (kit.OldParts.All(x => x.Part != part))
                throw new ConfigException($"old-part-switches {part}: no such part; parts: all {string.Join(" ", kit.OldParts.Select(x => x.Part))}");
        var sb = new StringBuilder();
        foreach (var (part, module, why) in kit.OldParts.Where(x => all || config.OldPartSwitches.Contains(x.Part)))
        {
            if (module != null && Selection.Vendors.Contains(module) && !selection.Has(module)) continue;
            var name = pp + "Part_" + part;
            if (config.Renames.Any(r => r.NewName == name)) continue;
            var now = module == null ? "nothing: " + why : selection.Has(module) ? CopyName(config, "Module_" + module) : $"nothing: this SDK leaves the {module} module out";
            sb.Append($"      <_{pp}OldPartSwitch Include=\"{name}\" Now=\"{now}\" Condition=\"'$({name})'!=''\" />\n");
        }
        return sb.ToString();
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
    /// The Microsoft module's lists as the configuration has them: each listed id moves to its list (or joins it), or,
    /// with microsoft-lists replace, the configuration's ids are the only ones.
    /// </summary>
    static void MicrosoftLists(Config config, string file) => Rewrite(file, text =>
    {
        var pp = config.PropertyPrefix;
        var version = new Dictionary<string, string>
        {
            ["framework"] = $"_{pp}MicrosoftPackagesVersion", ["runtime"] = $"_{pp}MicrosoftRuntimePackagesVersion",
            ["new10"] = $"_{pp}MicrosoftNew10PackagesVersion", ["no11"] = $"_{pp}MicrosoftNo11PackagesVersion",
        };
        var line = new Regex(@"^    <PackageVersion Include=""(?<id>[^""]+)"" Version=""\$\((?<v>[^)]+)\)"" ControlledBy=""(?<c>[^""]+)""[^/]*/>\r?\n", RegexOptions.Multiline);
        var pin = new Dictionary<string, string>
        {
            ["framework"] = $"{pp}MicrosoftPackagesVersion", ["runtime"] = $"{pp}MicrosoftRuntimePackagesVersion",
            ["new10"] = $"{pp}MicrosoftRuntimePackagesVersion", ["no11"] = $"{pp}MicrosoftPackagesVersion",
        };
        var all = line.Matches(text).ToList();
        if (all.Count == 0) throw new CannotException("Microsoft.targets: no PackageVersion lines for the microsoft lists");
        var controlled = all[0].Groups["c"].Value;
        string Item(string id, string list) => $"    <PackageVersion Include=\"{id}\" Version=\"$({version[list]})\" ControlledBy=\"{controlled}\" VersionProperty=\"{pin[list]}\" />\n";
        var start = all[0].Index;
        var end = all[^1].Index + all[^1].Length;
        var items = new List<(string Id, string Text)>();
        if (!config.MicrosoftReplace)
            foreach (var m in all) items.Add((m.Groups["id"].Value, m.Value));
        foreach (var (list, id) in config.MicrosoftLists)
        {
            var at = items.FindIndex(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) items[at] = (items[at].Id, Item(items[at].Id, list));
            else items.Add((id, Item(id, list)));
        }
        var head = text[..start];
        if (config.PackageVersionsAlways)
        {
            const string central = " AND '$(ManagePackageVersionsCentrally)'=='true'";
            if (!head.Contains(central, StringComparison.Ordinal)) throw new CannotException("Microsoft.targets: package-versions always finds no central package management condition");
            head = head.Replace(central, "");
        }
        return head + string.Concat(items.Select(x => x.Text)) + text[end..];
    });

    static void WriteFamilies(Config config, string file)
    {
        var pp = config.PropertyPrefix;
        var sb = new StringBuilder();
        sb.Append("<Project>\n\n");
        sb.Append($"  <!-- Implicit package families, generated from {Path.GetFileName(config.File)}: every package of a family gets a central PackageVersion\n");
        sb.Append("       at the family's version property; a family without a default applies once a repository sets its property.\n");
        sb.Append(config.PackageVersionsAlways
            ? "       NuGet reads the items under central package management only; package-versions always writes them for every project. -->\n"
            : "       Central package management only: without it, a PackageReference carries its own version. -->\n");
        var withDefault = config.Families.Where(f => f.DefaultVersion != null).ToList();
        if (withDefault.Count > 0)
        {
            sb.Append("  <PropertyGroup>\n");
            foreach (var f in withDefault)
                sb.Append($"    <{f.VersionProperty} Condition=\"'$({f.VersionProperty})'==''\">{f.DefaultVersion}</{f.VersionProperty}>\n");
            sb.Append("  </PropertyGroup>\n");
        }
        foreach (var f in config.Families)
        {
            sb.Append($"\n  <ItemGroup Condition=\"'$({pp}ImplicitPackageVersions)'=='True' {(config.PackageVersionsAlways ? "" : "AND '$(ManagePackageVersionsCentrally)'=='true' ")}AND '$({f.VersionProperty})'!=''\">\n");
            foreach (var id in config.FamilyPackages[f.Name])
                sb.Append($"    <PackageVersion Include=\"{id}\" Version=\"$({f.VersionProperty})\" ControlledBy=\"{config.Prefix}.Families\" VersionProperty=\"{f.VersionProperty}\" />\n");
            sb.Append("  </ItemGroup>\n");
        }
        sb.Append("\n</Project>\n");
        File.WriteAllText(file, sb.ToString());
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
        if (config.CustomHooks != null)
        {
            var exclude = Layout.HooksExcluded(config) is { Count: > 0 } x ? $" Exclude=\"{string.Join(";", x.Select(f => "../" + f))}\"" : "";
            company.Append($"    <None Include=\"../{config.CustomHooks}/**\"{exclude} Pack=\"true\" PackagePath=\"Sdk/custom/{config.CustomHooks}/\" />\n");
        }
        else
            foreach (var (source, to) in Layout.CompanyFiles(config).Where(c => c.PackagePath.StartsWith("Sdk/custom/", StringComparison.Ordinal)))
                company.Append($"    <None Include=\"../{source}\" Pack=\"true\" PackagePath=\"{to[..(to.LastIndexOf('/') + 1)]}\" />\n");
        if (config.Icon != null) company.Append($"    <None Include=\"../{Config.Normal(config.Icon)}\" Pack=\"true\" PackagePath=\"Sdk/res/\" />\n");
        var readmeName = config.Readme != null ? Path.GetFileName(config.Readme) : "README.md";
        var root = new List<string> { config.Readme != null ? "../" + Config.Normal(config.Readme) : "README.md" };
        if (config.KeepNotice) root.Add("THIRD-PARTY-NOTICES.txt");
        using (var w = new StreamWriter(Path.Combine(stage, "modules.txt")) { NewLine = "\n" })
        {
            w.WriteLine($"# The modules of {id}: <name> <required|default|optional>; the switch is {config.PropertyPrefix}Module_<name>.");
            foreach (var m in selection.Kept)
                w.WriteLine($"{m.Name} {selection.Modules[m.Name] switch { "on" => "default", "off" => "optional", var s => s }}");
            w.WriteLine("# Its features: feature <Module>.<Feature>.");
            foreach (var f in kit.Features.Where(f => selection.FeaturesIn.Contains(f.Name))) w.WriteLine($"feature {f.Name}");
        }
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
        if (config.PackingFiles) File.WriteAllText(Path.Combine(stage, "pack.sh"), $$"""
#!/bin/sh
# Builds <out>/{{id}}.<version>.nupkg (default out: the folder above {{config.GeneratedFolder}}/, dist/).
# Usage: sh {{config.GeneratedFolder}}/pack.sh <version> [out-dir]
set -eu

[ $# -ge 1 ] || { echo "usage: sh {{config.GeneratedFolder}}/pack.sh <version> [out-dir]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")" && pwd)
out="${2:-$here/../dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)

obj=$(mktemp -d)
trap 'rm -rf "$obj"' EXIT INT TERM
file="$out/{{id}}.${version%%+*}.nupkg"
rm -f "$file"
dotnet pack "$here/{{id}}.csproj" -nologo -c Release "-p:Version=$version" -o "$out" \
  "-p:BaseIntermediateOutputPath=$obj/obj/" "-p:BaseOutputPath=$obj/bin/" >&2
[ -f "$file" ] || { echo "pack: no package produced" >&2; exit 1; }
echo "$file"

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

    /// <summary>The output holds no marker, no module left out, no other CI vendor and (a copy) no name of the kit.</summary>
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
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                    // A retired name is an old name the copy refuses, not a part of that vendor.
                    if (lines[i].Contains(vendor, StringComparison.OrdinalIgnoreCase) && !lines[i].Contains($"_{config.PropertyPrefix}RetiredNameSet", StringComparison.Ordinal))
                        problems.Add($"{config.GeneratedFolder}/{rel}:{i + 1}: names {vendor}, a CI vendor this copy leaves out: {lines[i].Trim()}");
            }
        if (problems.Count > 0) throw new CannotException(string.Join(Environment.NewLine, problems));
        if (!own)
        {
            var found = Scan.Find(stage, kit.OwnNames(), strict: !config.KeepNotice).ToList();
            if (found.Count > 0)
                throw new CannotException("the kit's names are left in the output:" + Environment.NewLine + string.Join(Environment.NewLine, found.Select(f => $"  {config.GeneratedFolder}/{f}")));
        }
    }

    static void WriteGenerated(Kit kit, Config config, Selection selection, string stage)
    {
        JsonArray Arr(IEnumerable<string> xs) => new(xs.Select(x => (JsonNode?)x).ToArray());
        var json = new JsonObject
        {
            ["format"] = 4,
            ["tool"] = new JsonObject { ["version"] = Kit.ToolVersion, ["sha256"] = Kit.ToolHash, ["build"] = Kit.ToolIsRelease ? "release" : "local: not a released tool, so this output cannot be reproduced from a release" },
            ["kit"] = new JsonObject { ["version"] = kit.Version, ["describe"] = kit.Describe, ["commit"] = kit.Commit, ["dirty"] = kit.Dirty },
            ["configuration"] = new JsonObject { ["file"] = Path.GetFileName(config.File), ["version"] = config.ConfigVersion, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(config.Bytes)) },
            ["packageId"] = config.PackageId,
            ["notice"] = config.KeepNotice ? "keep" : "omit",
            ["ci"] = Arr(config.Ci),
            ["modules"] = new JsonObject
            {
                ["on"] = Arr(kit.Modules.Where(m => selection.Modules[m.Name] is "on" or "required").Select(m => m.Name)),
                ["off"] = Arr(kit.Modules.Where(m => selection.Modules[m.Name] == "off").Select(m => m.Name)),
                ["out"] = Arr(kit.Modules.Where(m => selection.Modules[m.Name] == "out" && !Selection.Vendors.Contains(m.Name)).Select(m => m.Name)),
            },
            ["featuresOut"] = Arr(kit.Features.Where(f => !selection.FeaturesIn.Contains(f.Name) && selection.Has(f.Module)).Select(f => f.Name)),
            ["families"] = Arr(config.Families.Select(f => f.Name)),
        };
        foreach (var (key, value) in GeneratedFolder.Fields(config).Reverse()) json.Insert(0, key, value);
        File.WriteAllText(Path.Combine(stage, "GENERATED.json"), json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n") + "\n");
    }
}
