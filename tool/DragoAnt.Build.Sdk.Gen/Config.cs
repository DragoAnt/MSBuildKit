using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>A configuration error: the message names the line or key at fault.</summary>
internal sealed class ConfigException(string message) : Exception(message);

internal sealed record CustomFile(string Hook, string Path, int Line);

internal sealed record Family(string Name, string VersionProperty, string? DefaultVersion);

/// <summary>A retired name: its new name (null: removed, nothing replaces it) and the code that reports it (null: CORE005).</summary>
internal sealed record RetiredName(string Old, string? New, string? Code, string? Note = null, string? First = null, bool IsItem = false);

/// <summary>A folder a repository had before: its new place, the code, whether it fires only while the new one is missing, its text.</summary>
internal sealed record FolderGuard(string Old, string New, string? Code, bool WhenNewMissing, string? Text);

internal sealed record RetiredPrefix(string Prefix, string? Code);

/// <summary>One configuration file: "&lt;key&gt; &lt;value&gt;" per line, '#' starts a comment; or the same keys as YAML (YamlLines).</summary>
internal sealed class Config
{
    public static readonly string[] Hooks = ["props-before", "props-after", "targets-before", "targets-after"];

    static readonly string[] SingleKeys =
        ["prefix", "manufacturer", "full-manufacturer", "property-prefix", "code-prefix", "help-url", "license", "icon", "readme", "package-props", "notice", "ci",
         "copyright", "ci-host", "build-number", "package-url", "package-description", "package-tags", "generated-folder", "local-folder",
         "local-folder-readme", "deferred-version", "tests-csproj-switch", "docs-url", "deferred-text", "config-version", "custom-hooks", "owner-defaults", "warnings-as-errors", "packable", "stable-branches", "version-strategy", "package-versions", "packing-files"];

    static readonly string[] ListKeys = ["module", "feature", "family", "family-packages", "rename", "retired", "retired-prefix", "retired-env-exempt", "retired-text", "retired-per-name", "own-check", "old-part-switches", "custom", "resource", "custom-private", "microsoft", "microsoft-lists", "build-only-packages", "retired-folder", "old-local-folder", "docs-page", "verify", "deferred-variable", "rename-target"];

