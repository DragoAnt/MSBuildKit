using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A configuration error: the message names the line or key at fault.</summary>
internal sealed class ConfigException(string message) : Exception(message);

/// <summary>The configuration, a YAML file (YamlLines).
internal sealed class Config
{
    static readonly string[] SingleKeys =
        ["sdk", "prefix", "property-prefix", "code-prefix", "help-url", "docs-url", "readme", "notice", "generated-folder", "local-folder", "tests-csproj-switch", "team"];

    static readonly string[] ListKeys = ["ci", "module", "feature", "rename"];

    public required string File { get; init; }
    public required string Directory { get; init; }
    public required string Prefix { get; init; }
    public string PackageId => Prefix + ".Sdk";
    public required string PropertyPrefix { get; init; }
    public required string CodePrefix { get; init; }
    public string HelpUrl { get; init; } = "";
    public string? Readme { get; init; }
    public bool KeepNotice { get; init; } = true;
    public required IReadOnlyList<string> Ci { get; init; }
    public required IReadOnlyDictionary<string, string> Modules { get; init; }
    public required IReadOnlyDictionary<string, string> Features { get; init; }
    public required IReadOnlyList<(string Name, string NewName)> Renames { get; init; }
    /// <summary>Every line of the configuration: its key, its value and where it stands.</summary>
    public required IReadOnlyList<(string Key, string Value, int Line)> Lines { get; init; }
    /// <summary>The folder beside the configuration the copy is generated into (generated-folder).</summary>
    public string GeneratedFolder { get; init; } = Tool.GeneratedFolder.Default;
    public string GeneratedPath => System.IO.Path.Combine(Directory, GeneratedFolder);
    /// <summary>The folder at a consumer repository's root that holds what the repository customizes (.local/, .init/).</summary>
    public string LocalFolder { get; init; } = ".msbuild";
    /// <summary>docs-url: the root of the SDK's docs site; help-url defaults to its codes.html.</summary>
    public string DocsRoot { get; init; } = "";
    /// <summary>help-url is the codes.html of docs-url, so the copy writes the address once.</summary>
    public bool HelpFromDocs { get; init; }
    /// <summary>A csproj's own &lt;IsTestsProject&gt;: read in the props phase (read), or refused with TEST013 (refuse).</summary>
    public string TestsCsprojSwitch { get; init; } = "read";
    /// <summary>The team the SDK's own package is one of.</summary>
    public string Team { get; init; } = "";
    /// <summary>The docs site of the SDK, derived from help-url: its index page when help-url names codes.html.</summary>
    public string DocsUrl => DocsRoot.Length > 0 ? DocsRoot : HelpUrl.EndsWith("/codes.html", StringComparison.Ordinal) ? HelpUrl[..^"codes.html".Length] + "index.html"
        : HelpUrl.EndsWith("/reference/codes.md", StringComparison.Ordinal) ? HelpUrl[..^"reference/codes.md".Length] + "README.md" : HelpUrl;

    /// <summary>The company's values: a default of every repository, read by MSBuild and never by the generator.</summary>
    public string Values => System.IO.Path.Combine(CompanyFolder, "init.props");

    /// <summary>The folder of the company's own files (CustomFiles).</summary>
    public string CompanyFolder => System.IO.Path.Combine(Directory, "company");

    /// <summary>The icon of the SDK package and the default one of the packages built on it, when the file is there.</summary>
    public string Icon => System.IO.Path.Combine(CompanyFolder, "package.icon.png");

