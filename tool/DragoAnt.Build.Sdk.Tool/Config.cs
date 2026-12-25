using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A configuration error: the message names the line or key at fault.</summary>
internal sealed class ConfigException(string message) : Exception(message);

/// <summary>The configuration, a YAML file (YamlLines).
internal sealed class Config
{
    static readonly string[] SingleKeys =
        ["prefix", "manufacturer", "full-manufacturer", "property-prefix", "code-prefix", "help-url", "license", "icon", "readme", "package-props", "notice",
         "copyright", "ci-host", "build-number", "package-url", "package-description", "package-tags", "generated-folder", "local-folder",
         "local-folder-readme", "deferred-version", "tests-csproj-switch", "docs-url", "owner-defaults", "warnings-as-errors", "packable", "stable-branches", "version-strategy", "package-versions"];

    static readonly string[] ListKeys = ["ci", "module", "feature", "rename"];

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
    public required IReadOnlyList<(string Name, string NewName)> Renames { get; init; }
    /// <summary>package-versions always: the Microsoft lists are PackageVersion items without central package management too.</summary>
    public bool PackageVersionsAlways { get; init; }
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
    static readonly string[] Strategies = ["ReleaseTag", "SemVer", "SemVer4", "DateBased", "VersionTag", "Manual"];
    /// <summary>Every line of the configuration: its key, its value and where it stands.</summary>
    public required IReadOnlyList<(string Key, string Value, int Line)> Lines { get; init; }
    /// <summary>The default Copyright of the packages built on the SDK (empty: "Copyright (c) year full-manufacturer").</summary>
    public string Copyright { get; init; } = "";
    /// <summary>The host of a self-hosted CI for Source Link (GitLab), when the CI's variables do not name it.</summary>
    public string CiHost { get; init; } = "";
    /// <summary>The CI number a build number is taken from: counter (per project, the default) or id (instance-wide).</summary>
    public string BuildNumber { get; init; } = "counter";
    public string PackageUrl { get; init; } = "";
    public string PackageDescription { get; init; } = "";
    public string PackageTags { get; init; } = "";
    /// <summary>The folder beside the configuration the copy is generated into (generated-folder).</summary>
    public string GeneratedFolder { get; init; } = Tool.GeneratedFolder.Default;
    public string GeneratedPath => System.IO.Path.Combine(Directory, GeneratedFolder);
    /// <summary>The folder at a consumer repository's root that holds what the repository customizes (.local/, .init/).</summary>
    public string LocalFolder { get; init; } = ".msbuild";
    /// <summary>A company file whose text is the repository folder's README ({docs-url}, {package}, {folder}).</summary>
    public string? LocalFolderReadme { get; init; }
    /// <summary>docs-url: the root of the SDK's docs site; help-url defaults to its codes.html.</summary>
    public string DocsRoot { get; init; } = "";
    /// <summary>A deferred build packs a placeholder version until its run number comes (run-number), or VersionPrefix (version-prefix).</summary>
    public string DeferredVersion { get; init; } = "run-number";
    /// <summary>A csproj's own &lt;IsTestsProject&gt;: read in the props phase (read), or refused with TEST013 (refuse).</summary>
    public string TestsCsprojSwitch { get; init; } = "read";
    /// <summary>package-url ci: the SDK package's URLs, branch and commit come from the packing CI run.</summary>
    public bool PackageUrlFromCi => PackageUrl == "ci";
    /// <summary>The docs site of the SDK, derived from help-url: its index page when help-url names codes.html.</summary>
    public string DocsUrl => DocsRoot.Length > 0 ? DocsRoot : HelpUrl.EndsWith("/codes.html", StringComparison.Ordinal) ? HelpUrl[..^"codes.html".Length] + "index.html"
        : HelpUrl.EndsWith("/reference/codes.md", StringComparison.Ordinal) ? HelpUrl[..^"reference/codes.md".Length] + "README.md" : HelpUrl;

    /// <summary>The folder of the company's own files (CustomFiles).</summary>
    public string CompanyFolder => System.IO.Path.Combine(Directory, "company");