    public required string File { get; init; }
    public required string Directory { get; init; }
    public required string Prefix { get; init; }
    public string PackageId => Prefix + ".Sdk";
    public required string Manufacturer { get; init; }
    public required string FullManufacturer { get; init; }
    public required string PropertyPrefix { get; init; }
    public required string CodePrefix { get; init; }
    public string HelpUrl { get; init; } = "";
    public string License { get; init; } = "";
    public string? Icon { get; init; }
    public string? Readme { get; init; }
    public string? PackageProps { get; init; }
    public bool KeepNotice { get; init; } = true;
    public required IReadOnlyList<string> Ci { get; init; }
    public required IReadOnlyDictionary<string, string> Modules { get; init; }
    public required IReadOnlyDictionary<string, string> Features { get; init; }
    public required IReadOnlyList<Family> Families { get; init; }
    public required IReadOnlyDictionary<string, List<string>> FamilyPackages { get; init; }
    public required IReadOnlyList<(string Name, string NewName)> Renames { get; init; }
    public required IReadOnlyList<RetiredName> Retired { get; init; }
    /// <summary>Old property prefixes: a public name set under one of them stops the build (CORE005, or its own code).</summary>
    public required IReadOnlyList<RetiredPrefix> RetiredPrefixes { get; init; }
    /// <summary>Old names a CI may still export: refused when set, but not when the value is the environment's.</summary>
    public required IReadOnlySet<string> RetiredEnvExempt { get; init; }
    /// <summary>A group's own message, by code: {old} and {new} for one error per name, {list} for one error per code.</summary>
    public required IReadOnlyDictionary<string, string> RetiredText { get; init; }
    /// <summary>The codes whose group reports one error per name instead of one listing them.</summary>
    public required IReadOnlySet<string> RetiredPerName { get; init; }
    /// <summary>The kit's checks a company file raises instead (own-check), each with the code it raises, both without the code prefix: they leave the copy.</summary>
    public required IReadOnlyDictionary<string, string> OwnChecks { get; init; }
    /// <summary>package-versions always: the families and the Microsoft lists are PackageVersion items without central package management too.</summary>
    public bool PackageVersionsAlways { get; init; }
    /// <summary>Renamed kit properties whose kit spelling under the copy's prefix is refused (rename ... refuse).</summary>
    public required IReadOnlySet<string> RefusedRenames { get; init; }
    /// <summary>The sub-namespace of the SDK's private names a custom file may define: _&lt;property prefix&gt;&lt;this&gt;...</summary>
    public string? CustomPrivate { get; init; }
    /// <summary>Microsoft module package ids moved into a list (framework, runtime, new10, no11), in order.</summary>
    public required IReadOnlyList<(string List, string Id)> MicrosoftLists { get; init; }
    /// <summary>True: the configuration's lists replace the module's instead of moving ids between them.</summary>
    public bool MicrosoftReplace { get; init; }
    /// <summary>The old part switches to refuse (CORE007): part names, or "all".</summary>
    public required IReadOnlyList<string> OldPartSwitches { get; init; }
    public required IReadOnlyList<CustomFile> Custom { get; init; }
    public required IReadOnlyList<string> Resources { get; init; }
    /// <summary>custom-hooks: the folder whose four hook files (Layout.HookFiles) the SDK imports when present; the company imports the rest from them.</summary>
    public string? CustomHooks { get; init; }
    /// <summary>owner-defaults none: the SDK gives the packages built on it no name, copyright, licence or icon of its owner.</summary>
    public bool OwnerDefaults { get; init; } = true;
    /// <summary>The default TreatWarningsAsErrors of a repository: true unless the configuration says false or unset (null).</summary>
    public string? WarningsAsErrors { get; init; } = "true";
    /// <summary>The default IsPackable of a project: false unless the configuration says true.</summary>
    public string Packable { get; init; } = "false";
    /// <summary>The branches whose builds are stable versions, a regular expression (empty: the kit's, main).</summary>
    public string StableBranches { get; init; } = "";
    /// <summary>The default version strategy (empty: the kit's, ReleaseTag).</summary>
    public string VersionStrategy { get; init; } = "";
    /// <summary>The keys the configuration writes, whatever their value.</summary>
    public IReadOnlySet<string> Written { get; init; } = new HashSet<string>();
    static readonly string[] Strategies = ["ReleaseTag", "SemVer", "SemVer4", "DateBased", "VersionTag", "Manual"];
    /// <summary>The version of the configuration's keys it was written for (config-version; none: 1).</summary>
    public int ConfigVersion { get; init; } = 1;
    /// <summary>Every line of the configuration: its key, its value and where it stands.</summary>
    public required IReadOnlyList<(string Key, string Value, int Line)> Lines { get; init; }
    /// <summary>A line as this configuration writes it.</summary>
    public string Spell(string key, string value) => YamlLines.Is(File) ? $"{key}: {value}" : $"{key} {value}";
    /// <summary>The default Copyright of the packages built on the SDK (empty: "Copyright (c) year full-manufacturer").</summary>
    public string Copyright { get; init; } = "";
    /// <summary>The host of a self-hosted CI for Source Link (GitLab), when the CI's variables do not name it.</summary>
    public string CiHost { get; init; } = "";
    /// <summary>The CI number a build number is taken from: counter (per project, the default) or id (instance-wide).</summary>
    public string BuildNumber { get; init; } = "counter";
    public string PackageUrl { get; init; } = "";
    public string PackageDescription { get; init; } = "";
    public string PackageTags { get; init; } = "";
    /// <summary>The packages Core.BuildOnlyPackages keeps from the consumers of a package (null: the kit's list).</summary>
    public IReadOnlyList<string>? BuildOnlyPackages { get; init; }
    /// <summary>Folders the repositories had before, the folder that replaced them, and the code that reports one.</summary>
    public required IReadOnlyList<FolderGuard> RetiredFolders { get; init; }
    /// <summary>The folder beside the configuration the copy is generated into (generated-folder).</summary>
    public string GeneratedFolder { get; init; } = Gen.GeneratedFolder.Default;
    public string GeneratedPath => System.IO.Path.Combine(Directory, GeneratedFolder);
    /// <summary>packing-files out: no ci/ and no pack.sh, for a company whose own CI packs the project.</summary>
    public bool PackingFiles { get; init; } = true;
    /// <summary>The folder at a consumer repository's root that holds what the repository customizes (.local/, .init/).</summary>
    public string LocalFolder { get; init; } = ".msbuild";
    /// <summary>A company file whose text is the repository folder's README ({docs-url}, {package}, {folder}).</summary>
    public string? LocalFolderReadme { get; init; }
    /// <summary>The properties or CI variables whose value true marks a deferred build, beside &lt;prefix&gt;DeferredVersion.</summary>
    public IReadOnlyList<string> DeferredVariables { get; init; } = [];
    /// <summary>The VER008 message of the copy ({prefix}, {version}, {project}), else the kit's.</summary>
    public string DeferredText { get; init; } = "";
    /// <summary>Targets of the copy under names of the company's own: the copy's name to the new one.</summary>
    public IReadOnlyList<(string Name, string NewName)> TargetRenames { get; init; } = [];
    /// <summary>The name a target of the kit has in this copy.</summary>
    public string TargetName(string name) => TargetRenames.FirstOrDefault(t => t.Name == name).NewName ?? name;
    /// <summary>docs-url: the root of the SDK's docs site; help-url defaults to its codes.html.</summary>
    public string DocsRoot { get; init; } = "";
    /// <summary>A deferred build packs a placeholder version until its run number comes (run-number), or VersionPrefix (version-prefix).</summary>
    public string DeferredVersion { get; init; } = "run-number";
    /// <summary>A csproj's own &lt;IsTestsProject&gt;: read in the props phase (read), or refused with TEST013 (refuse).</summary>
    public string TestsCsprojSwitch { get; init; } = "read";
    /// <summary>package-url ci: the SDK package's URLs, branch and commit come from the packing CI run.</summary>
    public bool PackageUrlFromCi => PackageUrl == "ci";
    /// <summary>Earlier names of that folder: a repository with one and not the new one fails (CORE006, or the code).</summary>
    public required IReadOnlyList<FolderGuard> OldLocalFolders { get; init; }
    /// <summary>The docs site of the SDK, derived from help-url: its index page when help-url names codes.html.</summary>
    public string DocsUrl => DocsRoot.Length > 0 ? DocsRoot : HelpUrl.EndsWith("/codes.html", StringComparison.Ordinal) ? HelpUrl[..^"codes.html".Length] + "index.html"
        : HelpUrl.EndsWith("/reference/codes.md", StringComparison.Ordinal) ? HelpUrl[..^"reference/codes.md".Length] + "README.md" : HelpUrl;
    public required IReadOnlyList<string> DocsPages { get; init; }
    public required IReadOnlyList<string> VerifyChecks { get; init; }

