using YamlDotNet.RepresentationModel;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>A YAML file as "&lt;key&gt; &lt;value&gt;" lines: a list is a line per item, a map "&lt;name&gt; &lt;value&gt;" per entry, maps in maps likewise.</summary>
internal static class YamlLines
{
    public static IEnumerable<(string Key, string Value, int Line)> Read(string file)
    {
        var name = Path.GetFileName(file);
        var yaml = new YamlStream();
        try { yaml.Load(new StringReader(File.ReadAllText(file))); }
        catch (YamlDotNet.Core.YamlException e) { throw new ConfigException($"{name}: line {e.Start.Line}: {e.Message}"); }
        if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root) throw new ConfigException($"{name}: a YAML map of keys, '<key>: <value>'");
        return root.Children.SelectMany(k => Of(k.Value).Select(v => (k.Key.ToString(), v.Text, (int)v.Line)));
    }

    static IEnumerable<(string Text, long Line)> Of(YamlNode node) => node switch
    {
        YamlSequenceNode list => list.Children.SelectMany(Of),
        YamlMappingNode map => map.Children.SelectMany(e => Of(e.Value).Select(v => ($"{e.Key} {v.Text}", v.Line))),
        _ => [(node.ToString(), node.Start.Line)],
    };
}
