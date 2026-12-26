using System.Net;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A check of the company's: an Error or Warning of its MSBuild files, or an error of its scripts, with the comment that says when it fires. Stays: why the kit's check of its code stays, or null.</summary>
internal sealed record CompanyCheck(string Kind, string File, string Text, string When, string? Stays);

/// <summary>
/// A check a company file raises: an Error or Warning with a code of the kit replaces the kit's check of that code, with
/// the company's own text, severity and condition, when a build can reach it: a hook file leads to its file, and nothing
/// around it is switched off with a condition of false. The kit's Error, Warning or check item leaves the copy, and so does a target that
/// holds nothing but such checks, so a company file may define a target of that name.
/// </summary>
internal static class OwnChecks
{
    static Regex Element(Config config) => new(@"[ \t]*" + Checks.Element(config) + @"(?<a>(?:[^""/>]|""[^""]*"")*)/>[ \t]*\r?\n?", RegexOptions.Singleline);
    static readonly Regex Target = new(@"(?:[ \t]*<!--(?:(?!-->).)*-->[ \t]*\r?\n)?[ \t]*<Target\b(?<a>(?:[^"">]|""[^""]*"")*)(?<!/)>(?<body>.*?)</Target>[ \t]*\r?\n?", RegexOptions.Singleline);

    /// <summary>Takes the replaced checks out of the staged copy. Returns a line per code, and per check or import that replaces none.</summary>
    public static List<string> Apply(Kit kit, Config config, string sdk)
    {
        var cp = config.CodePrefix;
        var element = Element(config);
        var raised = Raised(config, out var said);
        var taken = raised.Where(c => c.Value.Stays == null).Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        var lines = new SortedSet<string>(StringComparer.Ordinal);

        string? CodeOf(Match m) => Regex.Match(m.Groups["a"].Value, Checks.CodeAttribute + Regex.Escape(cp) + @"(?<c>[A-Z]+[0-9]{3})""") is { Success: true } c ? c.Groups["c"].Value : null;
        bool Own(Match m) => CodeOf(m) is { } c && taken.Contains(cp + c);
        var files = Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets").ToDictionary(f => f, File.ReadAllText);
        foreach (var file in files.Keys.ToList())
        {
            var text = files[file];
            foreach (var code in element.Matches(Inventory.StripComments(text)).Select(CodeOf).OfType<string>().Select(c => cp + c).Where(raised.ContainsKey))
                lines.Add(raised[code] is { Stays: { } why } c ? $"{code}: {c.File} raises it too, but {why}: the SDK's check stays" : $"{code}: {raised[code].File} raises it in place of the SDK");
            var now = Target.Replace(text, t => element.Matches(t.Value) is { Count: > 0 } checks && checks.All(Own) && OnlyChecks(t, files.Values) ? "" : t.Value);
            now = element.Replace(now, m => Own(m) ? "" : m.Value);
            if (now == text) continue;
            File.WriteAllText(file, files[file] = now);
        }
        return [.. lines, .. said];
    }

    /// <summary>The text without comments and without what a condition of false switches off, every position kept.</summary>
    static string Live(string text) => Regex.Replace(Inventory.StripComments(text), @"<(?<n>[A-Za-z]+)\b(?=(?:[^""'>]|""[^""]*""|'[^']*')*?\bCondition=(?:""\s*'?false'?\s*""|'\s*""?false""?\s*'))(?:[^""'>/]|/(?!>)|""[^""]*""|'[^']*')*(?:/>|>.*?</\k<n>\s*>)",
        m => Regex.Replace(m.Value, @"[^\n]", " "), RegexOptions.Singleline | RegexOptions.IgnoreCase);

    /// <summary>The company's MSBuild files some of them lead to, by an Import or (not with imports) an MSBuild task; an Import that leads to none is said.</summary>
    public static HashSet<string> Reached(Config config, string[] from, bool imports, List<string> said)
    {
        var all = CustomFiles.Files(config);
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var next = new Stack<string>(from.Select(h => "company/" + h).Where(all.Contains));
        while (next.TryPop(out var file))
        {
            if (!reached.Add(file)) continue;
            var text = Live(File.ReadAllText(config.FullPath(file)));
            var folder = Path.GetDirectoryName(config.FullPath(file))!;
            foreach (Match m in Regex.Matches(text, $@"<(?<k>Import{(imports ? "" : "|MSBuild")})\s(?:[^""'>]|""[^""]*""|'[^']*')*>"))
            {
                // An Import with Sdk is of another package; a relative path of a task is the project's, not this file's.
                if (Regex.IsMatch(m.Value, @"\sSdk=")) continue;
                foreach (var path in Regex.Match(m.Value, @"\sProjects?=(?:""(?<p>[^""]*)""|'(?<p>[^']*)')").Groups["p"].Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (m.Groups["k"].Value == "MSBuild" && !path.StartsWith("$(MSBuildThisFile", StringComparison.Ordinal)) continue;
                    var to = Config.Normal(Path.GetRelativePath(config.Directory, Path.GetFullPath(Path.Combine(folder, Config.Normal(path.Replace("$(MSBuildThisFileDirectory)", folder + "/").Replace("$(MSBuildThisFileFullPath)", config.FullPath(file)))))));
                    var pattern = new Regex("^" + Regex.Escape(to).Replace(@"\*\*/", "(.*/)?").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]") + "$");
                    var found = all.Where(f => pattern.IsMatch(f)).ToList();
                    found.ForEach(next.Push);
                    if (found.Count == 0 && m.Groups["k"].Value == "Import") said.Add($"{file}:{Inventory.LineOf(text, m.Index)}: Import {path} leads to no file of company/ the generator can name: a check behind it replaces none of the SDK's");
                }
            }
        }
        return reached;
    }