    public string FullPath(string relative) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Directory, relative));

    public static Config Load(string file, bool checkFiles = true)
    {
        var full = System.IO.Path.GetFullPath(file);
        if (!System.IO.File.Exists(full)) throw new ConfigException($"no configuration file '{file}'");
        // The name as the folder has it: Windows opens SDK.CONF for sdk.yml.
        full = System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(full)!).FirstOrDefault(f => f == full)
            ?? System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(full)!).FirstOrDefault(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase)) ?? full;
        // The generated CI and the scripts write the name as it is.
        if (!Regex.IsMatch(System.IO.Path.GetFileName(full), @"^[A-Za-z0-9_.-]+$")) throw new ConfigException($"{System.IO.Path.GetFileName(full)}: name the configuration with letters, digits and . _ - only");
        var dir = System.IO.Path.GetDirectoryName(full)!;
        var single = new Dictionary<string, (string Value, int Line)>();
        var lists = ListKeys.ToDictionary(k => k, _ => new List<(string Value, int Line)>());
        var errors = new List<string>();
        var all = new List<(string Key, string Value, int Line)>();
        foreach (var (key, value, line) in YamlLines.Read(full))
        {
            all.Add((key, value, line));
            if (SingleKeys.Contains(key))
            {
                if (!single.TryAdd(key, (value, line))) errors.Add($"line {line}: '{key}' is set more than once");
            }
            else if (lists.TryGetValue(key, out var list)) list.Add((value, line));
            else errors.Add($"line {line}: unknown key '{key}'; the keys are: {string.Join(" ", SingleKeys.Concat(ListKeys))}");
        }

        string Get(string key) => single.TryGetValue(key, out var v) ? v.Value : "";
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

        var vendors = lists["ci"].Select(v => v.Value).ToList();
        if (vendors.Count == 0) errors.Add("'ci' is required");
        if (vendors is ["none"]) vendors.Clear();
        else
            foreach (var v in vendors)
                if (v is not ("github" or "gitlab") || vendors.Count(x => x == v) > 1)
                    errors.Add($"ci '{string.Join(", ", vendors)}': github, gitlab (one or both, the first on by default) or none");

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

        var renames = new List<(string, string)>();
        foreach (var (v, line) in lists["rename"])
        {
            var p = v.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2 || !Regex.IsMatch(p[0], "^[A-Za-z][A-Za-z0-9_]*$") || !Regex.IsMatch(p[1], "^[A-Za-z_][A-Za-z0-9_]*$"))
            { errors.Add($"line {line}: rename <name without the prefix> <new full name>"); continue; }
            if (renames.Any(r => r.Item1 == p[0])) errors.Add($"line {line}: rename {p[0]} twice");
            renames.Add((p[0], p[1]));
        }

        var packageVersions = Get("package-versions");
        if (packageVersions is not ("" or "always" or "central")) errors.Add($"package-versions {packageVersions}: always or central");

        var buildNumber = Get("build-number");
        if (buildNumber.Length == 0) buildNumber = "counter";
        if (buildNumber is not ("counter" or "id")) errors.Add($"build-number '{buildNumber}': counter (the project's pipeline or run number) or id (the instance-wide id)");
        var localFolder = Get("local-folder");
        if (localFolder.Length == 0) localFolder = ".msbuild";
        else if (!Regex.IsMatch(localFolder, @"^\.?[A-Za-z0-9_][A-Za-z0-9_.-]*$")) errors.Add($"local-folder '{localFolder}': one folder name at the repository root, '.msbuild'");
        var ciHost = Get("ci-host");
        if (ciHost.Length > 0 && !Regex.IsMatch(ciHost, "^[A-Za-z0-9.-]+(:[0-9]+)?$")) errors.Add($"ci-host '{ciHost}': a host name");
        var packageUrl = Get("package-url");
        if (packageUrl.Length > 0 && packageUrl != "ci" && !Regex.IsMatch(packageUrl, "^https?://[^ \"<>&']+$")) errors.Add($"package-url '{packageUrl}': an http(s) URL, or ci");
        if (packageUrl == "ci" && vendors.Count == 0) errors.Add("package-url ci: the configuration names no CI vendor (ci)");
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

        var generatedFolder = Get("generated-folder");
        if (generatedFolder.Length == 0) generatedFolder = Tool.GeneratedFolder.Default;
        {
            var used = new[] { icon, readme, packageProps, folderReadme }.OfType<string>()
                .Select(Normal).Where(p => p.Contains('/')).Select(p => p.Split('/')[0])
                .Append(System.IO.Path.GetFileName(full)).Append(System.IO.Path.GetFileName(LockFile.PathOf(full)));
            if (Tool.GeneratedFolder.Problem(generatedFolder, used, localFolder) is { } problem) errors.Add(problem);
        }

        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));

        var config = new Config
        {
            File = full, Directory = dir, Prefix = prefix, Manufacturer = manufacturer, FullManufacturer = fullManufacturer,
            PropertyPrefix = pp, CodePrefix = cp, HelpUrl = helpUrl, License = license, Icon = icon, Readme = readme,
            PackageProps = packageProps, KeepNotice = notice != "omit", Ci = vendors, Modules = modules, Features = features,
            Renames = renames, 
            PackageVersionsAlways = packageVersions == "always",
            Copyright = Get("copyright"), CiHost = ciHost, BuildNumber = buildNumber, PackageUrl = packageUrl,
            PackageDescription = Get("package-description"), PackageTags = Get("package-tags"),
            GeneratedFolder = generatedFolder, LocalFolder = localFolder,
            LocalFolderReadme = folderReadme.Length > 0 ? folderReadme : null, DeferredVersion = deferredVersion,
            DocsRoot = docsRoot, TestsCsprojSwitch = testsSwitch,
            Lines = all, OwnerDefaults = ownerDefaults != "none",
            WarningsAsErrors = warningsAsErrors == "unset" ? null : warningsAsErrors, Packable = packable, StableBranches = stableBranches, VersionStrategy = versionStrategy,
        };
        if (checkFiles) config.CheckFiles();
        return config;
    }

    static void CheckInside(string path, string key, List<string> errors)
    {
        if (System.IO.Path.IsPathRooted(path) || path.Contains(':') || path.Split('/', '\\').Contains(".."))
            errors.Add($"{key} '{path}': a path inside the configuration's folder, relative to it");
    }

    /// <summary>Every listed file exists, and every file of the company folder is listed.</summary>
    void CheckFiles()
    {
        var errors = new List<string>();
        void Need(string? path, string what)
        {
            if (path == null) return;
            if (!System.IO.File.Exists(FullPath(path))) errors.Add($"{what} {path}: no such file");
        }
        Need(LocalFolderReadme, "local-folder-readme");
        Need(Icon, "icon");
        Need(Readme, "readme");
        Need(PackageProps, "package-props");
        if (Icon != null && System.IO.File.Exists(FullPath(Icon)))
        {
            var head = System.IO.File.ReadAllBytes(FullPath(Icon)).Take(8).ToArray();
            if (!head.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) errors.Add($"icon {Icon}: not a PNG file");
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
