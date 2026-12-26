using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>The values of company/init.props. One set without a condition, and not from itself, is fixed: the copy stops who sets it again.</summary>
internal static class CompanyValues
{
    static IEnumerable<XElement> Properties(Config config) => !File.Exists(config.Values) ? []
        : Root(config).Elements().Where(g => g.Name.LocalName == "PropertyGroup").SelectMany(g => g.Elements());

    static XElement Root(Config config)
    {
        try { return XDocument.Load(config.Values).Root!; }
        catch (System.Xml.XmlException e) { throw new ConfigException($"company/init.props: {e.Message}"); }
    }

    static bool Conditional(XElement e) => e.Attribute("Condition") != null || e.Parent!.Attribute("Condition") != null;

    /// <summary>The literal text of a property, conditional or not; null when the file does not set it.</summary>
    public static string? Of(Config config, string name) => Properties(config).FirstOrDefault(p => p.Name.LocalName == name)?.Value;

    /// <summary>The fixed names, in the order of the file. A private name (_...) is a help of the file, no value.</summary>
    public static IReadOnlyList<string> Fixed(Config config) => Properties(config)
        .Where(p => !Conditional(p) && !p.Name.LocalName.StartsWith('_') && !p.Value.Contains($"$({p.Name.LocalName})", StringComparison.OrdinalIgnoreCase))
        .Select(p => p.Name.LocalName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>A fixed name a file of the SDK changes after init.props (a default for an empty one changes nothing): every repository would stop, and be blamed.</summary>
    public static IEnumerable<string> ChangedBySdk(Config config, IEnumerable<(string Where, string Text)> files)
    {
        var names = Fixed(config).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changes = files.SelectMany(f => XDocument.Parse(f.Text).Descendants("PropertyGroup").Where(g => !g.Ancestors("Target").Any()).Elements().Select(e => (f.Where, Element: e)))
            .Where(c => names.Contains(c.Element.Name.LocalName) && !c.Element.AncestorsAndSelf().Any(a => a.Attribute("Condition")?.Value.Replace(" ", "").Contains($"'$({c.Element.Name.LocalName})'==''", StringComparison.OrdinalIgnoreCase) == true));
        foreach (var g in changes.GroupBy(c => c.Element.Name.LocalName, StringComparer.OrdinalIgnoreCase))
        {
            var (name, list) = (g.Key, g.Any(c => c.Element.Value.Contains($"$({g.Key})", StringComparison.OrdinalIgnoreCase)));
            yield return $"company/init.props: sets {name} without a condition, which fixes it, but the SDK changes it too ({string.Join(", ", g.Select(c => c.Where).Distinct())}), so every repository would stop; "
                + (list ? $"add to the list: <{name}>$({name});value</{name}>" : $"make it a default: <{name} Condition=\"'$({name})'==''\">value</{name}>");
        }
    }

    /// <summary>A company file every build loads after init.props, or before it for a team, that sets a fixed name: each repository would stop.</summary>
    public static IEnumerable<string> SetAgain(Config config)
    {
        var names = Fixed(config).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (names.Count == 0) yield break;
        var before = OwnChecks.Reached(config, ["init.props"], imports: true, []);
        foreach (var file in CustomFiles.Files(config).Where(f => !before.Contains(f)))
            foreach (var (name, _, line) in Inventory.Sets(File.ReadAllText(config.FullPath(file))).Where(s => !s.Item && names.Contains(s.Name)))
                yield return $"{file}:{line}: sets {name}, which company/init.props fixes; delete the line, or make the value a default there: <{name} Condition=\"'$({name})'==''\">";
    }
}