    /// <summary>The folder of the company's own files: every file in it is listed by the configuration.</summary>
    public string CompanyFolder => System.IO.Path.Combine(Directory, "company");

    public string FullPath(string relative) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Directory, relative));

    public static Config Load(string file, bool checkFiles = true)
    {
        var full = System.IO.Path.GetFullPath(file);
        if (!System.IO.File.Exists(full)) throw new ConfigException($"no configuration file '{file}'");
        // The name as the folder has it: Windows opens SDK.CONF for sdk.conf.
        full = System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(full)!).FirstOrDefault(f => f == full)
            ?? System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(full)!).FirstOrDefault(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase)) ?? full;
        if (Regex.IsMatch(System.IO.File.ReadAllText(full), @"\r(?!\n)")) throw new ConfigException($"{System.IO.Path.GetFileName(full)}: a carriage return without a line feed; save the file with LF or CRLF line ends");
        // The generated CI and the scripts write the name as it is.
        if (!Regex.IsMatch(System.IO.Path.GetFileName(full), @"^[A-Za-z0-9_.-]+$")) throw new ConfigException($"{System.IO.Path.GetFileName(full)}: name the configuration with letters, digits and . _ - only");
        var dir = System.IO.Path.GetDirectoryName(full)!;
        var single = new Dictionary<string, (string Value, int Line)>();
        var lists = ListKeys.ToDictionary(k => k, _ => new List<(string Value, int Line)>());
        var errors = new List<string>();
        var all = new List<(string Key, string Value, int Line)>();
        foreach (var (key, value, line) in YamlLines.Is(full) ? YamlLines.Read(System.IO.File.ReadAllLines(full), errors) : PlainLines(System.IO.File.ReadAllLines(full)))
        {
            all.Add((key, value, line));
            if (ConfigHistory.Removed(key) is { } gone)
                errors.Add($"line {line}: {gone}");
            else if (SingleKeys.Contains(key))
            {
                if (!single.TryAdd(key, (value, line))) errors.Add($"line {line}: '{key}' is set more than once");
            }
            else if (lists.TryGetValue(key, out var list)) list.Add((value, line));
            else errors.Add($"line {line}: unknown key '{key}'; the keys are: {string.Join(" ", SingleKeys.Concat(ListKeys))}");
        }

        string Get(string key) => single.TryGetValue(key, out var v) ? v.Value : "";
        var configVersion = 1;
        if (Get("config-version") is { Length: > 0 } cv)
        {
            if (!int.TryParse(cv, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out configVersion) || configVersion < 1)
                errors.Add($"config-version '{cv}': a whole number from 1; this tool writes {ConfigHistory.Current}");
            else if (configVersion > ConfigHistory.Current)
                errors.Add($"config-version {configVersion}: this configuration is for a newer tool (this one knows up to {ConfigHistory.Current}); update the tool in .config/dotnet-tools.json");
        }
        errors.AddRange(ConfigHistory.Changed(configVersion, all));
        string Required(string key)
        {
            var v = Get(key);
            if (v.Length == 0) errors.Add($"'{key}' is required");
            return v;
        }

        var prefix = Required("prefix");
        var manufacturer = Required("manufacturer");
        var fullManufacturer = Get("full-manufacturer");
        if (fullManufacturer.Length == 0) fullManufacturer = manufacturer;
        var pp = Required("property-prefix");
        var cp = Required("code-prefix");
        var ci = Required("ci");
        var helpUrl = Get("help-url");
        if (helpUrl.Length == 0 && Get("docs-url").Length > 0) helpUrl = Get("docs-url").TrimEnd('/') + "/codes.html";
        var license = Get("license");
        var notice = Get("notice");

        if (prefix.Length > 0 && !Regex.IsMatch(prefix, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$"))
            errors.Add($"prefix '{prefix}': letters, digits, '_' and '.' only");
        foreach (var m in new[] { manufacturer, fullManufacturer })
            if (m.Length > 0 && !Regex.IsMatch(m, @"^[A-Za-z0-9][A-Za-z0-9 .,()-]*$"))
                errors.Add($"manufacturer '{m}': letters, digits, spaces and . , ( ) - only");
        if (pp.Length > 0 && !Regex.IsMatch(pp, "^[A-Za-z][A-Za-z0-9_]*_$"))
            errors.Add($"property-prefix '{pp}': a letter, then letters, digits or '_', ending with '_'");
        if (cp.Length > 0 && !Regex.IsMatch(cp, "^[A-Z][A-Z0-9]*$"))
            errors.Add($"code-prefix '{cp}': upper-case letters and digits, starting with a letter");
        if (helpUrl.Length > 0 && !Regex.IsMatch(helpUrl, "^https?://[^ \"<>&#']+$"))
            errors.Add($"help-url '{helpUrl}': an http(s) URL without spaces, quotes, '&', '<', '>' or '#'");
        if (license.Length > 0 && !Regex.IsMatch(license, @"^[A-Za-z0-9.+-]+( (AND|OR|WITH) [A-Za-z0-9.+-]+)*$"))
            errors.Add($"license '{license}': an SPDX license expression");
        if (notice is not ("" or "keep" or "omit"))
            errors.Add($"notice '{notice}': keep (the MIT licence requires it in every copy) or omit");

        var vendors = ci.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (vendors is ["none"]) vendors.Clear();
        else if (ci.Length > 0)
            foreach (var v in vendors)
                if (v is not ("github" or "gitlab") || vendors.Count(x => x == v) > 1)
                    errors.Add($"ci '{ci}': github, gitlab (one or both, the first on by default) or none");

        string? PathOf(string key)
        {
            var v = Get(key);
            if (v.Length == 0) return null;
            CheckInside(v, key, errors);
            return v;
        }

        var icon = PathOf("icon");
        var readme = PathOf("readme");
        var packageProps = PathOf("package-props");

        var modules = new Dictionary<string, string>();
        foreach (var (v, line) in lists["module"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2 || p[1] is not ("on" or "off" or "out")) { errors.Add($"line {line}: module <name> on|off|out"); continue; }
            if (!modules.TryAdd(p[0], p[1])) errors.Add($"line {line}: module {p[0]} is listed twice");
        }

        var features = new Dictionary<string, string>();
        foreach (var (v, line) in lists["feature"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2 || p[1] is not ("in" or "out")) { errors.Add($"line {line}: feature <Module>.<Feature> in|out"); continue; }
            if (!features.TryAdd(p[0], p[1])) errors.Add($"line {line}: feature {p[0]} is listed twice");
        }

        var families = new List<Family>();
        foreach (var (v, line) in lists["family"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length is < 2 or > 3) { errors.Add($"line {line}: family <Name> <version property> [<default version>]"); continue; }
            if (!Regex.IsMatch(p[0], "^[A-Za-z][A-Za-z0-9]*$")) errors.Add($"line {line}: family {p[0]}: letters and digits only");
            if (!Regex.IsMatch(p[1], "^[A-Za-z_][A-Za-z0-9_]*$")) errors.Add($"line {line}: family {p[0]}: the version property {p[1]} is not a property name");
            if (p.Length == 3 && !Regex.IsMatch(p[2], @"^([0-9][0-9A-Za-z.+-]*|\$\([A-Za-z_][A-Za-z0-9_]*\))$"))
                errors.Add($"line {line}: family {p[0]}: the default {p[2]} is neither a version nor $(Property)");
            if (families.Any(f => f.Name == p[0])) errors.Add($"line {line}: family {p[0]} is listed twice");
            families.Add(new Family(p[0], p[1], p.Length == 3 ? p[2] : null));
        }

        var familyPackages = new Dictionary<string, List<string>>();
        var seenPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (v, line) in lists["family-packages"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2) { errors.Add($"line {line}: family-packages {v}: no package ids"); continue; }
            if (families.All(f => f.Name != p[0])) errors.Add($"line {line}: family-packages {p[0]}: no such family");
            var ids = familyPackages.TryGetValue(p[0], out var l) ? l : familyPackages[p[0]] = [];
            foreach (var id in p.Skip(1))
            {
                if (!Regex.IsMatch(id, "^[A-Za-z0-9_][A-Za-z0-9_.-]*$")) errors.Add($"line {line}: {id} is not a package id");
                if (!seenPackages.Add(id)) errors.Add($"line {line}: package {id} is in two families");
                ids.Add(id);
            }
        }
        foreach (var f in families.Where(f => !familyPackages.ContainsKey(f.Name)))
            errors.Add($"family {f.Name}: no family-packages line");

        var renames = new List<(string, string)>();
        var refusedRenames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (v, line) in lists["rename"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length is < 2 or > 3 || p.Length == 3 && p[2] != "refuse" || !Regex.IsMatch(p[0], "^[A-Za-z][A-Za-z0-9_]*$") || !Regex.IsMatch(p[1], "^[A-Za-z_][A-Za-z0-9_]*$"))
            { errors.Add($"line {line}: rename <name without the prefix> <new full name> [refuse]"); continue; }
            if (renames.Any(r => r.Item1 == p[0])) errors.Add($"line {line}: rename {p[0]} twice");
            renames.Add((p[0], p[1]));
            if (p.Length == 3) refusedRenames.Add(p[0]);
        }

        string CodeOk(string code, int line)
        {
            if (!Regex.IsMatch(code, "^" + Regex.Escape(cp) + "[A-Z]+[0-9]{3}$")) errors.Add($"line {line}: code {code}: {cp}<FAMILY><nnn>");
            return code;
        }
        var retired = new List<RetiredName>();
        foreach (var (v, line) in lists["retired"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToArray();
            var item = p.Length > 0 && p[0].StartsWith('@');
            var olds = p.Length > 0 ? p[0].TrimStart('@').Split('|').Select(Decode).ToArray() : [];
            var now = p.Length > 1 ? Decode(p[1]) : "";
            var withNote = now == "-" && p.Length > 3;
            if (p.Length < 2 || p.Length > 3 && !withNote || olds.Any(o => !Regex.IsMatch(o, "^[A-Za-z_][A-Za-z0-9_]*$")) || now != "-" && !Regex.IsMatch(now, "^[A-Za-z_][A-Za-z0-9_]*$"))
            { errors.Add($"line {line}: retired <old full name>[|<other spelling>...] <new full name> [<code>], or retired <old> - [<code> <what to do instead>]"); continue; }
            var code = p.Length >= 3 ? CodeOk(p[2], line) : null;
            var note = withNote ? Decode(string.Join(' ', p.Skip(3))) : null;
            if (olds.Contains(now)) { errors.Add($"line {line}: retired {now}: the old and the new name are the same"); continue; }
            foreach (var old in olds) retired.Add(new RetiredName(old, now == "-" ? null : now, code, note, olds[0], item));
        }

        var retiredText = new Dictionary<string, string>();
        foreach (var (v, line) in lists["retired-text"])
        {
            var p = v.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2) { errors.Add($"line {line}: retired-text <code> <message>"); continue; }
            if (!retiredText.TryAdd(CodeOk(p[0], line), p[1])) errors.Add($"line {line}: retired-text {p[0]} twice");
        }
        var perName = new HashSet<string>();
        foreach (var (v, line) in lists["retired-per-name"])
            foreach (var c in v.Split(' ', StringSplitOptions.RemoveEmptyEntries)) perName.Add(CodeOk(c, line));
        var ownChecks = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (v, line) in lists["own-check"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var asOther = p.Length > 1 && p[1] == "as";
            if (p.Length == 0 || asOther && p.Length != 3) { errors.Add($"line {line}: own-check <code>..., or own-check <code> as <the code your file raises>"); continue; }
            var bad = p.Where((_, i) => !asOther || i != 1).Where(c => !Regex.IsMatch(c, "^" + Regex.Escape(cp) + "[A-Z]+[0-9]{3}$")).ToList();
            foreach (var c in bad) errors.Add($"line {line}: own-check {c}: a code of this SDK, {cp}<AREA><nnn>");
            if (bad.Count > 0) continue;
            foreach (var c in asOther ? p[..1] : p)
                if (!ownChecks.TryAdd(c[cp.Length..], (asOther ? p[2] : c)[cp.Length..])) errors.Add($"line {line}: own-check {c} twice");
        }
        var packageVersions = Get("package-versions");
        if (packageVersions is not ("" or "always" or "central")) errors.Add($"package-versions {packageVersions}: always or central");
        var packingFiles = Get("packing-files");
        if (packingFiles is not ("" or "on" or "out")) errors.Add($"packing-files {packingFiles}: on or out");

        var retiredPrefixes = new List<RetiredPrefix>();
        foreach (var (v, line) in lists["retired-prefix"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Decode).ToArray();
            if (p.Length is < 1 or > 2 || !Regex.IsMatch(p[0], "^[A-Za-z][A-Za-z0-9_]*_$")) { errors.Add($"line {line}: retired-prefix <old property prefix, ending with '_'> [<code>]"); continue; }
            if (p[0] == pp) { errors.Add($"line {line}: retired-prefix {p[0]} is this SDK's own prefix"); continue; }
            retiredPrefixes.Add(new RetiredPrefix(p[0], p.Length == 2 ? CodeOk(p[1], line) : null));
        }
        var envExempt = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (v, line) in lists["retired-env-exempt"])
            foreach (var en in v.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Decode))
            {
                if (!Regex.IsMatch(en, "^[A-Za-z_][A-Za-z0-9_]*$")) { errors.Add($"line {line}: retired-env-exempt <old full name>..."); continue; }
                envExempt.Add(en);
            }
        var oldParts = new List<string>();
        foreach (var (v, line) in lists["old-part-switches"])
            foreach (var part in v.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Regex.IsMatch(part, "^[A-Za-z][A-Za-z0-9_]*$")) { errors.Add($"line {line}: old-part-switches all, or part names"); continue; }
                oldParts.Add(part);
            }

        string? customPrivate = null;
        foreach (var (v, line) in lists["custom-private"])
        {
            if (customPrivate != null) { errors.Add($"line {line}: 'custom-private' is set more than once"); continue; }
            if (!Regex.IsMatch(v, "^[A-Za-z][A-Za-z0-9]*_$")) { errors.Add($"line {line}: custom-private <name>_: a letter, letters or digits, ending with '_'"); continue; }
            customPrivate = v;
        }

        var microsoft = new List<(string, string)>();
        foreach (var (v, line) in lists["microsoft"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2 || p[0] is not ("framework" or "runtime" or "new10" or "no11"))
            { errors.Add($"line {line}: microsoft framework|runtime|new10|no11 <package id>..."); continue; }
            foreach (var id in p.Skip(1))
            {
                if (!Regex.IsMatch(id, "^[A-Za-z0-9_][A-Za-z0-9_.-]*$")) errors.Add($"line {line}: {id} is not a package id");
                else if (microsoft.Any(m => string.Equals(m.Item2, id, StringComparison.OrdinalIgnoreCase))) errors.Add($"line {line}: package {id} is in two microsoft lists");
                else microsoft.Add((p[0], id));
            }
        }
        List<string>? buildOnly = null;
        foreach (var (v, line) in lists["build-only-packages"])
            foreach (var id in v.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Regex.IsMatch(id, "^[A-Za-z0-9_][A-Za-z0-9_.-]*$")) { errors.Add($"line {line}: {id} is not a package id"); continue; }
                (buildOnly ??= []).Add(id);
            }
        // The tail of a folder guard line: [<code>] [always|if-new-missing] [<text with {old} and {new}>].
        (string? Code, bool? WhenNewMissing, string? Text) GuardTail(string[] rest, int line)
        {
            var i = 0;
            string? code = null;
            bool? mode = null;
            if (i < rest.Length && Regex.IsMatch(rest[i], "^[A-Z][A-Z0-9]*[0-9]{3}$")) code = CodeOk(rest[i++], line);
            if (i < rest.Length && rest[i] is "always" or "if-new-missing") mode = rest[i++] == "if-new-missing";
            return (code, mode, i < rest.Length ? Decode(string.Join(' ', rest.Skip(i))) : null);
        }
        var folders = new List<FolderGuard>();
        foreach (var (v, line) in lists["retired-folder"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2 || p.Take(2).Any(f => !Regex.IsMatch(f, @"^[A-Za-z0-9_.][A-Za-z0-9_./-]*$") || f.Contains("..")))
            { errors.Add($"line {line}: retired-folder <old folder> <new folder> [<code>] [always|if-new-missing] [<text>], relative to the repository root"); continue; }
            var (code, mode, text) = GuardTail(p[2..], line);
            folders.Add(new FolderGuard(p[0].TrimEnd('/'), p[1].TrimEnd('/'), code, mode ?? false, text));
        }
        var docsPages = new List<string>();
        foreach (var (v, line) in lists["docs-page"])
        {
            if (!v.EndsWith(".md", StringComparison.Ordinal) || v.Contains(' ')) { errors.Add($"line {line}: docs-page <file>.md"); continue; }
            CheckInside(v, "docs-page", errors);
            docsPages.Add(v);
        }
        var verifyChecks = new List<string>();
        foreach (var (v, line) in lists["verify"])
        {
            if (!v.EndsWith(".sh", StringComparison.Ordinal) && !v.EndsWith(".ps1", StringComparison.Ordinal) || v.Contains(' '))
            { errors.Add($"line {line}: verify <file>.sh|<file>.ps1"); continue; }
            CheckInside(v, "verify", errors);
            verifyChecks.Add(v);
        }
        var buildNumber = Get("build-number");
        if (buildNumber.Length == 0) buildNumber = "counter";
        if (buildNumber is not ("counter" or "id")) errors.Add($"build-number '{buildNumber}': counter (the project's pipeline or run number) or id (the instance-wide id)");
        var localFolder = Get("local-folder");
        if (localFolder.Length == 0) localFolder = ".msbuild";
        else if (!Regex.IsMatch(localFolder, @"^\.?[A-Za-z0-9_][A-Za-z0-9_.-]*$")) errors.Add($"local-folder '{localFolder}': one folder name at the repository root, '.msbuild'");
        var oldLocal = new List<FolderGuard>();
        foreach (var (v, line) in lists["old-local-folder"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var m = p.Length < 1 ? Match.Empty : Regex.Match(p[0], @"^(?<f>\.?[A-Za-z0-9_][A-Za-z0-9_.-]*)(?<sub>/[A-Za-z0-9_.][A-Za-z0-9_.-]*)?/?$");
            if (!m.Success)
            { errors.Add($"line {line}: old-local-folder <folder name>[/<subfolder>] [<code>] [always|if-new-missing] [<text>]"); continue; }
            if (m.Groups["f"].Value == localFolder) { errors.Add($"line {line}: old-local-folder {p[0]} is the local-folder itself"); continue; }
            var (code, mode, text) = GuardTail(p[1..], line);
            oldLocal.Add(new FolderGuard(m.Groups["f"].Value + m.Groups["sub"].Value, localFolder + m.Groups["sub"].Value, code, mode ?? true, text));
        }
        var ciHost = Get("ci-host");
        if (ciHost.Length > 0 && !Regex.IsMatch(ciHost, "^[A-Za-z0-9.-]+(:[0-9]+)?$")) errors.Add($"ci-host '{ciHost}': a host name");
        var packageUrl = Get("package-url");
        if (packageUrl.Length > 0 && packageUrl != "ci" && !Regex.IsMatch(packageUrl, "^https?://[^ \"<>&']+$")) errors.Add($"package-url '{packageUrl}': an http(s) URL, or ci");
        if (packageUrl == "ci" && (Get("ci").Length == 0 || Get("ci") == "none")) errors.Add("package-url ci: the configuration names no CI vendor (ci)");
        var deferredVariables = new List<string>();
        foreach (var (v, line) in lists["deferred-variable"])
            foreach (var dv in v.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (!Regex.IsMatch(dv, "^[A-Za-z_][A-Za-z0-9_]*$")) errors.Add($"line {line}: deferred-variable {dv}: a property or variable name");
                else deferredVariables.Add(dv);
        var targetRenames = new List<(string, string)>();
        foreach (var (v, line) in lists["rename-target"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2 || p.Any(t => !Regex.IsMatch(t, "^[A-Za-z_][A-Za-z0-9_]*$"))) { errors.Add($"line {line}: rename-target <target of the copy> <new name>"); continue; }
            targetRenames.Add((p[0], p[1]));
        }
        var docsRoot = Get("docs-url");
        if (docsRoot.Length > 0 && !Regex.IsMatch(docsRoot, "^https?://[^ \"<>&']+$")) errors.Add($"docs-url '{docsRoot}': an http(s) URL");
        var deferredVersion = Get("deferred-version");
        if (deferredVersion.Length == 0) deferredVersion = "run-number";
        if (deferredVersion is not ("run-number" or "version-prefix")) errors.Add($"deferred-version '{deferredVersion}': run-number or version-prefix");
        var testsSwitch = Get("tests-csproj-switch");
        if (testsSwitch.Length == 0) testsSwitch = "read";
        if (testsSwitch is not ("read" or "refuse")) errors.Add($"tests-csproj-switch '{testsSwitch}': read or refuse");
        var folderReadme = Get("local-folder-readme");
        if (folderReadme.Length > 0) CheckInside(folderReadme, "local-folder-readme", errors);
        var microsoftReplace = false;
        foreach (var (v, line) in lists["microsoft-lists"])
        {
            if (v is "replace") microsoftReplace = true;
            else if (v is not "move") errors.Add($"line {line}: microsoft-lists move|replace");
        }

        var custom = new List<CustomFile>();
        foreach (var (v, line) in lists["custom"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2) { errors.Add($"line {line}: custom <hook> <file>, one file per line"); continue; }
            if (!Hooks.Contains(p[0])) { errors.Add($"line {line}: custom '{p[0]}': {string.Join(", ", Hooks)}"); continue; }
            if (!p[1].EndsWith(".props", StringComparison.Ordinal) && !p[1].EndsWith(".targets", StringComparison.Ordinal))
            { errors.Add($"line {line}: custom {p[1]}: a .props or .targets file (a resource is listed with 'resource')"); continue; }
            CheckInside(p[1], "custom", errors);
            custom.Add(new CustomFile(p[0], p[1], line));
        }
        var resources = new List<string>();
        foreach (var (v, line) in lists["resource"])
        {
            if (v.Contains(' ')) { errors.Add($"line {line}: resource <file>, one file per line"); continue; }
            CheckInside(v, "resource", errors);
            resources.Add(v);
        }
        foreach (var dup in custom.Select(c => c.Path).Concat(resources).GroupBy(x => x).Where(g => g.Count() > 1))
            errors.Add($"listed twice: {dup.Key}");
        var ownerDefaults = Get("owner-defaults");
        if (ownerDefaults is not ("" or "keep" or "none")) errors.Add($"owner-defaults '{ownerDefaults}': keep (the default) or none");
        if (ownerDefaults == "none" && Get("copyright").Length > 0) errors.Add("copyright is a default of the packages built on the SDK, and owner-defaults none gives them none; delete one of the two lines");
        string OneOf(string key, string byDefault, params string[] values)
        {
            var v = Get(key);
            if (v.Length > 0 && !values.Contains(v)) errors.Add($"{key} '{v}': one of {string.Join(", ", values)}");
            return v.Length > 0 ? v : byDefault;
        }
        var warningsAsErrors = OneOf("warnings-as-errors", "true", "true", "false", "unset");
        var packable = OneOf("packable", "false", "true", "false");
        var versionStrategy = OneOf("version-strategy", "", Strategies);
        var stableBranches = Get("stable-branches");
        try { _ = new Regex(stableBranches); }
        catch (ArgumentException e) { errors.Add($"stable-branches '{stableBranches}': not a regular expression ({e.Message})"); }
        var hooks = Get("custom-hooks").TrimEnd('/');
        if (hooks.Length > 0)
        {
            CheckInside(hooks, "custom-hooks", errors);
            if (custom.Count > 0 || resources.Count > 0)
                errors.Add($"custom-hooks {hooks} and custom/resource lines are two ways to register the company's files; keep one (the custom lines show the order in one file)");
        }

        var generatedFolder = Get("generated-folder");
        if (generatedFolder.Length == 0) generatedFolder = Gen.GeneratedFolder.Default;
        {
            var used = custom.Select(c => c.Path).Concat(resources).Concat(docsPages).Concat(verifyChecks).Concat(new[] { icon, readme, packageProps, folderReadme }.OfType<string>())
                .Select(Normal).Where(p => p.Contains('/')).Append(Normal(hooks)).Select(p => p.Split('/')[0])
                .Append(System.IO.Path.GetFileName(full)).Append(System.IO.Path.GetFileName(LockFile.PathOf(full)));
            if (Gen.GeneratedFolder.Problem(generatedFolder, used, localFolder) is { } problem) errors.Add(problem);
        }

        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));

        var config = new Config
        {
            File = full, Directory = dir, Prefix = prefix, Manufacturer = manufacturer, FullManufacturer = fullManufacturer,
            PropertyPrefix = pp, CodePrefix = cp, HelpUrl = helpUrl, License = license, Icon = icon, Readme = readme,
            PackageProps = packageProps, KeepNotice = notice != "omit", Ci = vendors, Modules = modules, Features = features,
            Families = families, FamilyPackages = familyPackages, Renames = renames, Retired = retired, RetiredPrefixes = retiredPrefixes,
            RetiredEnvExempt = envExempt, RetiredText = retiredText, RetiredPerName = perName, OwnChecks = ownChecks, PackageVersionsAlways = packageVersions == "always", PackingFiles = packingFiles != "out", RefusedRenames = refusedRenames, OldPartSwitches = oldParts, Custom = custom, CustomPrivate = customPrivate,
            MicrosoftLists = microsoft, MicrosoftReplace = microsoftReplace,
            Copyright = Get("copyright"), CiHost = ciHost, BuildNumber = buildNumber, PackageUrl = packageUrl,
            PackageDescription = Get("package-description"), PackageTags = Get("package-tags"), BuildOnlyPackages = buildOnly,
            RetiredFolders = folders, DocsPages = docsPages, VerifyChecks = verifyChecks, GeneratedFolder = generatedFolder, LocalFolder = localFolder, OldLocalFolders = oldLocal,
            LocalFolderReadme = folderReadme.Length > 0 ? folderReadme : null, DeferredVariables = deferredVariables, DeferredVersion = deferredVersion, DeferredText = Get("deferred-text"),
            TargetRenames = targetRenames, DocsRoot = docsRoot, TestsCsprojSwitch = testsSwitch,
            Resources = resources, Lines = all, CustomHooks = hooks.Length > 0 ? hooks : null, ConfigVersion = configVersion, OwnerDefaults = ownerDefaults != "none",
            WarningsAsErrors = warningsAsErrors == "unset" ? null : warningsAsErrors, Packable = packable, StableBranches = stableBranches, VersionStrategy = versionStrategy, Written = single.Keys.ToHashSet(),
        };
        if (checkFiles) config.CheckFiles();
        return config;
    }

    static IEnumerable<(string Key, string Value, int Line)> PlainLines(string[] text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var line = Regex.Replace(text[i], @"(^|\s)#.*$", "").Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[])[' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
            yield return (parts[0], parts.Length > 1 ? parts[1].Trim() : "", i + 1);
        }
    }

    /// <summary>A name written with XML character references (&amp;#77;Kit_), so a configuration need not spell it.</summary>
    internal static string Decode(string value) =>
        Regex.Replace(value, "&#(x[0-9A-Fa-f]+|[0-9]+);", m => char.ConvertFromUtf32(m.Groups[1].Value.StartsWith('x')
            ? Convert.ToInt32(m.Groups[1].Value[1..], 16) : int.Parse(m.Groups[1].Value)));

    static void CheckInside(string path, string key, List<string> errors)
    {
        if (System.IO.Path.IsPathRooted(path) || path.Contains(':') || path.Split('/', '\\').Contains(".."))
            errors.Add($"{key} '{path}': a path inside the configuration's folder, relative to it");
    }

    /// <summary>Every listed file exists, and every file of the company folder is listed.</summary>
    void CheckFiles()
    {
        var errors = new List<string>();
        var listed = new HashSet<string>(StringComparer.Ordinal);
        void Need(string? path, string what)
        {
            if (path == null) return;
            listed.Add(Normal(path));
            if (!System.IO.File.Exists(FullPath(path))) errors.Add($"{what} {path}: no such file");
        }
        foreach (var c in Custom) Need(c.Path, "custom");
        foreach (var r in Resources) Need(r, "resource");
        foreach (var d in DocsPages) Need(d, "docs-page");
        Need(LocalFolderReadme, "local-folder-readme");
        foreach (var v in VerifyChecks) Need(v, "verify");
        Need(Icon, "icon");
        Need(Readme, "readme");
        Need(PackageProps, "package-props");
        if (CustomHooks != null)
        {
            if (!System.IO.Directory.Exists(FullPath(CustomHooks))) errors.Add($"custom-hooks {CustomHooks}: no such folder");
            else
                foreach (var f in System.IO.Directory.EnumerateFiles(FullPath(CustomHooks), "*", SearchOption.AllDirectories))
                    listed.Add(Normal(System.IO.Path.GetRelativePath(Directory, f)));
        }
        if (Icon != null && System.IO.File.Exists(FullPath(Icon)))
        {
            var head = System.IO.File.ReadAllBytes(FullPath(Icon)).Take(8).ToArray();
            if (!head.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) errors.Add($"icon {Icon}: not a PNG file");
        }
        if (System.IO.Directory.Exists(CompanyFolder))
            foreach (var f in System.IO.Directory.EnumerateFiles(CompanyFolder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var rel = Normal(System.IO.Path.GetRelativePath(Directory, f));
                if (!listed.Contains(rel)) errors.Add($"{rel}: a file of the company folder the configuration does not list (custom, resource, icon, readme, package-props, or under custom-hooks)");
            }
        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));
    }

    public static string Normal(string path)
    {
        var p = path.Replace('\\', '/');
        while (p.StartsWith("./", StringComparison.Ordinal)) p = p[2..];
        return p;
    }
}
