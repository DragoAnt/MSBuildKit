namespace DragoAnt.Build.Sdk.Gen;

/// <summary>Which modules a copy keeps, and their defaults, and which features of them.</summary>
internal sealed class Selection
{
    public static readonly string[] Vendors = ["GitHub", "GitLab"];

    /// <summary>Module name to required, on (shipped, on by default), off (shipped, off by default) or out.</summary>
    public required IReadOnlyDictionary<string, string> Modules { get; init; }
    public required IReadOnlySet<string> FeaturesIn { get; init; }
    public required IReadOnlyList<ModuleInfo> Order { get; init; }

    public bool Has(string module) => Modules[module] != "out";
    public IEnumerable<ModuleInfo> Kept => Order.Where(m => Has(m.Name));

    public static Selection Of(Kit kit, Config config)
    {
        var errors = new List<string>();
        var states = new Dictionary<string, string>();
        foreach (var m in kit.Modules)
            states[m.Name] = m.Kind switch { "required" => "required", "default" => "on", _ => "off" };
        foreach (var (name, state) in config.Modules)
        {
            if (!states.ContainsKey(name)) errors.Add($"module {name}: no such module; modules: {string.Join(" ", kit.Modules.Select(m => m.Name))}");
            else if (states[name] == "required") errors.Add($"module {name}: the SDK cannot work without it");
            else if (Vendors.Contains(name)) errors.Add($"module {name}: choose the CI vendor with 'ci', not with 'module'");
            else states[name] = state;
        }
        var chosen = config.Ci.Select(v => v == "github" ? "GitHub" : "GitLab").ToList();
        foreach (var v in Vendors.Where(states.ContainsKey))
            states[v] = chosen.Contains(v) ? "on" : "out";

        var featuresIn = new HashSet<string>();
        foreach (var (name, _) in config.Features)
            if (kit.Features.All(f => f.Name != name))
                errors.Add($"feature {name}: no such feature; features: {string.Join(" ", kit.Features.Select(f => f.Name))}");
        foreach (var f in kit.Features)
        {
            var wanted = config.Features.GetValueOrDefault(f.Name, "in") == "in";
            if (wanted && states.GetValueOrDefault(f.Module, "out") != "out") featuresIn.Add(f.Name);
        }
        if (config.Families.Count > 0 && states.GetValueOrDefault("Families", "out") == "out")
            errors.Add("families are listed, but the Families module is out");
        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));
        return new Selection { Modules = states, FeaturesIn = featuresIn, Order = kit.Modules };
    }
}
