using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The Markdown the docs pages use, as HTML: headings (with ids), paragraphs, lists, tables, fenced code, inline code,
/// bold, italics and links. Nothing else; raw HTML is escaped.
/// </summary>
internal static class Markdown
{
    public static string Anchor(string heading) =>
        Regex.Replace(Regex.Replace(heading.ToLowerInvariant(), @"[`*_]", ""), @"[^a-z0-9 -]", "").Trim().Replace(' ', '-');

    public static string Inline(string text, Func<string, string>? link = null)
    {
        var parts = Regex.Split(text, "(`[^`]*`)");
        var sb = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Length >= 2 && part[0] == '`' && part[^1] == '`')
            {
                sb.Append("<code>").Append(WebUtility.HtmlEncode(part[1..^1])).Append("</code>");
                continue;
            }
            var html = WebUtility.HtmlEncode(part);
            html = Regex.Replace(html, @"\[([^\]]+)\]\(([^)\s]+)\)", m =>
            {
                var target = link?.Invoke(WebUtility.HtmlDecode(m.Groups[2].Value)) ?? WebUtility.HtmlDecode(m.Groups[2].Value);
                return target.Length == 0 ? m.Groups[1].Value : $"<a href=\"{WebUtility.HtmlEncode(target)}\">{m.Groups[1].Value}</a>";
            });
            html = Regex.Replace(html, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
            html = Regex.Replace(html, @"(?<![\w*])_(?!_)(.+?)_(?![\w*])", "<em>$1</em>");
            sb.Append(html);
        }
        return sb.ToString();
    }

    public static string ToHtml(string markdown, Func<string, string>? link = null)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        var para = new List<string>();
        void Flush()
        {
            if (para.Count == 0) return;
            sb.Append("<p>").Append(Inline(string.Join(" ", para), link)).Append("</p>\n");
            para.Clear();
        }
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                Flush();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i]);
                sb.Append("<pre><code>").Append(WebUtility.HtmlEncode(string.Join("\n", code))).Append("</code></pre>\n");
                continue;
            }
            var h = Regex.Match(line, "^(#{1,6}) (.+)$");
            if (h.Success)
            {
                Flush();
                var n = h.Groups[1].Length;
                sb.Append($"<h{n} id=\"{Anchor(h.Groups[2].Value)}\">{Inline(h.Groups[2].Value, link)}</h{n}>\n");
                continue;
            }
            if (Regex.IsMatch(line, @"^\s*[-*] "))
            {
                Flush();
                sb.Append("<ul>\n");
                for (; i < lines.Length && Regex.IsMatch(lines[i], @"^\s*[-*] "); i++)
                    sb.Append("<li>").Append(Inline(Regex.Replace(lines[i], @"^\s*[-*] ", ""), link)).Append("</li>\n");
                i--;
                sb.Append("</ul>\n");
                continue;
            }
            if (line.StartsWith('|') && i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"^\|[\s:|-]+\|$"))
            {
                Flush();
                sb.Append("<table>\n<thead><tr>");
                foreach (var c in Cells(line)) sb.Append("<th>").Append(Inline(c, link)).Append("</th>");
                sb.Append("</tr></thead>\n<tbody>\n");
                for (i += 2; i < lines.Length && lines[i].StartsWith('|'); i++)
                {
                    sb.Append("<tr>");
                    foreach (var c in Cells(lines[i])) sb.Append("<td>").Append(Inline(c, link)).Append("</td>");
                    sb.Append("</tr>\n");
                }
                i--;
                sb.Append("</tbody>\n</table>\n");
                continue;
            }
            if (line.Trim().Length == 0) Flush();
            else para.Add(line.Trim());
        }
        Flush();
        return sb.ToString();
    }

    /// <summary>The cells of a table row; a pipe inside inline code stays in its cell.</summary>
    public static List<string> Cells(string row)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        var code = false;
        foreach (var ch in row.Trim().Trim('|'))
        {
            if (ch == '`') code = !code;
            if (ch == '|' && !code) { cells.Add(sb.ToString().Trim()); sb.Clear(); continue; }
            sb.Append(ch);
        }
        cells.Add(sb.ToString().Trim());
        return cells;
    }
}
