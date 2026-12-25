namespace DragoAnt.Build.Sdk.Gen;

/// <summary>da-sdk-gen: the kit maintainers' tool. A repository that only uses an SDK never needs it.</summary>
internal static class Program
{
    const string Usage = """
usage: da-sdk-gen generate <config> [--check] [--accept-upgrade] [--force] [--kit <checkout>]
       da-sdk-gen pack <config> [<version>] [--out <dir>]
       da-sdk-gen verify <package> --config <config> [--expect-version <version>] [--kit <checkout>]
       da-sdk-gen docs <config> [--out <dir>] [--kit <checkout>]
       da-sdk-gen rename --repo <path> [--config <config>] [--dry-run] [--from-property-prefix <P_>] [--from-code-prefix <CODE>]
                    [--to-property-prefix <P_>] [--to-code-prefix <CODE>] [--from-sdk <id> --to-sdk <id>] [--kit <checkout>]
       da-sdk-gen scan <folder> [--strict] [--kit <checkout>]
       da-sdk-gen --version

  generate  writes <config folder>/gen (or the folder the key generated-folder names, here and below), an MSBuild
            SDK package project, from the kit and the configuration; reports the upgrade against the gen/ already
            there. --check writes nothing and exits 1 when gen/ would change, 4 when the upgrade needs a decision;
            --accept-upgrade writes anyway; --force overwrites hand edits in gen/.
  pack      packs gen/ into <out>/<id>.<version>.nupkg (default out: dist/ beside the configuration; default version:
            the VersionPrefix of Directory.Version.props beside it), as gen/pack.sh does, with no shell needed.
  verify    restores the package as a consumer does (a feed, a package folder of its own) and checks it against the
            configuration: id, type, version, gen/ and the company files byte for byte, modules, families, Microsoft
            lists, the guards and their codes, the custom files at their hooks, and the configuration's own verify
            scripts. Exit 1: a check failed.
  docs      writes a static site of the copy (default: site/ beside the configuration) for GitLab or GitHub Pages:
            modules, properties, codes (HelpLinks land on codes.html#<code>), custom files, the docs-page pages.
  rename    moves the old local-file folders (.toolkit/, the kit's before 11.0, and the configuration's retired-folder
            lines) to their new place, then renames the SDK names in a repository: with --config, every name the
            configuration retires; else from one pair of prefixes to another (default: the names before 11.0.0 to the
            kit's); and an SDK id where an SDK is referenced. Files that ship in a package are only reported.
            --dry-run prints every change and writes nothing. Exit 4: folder conflicts left in place.
  scan      lists every name of the kit in a folder (a generated copy); THIRD-PARTY-NOTICES.txt aside unless --strict.
  --kit     the kit checkout to use instead of the kit inside the tool.
""";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            (args.Length == 0 ? error : output).Write(Usage);
            return args.Length == 0 ? 1 : 0;
        }
        if (args[0] == "--version")
        {
            output.WriteLine(Kit.ToolVersion);
            return 0;
        }
        var flags = new HashSet<string>();
        var values = new Dictionary<string, string>();
        var positional = new List<string>();
        string[] valueOptions = ["--kit", "--repo", "--config", "--out", "--expect-version", "--codes-md", "--from-property-prefix", "--from-code-prefix", "--to-property-prefix", "--to-code-prefix", "--from-sdk", "--to-sdk"];
        string[] flagOptions = ["--check", "--accept-upgrade", "--force", "--dry-run", "--strict"];
        for (var i = 1; i < args.Length; i++)
        {
            var a = args[i];
            if (valueOptions.Contains(a))
            {
                if (i + 1 >= args.Length) { error.WriteLine($"da-sdk-gen: {a} needs a value"); return 1; }
                values[a] = args[++i];
            }
            else if (flagOptions.Contains(a)) flags.Add(a);
            else if (a.StartsWith('-')) { error.WriteLine($"da-sdk-gen: unknown argument '{a}' (see da-sdk-gen --help)"); return 1; }
            else positional.Add(a);
        }
        try
        {
            switch (args[0])
            {
                case "generate":
                    if (positional.Count != 1) { error.WriteLine("da-sdk-gen generate: name one configuration file (see da-sdk-gen --help)"); return 1; }
                    return Generator.Run(new GenerateOptions(positional[0], values.GetValueOrDefault("--kit"), flags.Contains("--check"),
                        flags.Contains("--accept-upgrade"), flags.Contains("--force")), output, error);
                case "rename":
                    if (positional.Count > 0) { error.WriteLine($"da-sdk-gen rename: unexpected '{positional[0]}' (see da-sdk-gen --help)"); return 1; }
                    return Rename.Run(new RenameOptions(values.GetValueOrDefault("--repo"), flags.Contains("--dry-run"),
                        values.GetValueOrDefault("--from-property-prefix"), values.GetValueOrDefault("--from-code-prefix"),
                        values.GetValueOrDefault("--to-property-prefix"), values.GetValueOrDefault("--to-code-prefix"),
                        values.GetValueOrDefault("--from-sdk"), values.GetValueOrDefault("--to-sdk"), values.GetValueOrDefault("--kit"),
                        values.GetValueOrDefault("--config")), output, error);
                case "pack":
                    if (positional.Count is < 1 or > 2) { error.WriteLine("da-sdk-gen pack: name the configuration and, optionally, the version (see da-sdk-gen --help)"); return 1; }
                    return Pack.Run(positional[0], positional.ElementAtOrDefault(1), values.GetValueOrDefault("--out"), output, error);
                case "verify":
                    if (positional.Count != 1) { error.WriteLine("da-sdk-gen verify: name one package (see da-sdk-gen --help)"); return 1; }
                    return Verify.Run(positional[0], values.GetValueOrDefault("--config"), values.GetValueOrDefault("--expect-version"), values.GetValueOrDefault("--kit"), output, error);
                case "docs":
                    if (positional.Count != 1) { error.WriteLine("da-sdk-gen docs: name one configuration file (see da-sdk-gen --help)"); return 1; }
                    return Docs.Run(positional[0], values.GetValueOrDefault("--out"), values.GetValueOrDefault("--kit"), output, error, values.GetValueOrDefault("--codes-md"));
                case "scan":
                    return Scan.Run(positional.FirstOrDefault(), flags.Contains("--strict"), values.GetValueOrDefault("--kit"), output, error);
                default:
                    error.WriteLine($"da-sdk-gen: unknown command '{args[0]}' (see da-sdk-gen --help)");
                    return 1;
            }
        }
        catch (ConfigException e)
        {
            error.WriteLine("da-sdk-gen: " + e.Message);
            return 1;
        }
        catch (CannotException e)
        {
            error.WriteLine("da-sdk-gen: " + e.Message);
            return 2;
        }
    }
}
