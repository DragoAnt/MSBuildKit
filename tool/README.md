# DragoAnt.Build.Sdk.Gen

`da-sdk-gen`, the tool of [DragoAnt.Build.Sdk](https://github.com/DragoAnt/MSBuildKit): for the maintainers of a company's own copy of the SDK, and once for a repository that moves to an SDK.

- `da-sdk-gen generate <sdk.yml>` writes an MSBuild SDK package project (`gen/`) from the kit, which ships inside the tool, and one configuration file. `--check` writes nothing and fails when a file would change.
- `da-sdk-gen test <sdk.yml>` checks the copy as its CI does: the generated files, the package, a repository that restores it, the shape and docs of every check, and the copy's own test projects.
- `da-sdk-gen pack <sdk.yml> [<version>]` packs the copy; `da-sdk-gen docs <sdk.yml>` writes its `codes.md` and `properties.md`.
- `da-sdk-gen migrate <repository> [--config <sdk.yml>]` moves a git repository to the SDK: folders, names, check codes and switches, as `migration.yml` lists them. Without a configuration: from the kit's releases before 11.0.0.

The configuration and the commands: [Your own copy of the SDK](https://github.com/DragoAnt/MSBuildKit/blob/main/docs/generate-sdk.md).
