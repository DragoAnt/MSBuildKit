using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// A configuration written as YAML (modules.yml), read into the same "&lt;key&gt; &lt;value&gt;" lines as the plain one: "key: value"; a list,
/// one line per item; a map, "key name value" per entry; a map of lists, "key name item" per item. Block style, two
/// spaces a level, nothing else of YAML: what a reader of the file cannot see at once (anchors, flow, tags, folded text) is refused.
/// </summary>
internal static class YamlLines
{
    public static bool Is(string file) => Path.GetExtension(file).ToLowerInvariant() is ".yml" or ".yaml";

    static readonly Regex Entry = new(@"^(?<key>""(?:[^""\\]|\\.)*""|'(?:[^']|'')*'|(?:[^\s""'#:-]|-[^\s:])(?:(?!\s\#)[^:])*?)\s*:(?:\s+(?<value>.*))?$");

    public static List<(string Key, string Value, int Line)> Read(IReadOnlyList<string> text, List<string> errors)
    {
        var result = new List<(string, string, int)>();
        string? key = null, name = null, last = null;
        int keyLine = 0, nameLine = 0, before = 0;
        var kind = ' ';
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Close(bool withKey)
        {
            if (name != null) errors.Add($"line {nameLine}: '{key}: {name}:' has no value and no list below it");
            else if (withKey && key != null && kind == ' ' && errors.Count == before) errors.Add($"line {keyLine}: '{key}:' has no value and nothing below it");
            name = null;
        }
        for (var i = 0; i < text.Count; i++)
        {
            var n = i + 1;
            var raw = text[i].TrimEnd();
            var body = raw.TrimStart(' ');
            if (body.Length == 0 || body[0] == '#' || n == 1 && raw == "---") continue;
            var indent = raw.Length - body.Length;
            if (body[0] == '\t' || indent is not (0 or 2 or 4)) { errors.Add($"line {n}: indent with two spaces a level, two levels at most"); continue; }
            var item = body == "-" || body.StartsWith("- ", StringComparison.Ordinal);
            if (indent == 0)
            {
                Close(withKey: true);
                key = null;
                if (item || Entry.Match(body) is not { Success: true } top) { errors.Add($"line {n}: '<key>: <value>', or '<key>:' with a list or a map below it"); continue; }
                key = Scalar(top.Groups["key"].Value, n, errors) ?? "";
                keyLine = n;
                kind = ' ';
                before = errors.Count;
                if (!seen.Add(key)) errors.Add($"line {n}: '{key}' is set more than once");
                if (Value(top) is not { } v) continue;
                kind = 'v';
                if (Scalar(v, n, errors) is { } value) result.Add((key, value, n));
                continue;
            }
            if (key == null) continue;
            if (indent == 2)
            {
                Close(withKey: false);
                var now = item ? 'l' : 'm';
                if (kind != ' ' && kind != now) { errors.Add($"line {n}: '{key}' has a value, a list or a map, not two of them"); continue; }
                kind = now;
                last = null;
                if (item)
                {
                    if (Scalar(body[1..].TrimStart(), n, errors) is { } one) result.Add((key, one, n));
                    continue;
                }
                if (Entry.Match(body) is not { Success: true } sub) { errors.Add($"line {n}: '- <item>' or '<name>: <value>' below '{key}:'"); continue; }
                var entry = Scalar(sub.Groups["key"].Value, n, errors) ?? "";
                if (!seen.Add(key + "\n" + entry)) errors.Add($"line {n}: '{key}: {entry}' is set more than once");
                if (Value(sub) is { } v) { if (Scalar(v, n, errors) is { } value) result.Add((key, entry + " " + value, n)); }
                else (name, nameLine) = (entry, n);
                continue;
            }
            // The list below a map's name: the first item answers for the name, the next ones follow it.
            if (!item || kind != 'm' || name == null && last == null) { errors.Add($"line {n}: only the items of a list ('- <item>') stand two levels below '{key}:'"); continue; }
            if (name != null) (last, name) = (name, null);
            if (Scalar(body[1..].TrimStart(), n, errors) is { } under) result.Add((key, last + " " + under, n));
        }
        Close(withKey: true);
        return result;
    }

    /// <summary>The text after "key:", or null when only a comment or nothing is there.</summary>
    static string? Value(Match entry) => entry.Groups["value"].Value.TrimStart() is { Length: > 0 } v && v[0] != '#' ? v : null;

    static string? Scalar(string text, int line, List<string> errors)
    {
        string? Bad(string why) { errors.Add($"line {line}: {why}"); return null; }
        if (text.Length == 0 || text[0] == '#') return Bad("an empty item");
        if (text[0] is '"' or '\'')
        {
            var quote = text[0];
            var sb = new StringBuilder();
            var i = 1;
            for (; i < text.Length; i++)
            {
                if (quote == '"' && text[i] == '\\')
                {
                    if (i + 1 >= text.Length || text[i + 1] is not ('"' or '\\')) return Bad("in double quotes only \\\" and \\\\ are escapes; use single quotes");
                    sb.Append(text[++i]);
                }
                else if (text[i] == quote && quote == '\'' && i + 1 < text.Length && text[i + 1] == quote) sb.Append(text[++i]);
                else if (text[i] == quote) break;
                else sb.Append(text[i]);
            }
            if (i >= text.Length) return Bad("a quote is not closed on its line");
            var rest = text[(i + 1)..];
            return rest.Trim().Length == 0 || Regex.IsMatch(rest, @"^\s+#") ? sb.ToString() : Bad("text after the closing quote");
        }
        var plain = Regex.Replace(text, @"\s#.*$", "").TrimEnd();
        if ("[]{}&*!|>%@`,?".Contains(plain[0]) || plain.StartsWith("- ", StringComparison.Ordinal)) return Bad($"a value that starts with '{plain[0]}' goes in single quotes");
        if (plain.Contains(": ", StringComparison.Ordinal) || plain.EndsWith(':')) return Bad("a value with ': ' in it goes in single quotes");
        if (plain is "~" or "null" or "Null" or "NULL") return Bad($"'{plain}' is no value in YAML; leave the key out, or put the text in single quotes");
        return plain;
    }
}