    /// <summary>
    /// True when the SDK loses nothing but the checks with the target: it runs no task that acts, no other target depends
    /// on it, no other target reads what only this one sets, and the generator writes nothing into it later.
    /// </summary>
    static bool OnlyChecks(Match target, IEnumerable<string> files)
    {
        if (target.Value.Contains("<!-- generator:", StringComparison.Ordinal)) return false;
        var body = Inventory.StripComments(target.Groups["body"].Value);
        var outsideGroups = Regex.Replace(body, @"<(PropertyGroup|ItemGroup)\b.*?</\1>", "", RegexOptions.Singleline);
        if (Regex.Matches(outsideGroups, @"<([A-Za-z]+)").Any(m => m.Groups[1].Value is not ("Error" or "Warning" or "XmlPeek" or "Output"))) return false;
        var name = Regex.Match(target.Groups["a"].Value, @"\bName=""([^""]+)""").Groups[1].Value;
        var set = Inventory.Sets(target.Value).Select(s => s.Name).Distinct().ToList();
        var rest = files.Select(f => Inventory.StripComments(f.Replace(target.Value, ""))).ToList();
        return !rest.Any(f => Regex.IsMatch(f, $@"\b(DependsOnTargets|Targets)=""[^""]*(?<![A-Za-z0-9_]){Regex.Escape(name)}(?![A-Za-z0-9_])"))
            && !rest.SelectMany(f => Regex.Matches(f, @"<Target\b.*?</Target>", RegexOptions.Singleline)).Any(t => set.Any(n => ReadsFirst(t.Value, n)));
    }

    /// <summary>True when a target reads a name before it sets it itself, so the value comes from another target.</summary>
    static bool ReadsFirst(string target, string name)
    {
        var read = Regex.Match(target, $@"[$@%]\({Regex.Escape(name)}(?![A-Za-z0-9_])");
        if (!read.Success) return false;
        var write = Regex.Match(target, $@"<{Regex.Escape(name)}(?![A-Za-z0-9_])|\b(PropertyName|ItemName)=""{Regex.Escape(name)}""");
        return !write.Success || read.Index < write.Index;
    }

    /// <summary>
    /// Every code the company's files raise, a check that replaces the kit's before one that does not: an Error or Warning, comments aside, with the comment right above it
    /// ("doc: ..." or "&lt;code&gt;: ..."); a script's error, a quoted code and then its text, with the comment "# &lt;code&gt;: ...".
    /// </summary>
    public static IReadOnlyDictionary<string, CompanyCheck> Raised(Config config) => Raised(config, out _);

    static SortedDictionary<string, CompanyCheck> Raised(Config config, out List<string> said)
    {
        var reached = Reached(config, CustomFiles.Loaded(config), imports: false, said = []);
        var result = new SortedDictionary<string, CompanyCheck>(StringComparer.Ordinal);
        var element = Element(config);
        foreach (var file in CustomFiles.Files(config))
        {
            var text = File.ReadAllText(config.FullPath(file));
            var live = Live(text);
            foreach (Match m in element.Matches(Inventory.StripComments(text)))
            {
                var stays = !reached.Contains(file) ? file.StartsWith("company/teams/", StringComparison.Ordinal) ? "only one team loads that file" : "no hook file imports that file" : live[m.Index + m.Value.IndexOf('<')] == ' ' ? "its condition is false" : null;
                var code = Regex.Match(m.Groups["a"].Value, Checks.CodeAttribute + @"([^""]+)""");
                if (!code.Success) continue;
                var message = WebUtility.HtmlDecode(Regex.Match(m.Groups["a"].Value, @"\bText=""([^""]*)""").Groups[1].Value);
                // StripComments keeps every position, so the comment above is in the file's own text.
                var when = Regex.Match(text[..(m.Index + m.Value.IndexOf('<'))], $@"<!--\s*(?:doc|{Regex.Escape(code.Groups[1].Value)}):\s*(?<d>(?:(?!-->).)*?)\s*-->\s*$", RegexOptions.Singleline);
                if (!result.TryGetValue(code.Groups[1].Value, out var had) || had.Stays != null && stays == null)
                    result[code.Groups[1].Value] = new CompanyCheck(m.Groups["k"].Value.ToLowerInvariant(), file, message, Regex.Replace(when.Groups["d"].Value, @"\s+", " "), stays);
            }
        }
        if (!Directory.Exists(config.CompanyFolder)) return result;
        foreach (var file in Tree.Files(config.CompanyFolder).Where(f => Path.GetExtension(f) == ".ps1").Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, $@"['""](?<c>{Regex.Escape(config.CodePrefix)}[A-Z]+[0-9]{{3}})['""]\s+""(?<t>(?:[^""`]|`.)*)"""))
                result.TryAdd(m.Groups["c"].Value, new CompanyCheck("error", Config.Normal(Path.GetRelativePath(config.Directory, file)), Regex.Replace(m.Groups["t"].Value, "`(.)", "$1"),
                    Regex.Match(text, $@"^\s*#\s*{m.Groups["c"].Value}:\s*(.*?)\s*$", RegexOptions.Multiline).Groups[1].Value, "a script is no check of a build"));
        }
        return result;
    }
}