    public string FullPath(string relative) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Directory, relative));

    /// <summary>The content version a configuration pins, read before anything else of the file: only the content's tool knows the rest.</summary>
    public static string PinOf(string file)
    {
        if (!System.IO.File.Exists(file)) throw new ConfigException($"no configuration file '{file}'");
        return Exact(YamlLines.Read(file).FirstOrDefault(l => l.Key == "sdk").Value ?? "");
    }

    /// <summary>One exact version, SemVer 2.0 without build metadata: a pin that moves by itself would change a copy nobody changed.</summary>
    public static string Exact(string version) => Regex.IsMatch(version, SemVer + "$") ? version
        : throw new ConfigException($"'sdk' is one exact version of {Content.Package}, 'sdk: 11.0.0', not '{version}'");

    public const string SemVer = @"^(0|[1-9]\d*)(\.(0|[1-9]\d*)){2}(-(0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(\.(0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*)?";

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
        var pp = Required("property-prefix");
        var cp = Required("code-prefix");
        var docsRoot = Get("docs-url").TrimEnd('/');
        var helpUrl = Get("help-url");
        var helpFromDocs = helpUrl.Length == 0 && docsRoot.Length > 0;
        if (helpFromDocs) helpUrl = docsRoot + "/codes.html";
        var notice = Get("notice");

        if (prefix.Length > 0 && !Regex.IsMatch(prefix, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$"))
            errors.Add($"prefix '{prefix}': letters, digits, '_' and '.' only");
        if (pp.Length > 0 && !Regex.IsMatch(pp, "^[A-Za-z][A-Za-z0-9_]*_$"))
            errors.Add($"property-prefix '{pp}': a letter, then letters, digits or '_', ending with '_'");
        if (cp.Length > 0 && !Regex.IsMatch(cp, "^[A-Z][A-Z0-9]*$"))
            errors.Add($"code-prefix '{cp}': upper-case letters and digits, starting with a letter");
        if (helpUrl.Length > 0 && !Regex.IsMatch(helpUrl, "^https?://[^ \"<>&#']+$"))
            errors.Add($"help-url '{helpUrl}': an http(s) URL without spaces, quotes, '&', '<', '>' or '#'");
        if (notice is not ("" or "keep" or "omit"))
            errors.Add($"notice '{notice}': keep (the MIT licence requires it in every copy) or omit");

        var vendors = lists["ci"].Select(v => v.Value).ToList();
        if (vendors.Count == 0) errors.Add("'ci' is required");
        if (vendors is ["none"]) vendors.Clear();
        else
            foreach (var v in vendors)
                if (v is not ("github" or "gitlab") || vendors.Count(x => x == v) > 1)
                    errors.Add($"ci '{string.Join(", ", vendors)}': github, gitlab (one or both, the first on by default) or none");

        var readme = Get("readme");
        CheckInside(readme, "readme", errors);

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

        var localFolder = Get("local-folder");
        if (localFolder.Length == 0) localFolder = ".msbuild";
        else if (!Regex.IsMatch(localFolder, @"^\.?[A-Za-z0-9_][A-Za-z0-9_.-]*$")) errors.Add($"local-folder '{localFolder}': one folder name at the repository root, '.msbuild'");
        if (docsRoot.Length > 0 && !Regex.IsMatch(docsRoot, "^https?://[^ \"<>&']+$")) errors.Add($"docs-url '{docsRoot}': an http(s) URL");
        var testsSwitch = Get("tests-csproj-switch");
        if (testsSwitch.Length == 0) testsSwitch = "read";
        if (testsSwitch is not ("read" or "refuse")) errors.Add($"tests-csproj-switch '{testsSwitch}': read or refuse");

        var team = Get("team");
        if (!Regex.IsMatch(team, "^[A-Za-z0-9._-]*$")) errors.Add($"team '{team}': letters, digits and . _ - only");

        var generatedFolder = Get("generated-folder");
        if (generatedFolder.Length == 0) generatedFolder = Tool.GeneratedFolder.Default;
        if (Tool.GeneratedFolder.Problem(generatedFolder, [Normal(readme).Split('/')[0], System.IO.Path.GetFileName(full), System.IO.Path.GetFileName(LockFile.PathOf(full))], localFolder) is { } problem) errors.Add(problem);

        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));

        var config = new Config
        {
            File = full, Directory = dir, Prefix = prefix,
            PropertyPrefix = pp, CodePrefix = cp, HelpUrl = helpUrl, HelpFromDocs = helpFromDocs, Readme = readme.Length > 0 ? readme : null,
            KeepNotice = notice != "omit", Ci = vendors, Modules = modules, Features = features,
            Renames = renames, GeneratedFolder = generatedFolder, LocalFolder = localFolder,
            DocsRoot = docsRoot, TestsCsprojSwitch = testsSwitch, Team = team,
            Lines = all,
        };
        if (checkFiles) config.CheckFiles();
        return config;
    }

    static void CheckInside(string path, string key, List<string> errors)
    {
        if (System.IO.Path.IsPathRooted(path) || path.Contains(':') || path.Split('/', '\\').Contains(".."))
            errors.Add($"{key} '{path}': a path inside the configuration's folder, relative to it");
    }

    void CheckFiles()
    {
        if (CustomFiles.CaseProblems(this).ToList() is { Count: > 0 } names) throw new ConfigException(string.Join(Environment.NewLine, names));
        if (Readme != null && !System.IO.File.Exists(FullPath(Readme))) throw new ConfigException($"readme {Readme}: no such file");
        if (System.IO.File.Exists(Icon) && !System.IO.File.ReadAllBytes(Icon).AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) throw new ConfigException("company/package.icon.png: not a PNG file");
    }

    public static string Normal(string path)
    {
        var p = path.Replace('\\', '/');
        while (p.StartsWith("./", StringComparison.Ordinal)) p = p[2..];
        return p;
    }
}
