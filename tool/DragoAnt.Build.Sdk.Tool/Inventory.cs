using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>The public names of MSBuild files under one property prefix and code prefix.</summary>
internal sealed class Inventory
{
    /// <summary>Public property name to the first place that sets it, else the first place that reads it.</summary>
    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, string> Items { get; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, string> Codes { get; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, string> Targets { get; } = new(StringComparer.Ordinal);

    /// <summary>XML comments blanked out, line breaks kept, so positions still count lines.</summary>
    public static string StripComments(string text) =>
        Regex.Replace(text, "<!--.*?-->", m => new string(m.Value.Select(ch => ch == '\n' ? '\n' : ' ').ToArray()), RegexOptions.Singleline);

    public static int LineOf(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;

    public static Inventory Of(IEnumerable<(string Where, string Text)> files, string pp, string cp)
    {
        var inv = new Inventory();
        var sets = new Dictionary<string, string>();
        var tag = new Regex(@"<(/?)([A-Za-z_][A-Za-z0-9_.]*)");
        var read = new Regex(@"([$@])\((" + Regex.Escape(pp) + @"[A-Za-z0-9_]+)");
        var code = new Regex(Checks.CodeAttribute + "(" + Regex.Escape(cp) + @"[A-Z]+[0-9]{3})""");
        var target = new Regex(@"<Target\b[^>]*?\bName=""([^""]+)""", RegexOptions.Singleline);
        foreach (var (where, raw) in files)
        {
            var text = StripComments(raw);
            int pg = 0, ig = 0;
            foreach (Match m in tag.Matches(text))
            {
                var name = m.Groups[2].Value;
                var closing = m.Groups[1].Value == "/";
                switch (name)
                {
                    case "PropertyGroup": pg += closing ? -1 : 1; continue;
                    case "ItemGroup": ig += closing ? -1 : 1; continue;
                }
                if (closing || !name.StartsWith(pp, StringComparison.Ordinal)) continue;
                var at = $"{where}:{LineOf(text, m.Index)}";
                if (ig > 0) inv.Items.TryAdd(name, at);
                else if (pg > 0) inv.Properties.TryAdd(name, at);
            }
            foreach (Match m in read.Matches(text))
            {
                var at = $"{where}:{LineOf(text, m.Index)}";
                var into = m.Groups[1].Value == "@" ? inv.Items : inv.Properties;
                sets.TryAdd(m.Groups[1].Value + m.Groups[2].Value, at);
                if (!inv.Items.ContainsKey(m.Groups[2].Value) && !inv.Properties.ContainsKey(m.Groups[2].Value))
                    into.TryAdd(m.Groups[2].Value, at);
            }
            foreach (Match m in code.Matches(text)) inv.Codes.TryAdd(m.Groups[1].Value, $"{where}:{LineOf(text, m.Index)}");
            foreach (Match m in target.Matches(text)) inv.Targets.TryAdd(m.Groups[1].Value, $"{where}:{LineOf(text, m.Index)}");
        }
        foreach (var name in inv.Items.Keys) inv.Properties.Remove(name);
        return inv;
    }

    /// <summary>Every property and item the text sets, by element or by a task's Output, with its line.</summary>
    public static IEnumerable<(string Name, bool Item, int Line)> Sets(string raw)
    {
        var text = StripComments(raw);
        int pg = 0, ig = 0, item = 0;
        foreach (Match m in Regex.Matches(text, @"<(?<close>/?)(?<name>[A-Za-z_][A-Za-z0-9_.]*)(?<attributes>(?:[^<>""]|""[^""]*"")*?)(?<empty>/?)>"))
        {
            var name = m.Groups["name"].Value;
            var closing = m.Groups["close"].Value == "/";
            var step = closing ? -1 : m.Groups["empty"].Value == "/" ? 0 : 1;
            if (name == "PropertyGroup") pg += step;
            else if (name is "ItemGroup" or "ItemDefinitionGroup") ig += step;
            else if (name == "Output" && !closing)
                foreach (Match o in Regex.Matches(m.Groups["attributes"].Value, @"\b(?<kind>PropertyName|ItemName)=""(?<name>[^""$@]+)"""))
                    yield return (o.Groups["name"].Value, o.Groups["kind"].Value == "ItemName", LineOf(text, m.Index));
            else if (pg > 0 && !closing) yield return (name, false, LineOf(text, m.Index));
            else if (ig > 0)
            {
                // Inside an item, an element is its metadata.
                if (item == 0 && !closing) yield return (name, true, LineOf(text, m.Index));
                item += step;
            }
        }
    }

    /// <summary>The MSBuild files of a folder, with their paths relative to it.</summary>
    public static IEnumerable<(string Where, string Text)> MsBuildFiles(string root, Func<string, bool>? include = null) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))
            .Select(f => Config.Normal(Path.GetRelativePath(root, f)))
            .Where(f => include == null || include(f))
            .Order(StringComparer.Ordinal)
            .Select(f => (f, File.ReadAllText(Path.Combine(root, f))));
}
