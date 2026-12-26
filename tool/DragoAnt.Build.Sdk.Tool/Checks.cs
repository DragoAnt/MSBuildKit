using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>One check of template/kit.checks: a code (and the variant a configuration picks), its message parts and docs.</summary>
internal sealed record Check(string Code, string? Variant, string Severity, string Family, string Title, string When, string Text, string Fix,
    IReadOnlyList<string> Or, string Silence)
{
    public string Area => Regex.Match(Code, "^[A-Z]+").Value;
    public bool IsWarning => Severity == "warning";
    public bool IsScript => Severity == "script";
    public bool CanSkip => Silence == "skip __P__SkipErrors";
}

internal sealed record CheckFamily(string Name, string Module, string Intro);

/// <summary>
/// template/kit.checks: every check of the SDK in one shape, the one source of its message (the generator writes it into
/// each Error, Warning, check item and script error that names the code) and of its docs section.
/// </summary>
internal sealed class Checks
{
    public required IReadOnlyList<Check> All { get; init; }
    public required IReadOnlyList<CheckFamily> Families { get; init; }

    public static readonly string[] Severities = ["error", "warning", "script"];

    public static Checks Load(string file)
    {
        var all = new List<Check>();
        var families = new List<CheckFamily>();
        var errors = new List<string>();
        string? head = null;
        var keys = new Dictionary<string, List<string>>();
        int headLine = 0;
        void Flush()
        {
            if (head == null) return;
            string One(string key, bool required = true)
            {
                if (keys.TryGetValue(key, out var v) && v.Count == 1) return v[0];
                if (required) errors.Add($"kit.checks:{headLine}: [{head}] needs one '{key}'");
                return "";
            }
            if (head.StartsWith("family ", StringComparison.Ordinal))
                families.Add(new CheckFamily(head[7..], One("module"), One("intro")));
            else
            {
                var m = Regex.Match(head, @"^(?<code>[A-Z]+[0-9]{3})(?: (?<variant>[a-z-]+))?$");
                if (!m.Success) errors.Add($"kit.checks:{headLine}: [{head}] is no <AREA><nnn> [<variant>]");
                var check = new Check(m.Groups["code"].Value, m.Groups["variant"].Success ? m.Groups["variant"].Value : null, One("severity"), One("family"),
                    One("title"), One("when"), One("text"), One("fix"), keys.GetValueOrDefault("or") ?? [], One("silence"));
                if (!Severities.Contains(check.Severity)) errors.Add($"kit.checks:{headLine}: {check.Code}: severity is error, warning or script");
                if (check.IsWarning && check.Silence != "nowarn") errors.Add($"kit.checks:{headLine}: {check.Code}: a warning is silenced with NoWarn (silence = nowarn)");
                if (!check.IsWarning && check.Silence != "none" && !check.CanSkip)
                    errors.Add($"kit.checks:{headLine}: {check.Code}: an error cannot be switched off (silence = none) or is skipped by its code (silence = skip __P__SkipErrors)");
                all.Add(check);
            }
            head = null;
            keys.Clear();
        }
        var lineNo = 0;
        foreach (var raw in File.ReadAllLines(file))
        {
            lineNo++;
            var line = raw.TrimEnd();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']')) { Flush(); head = line[1..^1]; headLine = lineNo; continue; }
            var eq = line.IndexOf(" = ", StringComparison.Ordinal);
            if (head == null || eq < 0) { errors.Add($"kit.checks:{lineNo}: a [block] header or a 'key = value' line"); continue; }
            var key = line[..eq].Trim();
            if (!keys.TryGetValue(key, out var list)) keys[key] = list = [];
            list.Add(line[(eq + 3)..].Trim());
        }
        Flush();
        foreach (var c in all.Where(c => families.All(f => f.Name != c.Family))) errors.Add($"kit.checks: {c.Code}: no [family {c.Family}] block");
        foreach (var d in all.GroupBy(c => (c.Code, c.Variant)).Where(g => g.Count() > 1)) errors.Add($"kit.checks: {d.Key.Code} {d.Key.Variant} twice");
        if (errors.Count > 0) throw new CannotException(string.Join(Environment.NewLine, errors));
        return new Checks { All = all, Families = families };
    }

    public Check? Find(string bareCode, string? variant) =>
        All.FirstOrDefault(c => c.Code == bareCode && c.Variant == variant) ?? (variant == null ? All.FirstOrDefault(c => c.Code == bareCode) : null);

    /// <summary>
    /// The one-line message, in the kit's names: what is wrong, Fix:, Or:, how to silence it, the docs URL. The docs
    /// URL is the copy's help-url (in MSBuild text through the one property __P__CodesHelpBaseUrl).
    /// </summary>
    public static string Message(Check check, bool hasHelpUrl, string docsUrl = HelpBase) =>
        Said(check) + Silence(check.Silence, "__C__" + check.Code) + (hasHelpUrl ? Docs("__c__" + check.Code.ToLowerInvariant(), docsUrl) : "");

    const string HelpBase = "$(__P__CodesHelpBaseUrl)";

    static string Said(Check check) =>
        check.Text.TrimEnd() + " Fix: " + Sentence(check.Fix) + (check.Or.Count > 0 ? " Or: " + string.Join("; or ", check.Or.Select(o => o.TrimEnd('.'))) + "." : "");

    static string Silence(string silence, string code) => silence switch
    {
        "nowarn" => $" Silence: <NoWarn>%24(NoWarn);{code}</NoWarn> in the csproj or Directory.Build.props.",
        "none" => " Cannot be switched off.",
        _ => $" Skip: <__P__SkipErrors>%24(__P__SkipErrors);{code}</__P__SkipErrors> in the csproj or Directory.Build.props.",
    };

    static string Docs(string anchor, string docsUrl) => $" Docs: {docsUrl}#{anchor}";

    /// <summary>
    /// The text of a check item: all but what the report adds, which is the same for every warning, or for every check. MSBuild
    /// reads metadata that is well-formed markup as XML and gives its other &gt; and &amp; back escaped, so a &lt; is %3C.
    /// </summary>
    static string ItemText(Check check) => (Said(check) + (check.IsWarning ? "" : Silence(check.Silence, "__C__" + check.Code))).Replace("<", "%3C");

    /// <summary>The text of the Error or Warning that reports the items named.</summary>
    static string ReportText(string item, bool hasHelpUrl) =>
        $"%({item}.Text)" + (item.EndsWith("Warning", StringComparison.Ordinal) ? Silence("nowarn", $"%({item}.Identity)") : "")
        + (hasHelpUrl ? Docs($"$([System.String]::Copy('%({item}.Identity)').ToLowerInvariant())", HelpBase) : "");

    /// <summary>
    /// The start of a check up to its attributes, k its kind: an Error or Warning task, or an item _&lt;prefix&gt;Error or
    /// _&lt;prefix&gt;Warning that a report raises. Its code is the task's Code or the item's Include.
    /// </summary>
    public static string Element(Config config) => $"<(?:_{Regex.Escape(config.PropertyPrefix)})?(?<k>Error|Warning)\\b";
    public const string CodeAttribute = @"\b(?:Code|Include)=""";

    static string Sentence(string s)
    {
        s = s.Trim();
        return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..] + (".!?".Contains(s[^1]) ? "" : ".");
    }

    /// <summary>A message for an MSBuild Text attribute: XML-escaped.</summary>
    public static string Xml(string message) =>
        message.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>
    /// Fills Text="__CHECK__" (and Text="__CHECK:&lt;variant&gt;__") of every Error, Warning and check item, and "__CHECK:&lt;code&gt;__"
    /// in a script, with the check's message in the copy's names. A check the data does not have stops the run.
    /// </summary>
    public static void Fill(Checks checks, Kit kit, Config config, Selection selection, string sdk)
    {
        var cp = config.CodePrefix;
        foreach (var file in Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file);
            if (ext is not (".props" or ".targets" or ".ps1")) continue;
            var text = File.ReadAllText(file);
            if (!text.Contains("__CHECK", StringComparison.Ordinal)) continue;
            string result;
            if (ext == ".ps1")
                result = Regex.Replace(text, @"__CHECK:(?<code>[A-Z]+[0-9]{3})__", m =>
                {
                    var check = checks.Find(m.Groups["code"].Value, null) ?? throw new CannotException($"{Path.GetFileName(file)}: no check {m.Groups["code"].Value} in kit.checks");
                    return Names(cp + check.Code + ": " + Message(check, config.HelpUrl.Length > 0, config.HelpUrl), kit, config).Replace("\"", "`\"");
                });
            else
                result = Regex.Replace(text, "(?<e>" + Element(config) + @")(?<a>(?:[^""/>]|""[^""]*"")*?)\sText=""__CHECK(?::(?<v>[a-z-]+))?__""", m =>
                {
                    string With(string message) => $"{m.Groups["e"].Value}{m.Groups["a"].Value} Text=\"{Xml(Names(message, kit, config))}\"";
                    if (Regex.Match(m.Groups["a"].Value, @"\bCode=""%\((?<i>\w+)\.Identity\)""") is { Success: true } report) return With(ReportText(report.Groups["i"].Value, config.HelpUrl.Length > 0));
                    var code = Regex.Match(m.Groups["a"].Value, CodeAttribute + Regex.Escape(cp) + @"(?<c>[A-Z]+[0-9]{3})""");
                    if (!code.Success) throw new CannotException($"{Path.GetFileName(file)}: a check without a code of {cp}");
                    var variant = m.Groups["v"].Success ? m.Groups["v"].Value : null;
                    var check = checks.Find(code.Groups["c"].Value, variant) ?? throw new CannotException($"{Path.GetFileName(file)}: no check {code.Groups["c"].Value} {variant} in kit.checks");
                    return With(m.Groups["e"].Value.StartsWith("<_", StringComparison.Ordinal) ? ItemText(check) : Message(check, config.HelpUrl.Length > 0));
                });
            File.WriteAllText(file, result);
        }
    }

    /// <summary>The kit's markers in a message, in the copy's names.</summary>
    public static string Names(string message, Kit kit, Config config) => Generator.RenameWhole(
        message.Replace(Kit.P, config.PropertyPrefix).Replace(Kit.C, config.CodePrefix).Replace(Kit.CLower, config.CodePrefix.ToLowerInvariant())
            .Replace(Kit.N, config.Prefix).Replace("__LOCAL_FOLDER__", config.LocalFolder),
        config.Renames.Select(r => (config.PropertyPrefix + r.Name, r.NewName)));
}
