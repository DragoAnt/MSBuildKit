using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The one shape of a check, in the generated files and in company/: a code of the SDK on one element, a help link to it,
/// the project, and a message of one line that says what is wrong, "Fix:" with the line to write, how it is silenced
/// ("Silence: &lt;NoWarn&gt;" for a warning; "Skip: " or "Cannot be switched off." for an error) and "Docs: " with the link.
/// A check item has the code and the message; the report that raises it adds the rest.
/// </summary>
internal static class Shape
{
    /// <summary>An element, a command line, an argument or a file: something to write or run.</summary>
    static readonly Regex Line = new(@"&lt;|%3C|\b(git|dotnet|dnx|pwsh) |-p:|\.(props|targets|csproj|json|ps1|md)\b");

    public static List<string> Problems(Config config)
    {
        var problems = new List<string>();
        var element = new Regex(Checks.Element(config) + @"(?<a>(?:[^"">]|""[^""]*"")*)>", RegexOptions.Singleline);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Tree.Files(config.GeneratedPath).Where(f => Path.GetExtension(f) is ".props" or ".targets").Order(StringComparer.Ordinal)
            .Concat(CustomFiles.Files(config).Select(config.FullPath)))
        {
            var text = Inventory.StripComments(File.ReadAllText(file));
            foreach (Match m in element.Matches(text))
            {
                string Attribute(string name) => Regex.Match(m.Groups["a"].Value, $@"\b{name}=""([^""]*)""").Groups[1].Value;
                var item = m.Value.StartsWith("<_", StringComparison.Ordinal);
                var (code, help, message) = (Attribute(item ? "Include" : "Code"), Attribute("HelpLink"), Attribute("Text"));
                if (item ? Attribute("Remove").Length > 0 : code.StartsWith("%(", StringComparison.Ordinal)) continue;
                void Say(string what) => problems.Add($"{Config.Normal(Path.GetRelativePath(config.Directory, file))}:{Inventory.LineOf(text, m.Index)}: {(code.Length > 0 ? code : "no code")}: {what}");
                if (!Regex.IsMatch(code, "^" + Regex.Escape(config.CodePrefix) + "[A-Z]+[0-9]{3}$")) { Say($"the code is {config.CodePrefix}<AREA><nnn>"); continue; }
                if (!seen.Add(code)) Say("another element raises it too; one code, one check");
                if (!item && Attribute("File").Length == 0) Say("no File, so the message names no project");
                if (message.Contains('\n')) Say("the text spans lines");
                if (Regex.IsMatch(message, @"\$\((NoWarn|WarningsAsErrors)\)")) Say("the text expands $(NoWarn) or $(WarningsAsErrors): write %24(...)");
                var fix = Regex.Match(message, @" Fix: (.*?)(?= Or: | Silence: | Skip: | Cannot be switched off\.| Docs: |$)");
                if (!fix.Success) Say("no \" Fix: \"");
                else if (!Line.IsMatch(fix.Groups[1].Value)) Say("the fix shows no line to write or command to run");
                foreach (var name in Regex.Matches(message, @"(?:&lt;|%3C)/(\w[\w.]*)").Select(c => c.Groups[1].Value).Where(n => !Regex.IsMatch(message, $@"(?:&lt;|%3C){Regex.Escape(n)}(?![\w.])")).Distinct())
                    Say($"the text closes <{name}>, which it does not open");
                if (item && m.Groups["k"].Value == "Warning") continue;
                if (m.Groups["k"].Value == "Warning")
                {
                    if (!message.Contains(" Silence: ", StringComparison.Ordinal) || !message.Contains($"%24(NoWarn);{code}", StringComparison.Ordinal)) Say($"a warning says \"Silence: \" with <NoWarn>%24(NoWarn);{code}</NoWarn>");
                }
                else if (message.Contains("Cannot be switched off.", StringComparison.Ordinal) == message.Contains(" Skip: ", StringComparison.Ordinal)) Say("an error says either \"Skip: \" with the way, or \"Cannot be switched off.\"");
                if (item || config.HelpUrl.Length == 0) continue;
                if (!help.EndsWith(code, StringComparison.OrdinalIgnoreCase)) Say("the HelpLink does not end with the code");
                else if (!message.EndsWith(" Docs: " + help, StringComparison.Ordinal)) Say("the text does not end with \"Docs: \" and the HelpLink");
            }
        }
        foreach (var (code, c) in OwnChecks.Raised(config).Where(c => c.Key.StartsWith(config.CodePrefix, StringComparison.Ordinal)))
        {
            if (c.When.Length == 0) problems.Add($"{c.File}: {code}: no comment \"{code}: <when it fires>\" above it");
            if (c.File.EndsWith(".ps1", StringComparison.Ordinal) && !c.Text.Contains(" Fix: ", StringComparison.Ordinal)) problems.Add($"{c.File}: {code}: no \" Fix: \"");
        }
        return problems;
    }
}
