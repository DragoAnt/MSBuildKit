namespace DragoAnt.Build.Sdk.Tool;

/// <summary>Which modules a copy has, and which features of them; the rest is not generated.</summary>
internal sealed class Selection
{
    public static readonly string[] Vendors = ["GitHub", "GitLab"];

    public required IReadOnlySet<string> Modules { get; init; }
    public required IReadOnlySet<string> FeaturesIn { get; init; }
    public required IReadOnlyList<ModuleInfo> Order { get; init; }

    public bool Has(string module) => Modules.Contains(module);
    public IEnumerable<ModuleInfo> Kept => Order.Where(m => Has(m.Name));

    public static Selection Of(Kit kit, Config config)
    {
        var errors = new List<string>();
        // An optional module is in a copy that asks for it.
        var modules = kit.Modules.Where(m => m.Kind != "optional").Select(m => m.Name).ToHashSet();
        foreach (var (name, on) in config.Modules)
        {
            if (kit.Modules.FirstOrDefault(m => m.Name == name) is not { } module) errors.Add($"module {name}: no such module; modules: {string.Join(" ", kit.Modules.Select(m => m.Name))}");
            else if (module.Kind == "required") errors.Add($"module {name}: the SDK cannot work without it");
            else if (Vendors.Contains(name)) errors.Add($"module {name}: choose the CI vendor with 'ci', not with 'module'");
            else if (on) modules.Add(name);
            else modules.Remove(name);
        }
        modules.RemoveWhere(m => Vendors.Contains(m) && !config.Ci.Contains(m.ToLowerInvariant()));

        foreach (var (name, _) in config.Features)
            if (kit.Features.All(f => f.Name != name))
                errors.Add($"feature {name}: no such feature; features: {string.Join(" ", kit.Features.Select(f => f.Name))}");
        var features = kit.Features.Where(f => modules.Contains(f.Module) && config.Features.GetValueOrDefault(f.Name, true)).Select(f => f.Name).ToHashSet();
        if (errors.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, errors));
        return new Selection { Modules = modules, FeaturesIn = features, Order = kit.Modules };
    }
}
