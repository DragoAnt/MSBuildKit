# DragoAnt.Build.Sdk.Tool

`da-sdk`, the tool of [DragoAnt.Build.Sdk](https://github.com/DragoAnt/MSBuildKit): for the maintainers of a company's own copy of the SDK, and once for a repository that moves to an SDK.

- `da-sdk generate <sdk.yml>` writes an MSBuild SDK package project (`gen/`) from one configuration file and the package `DragoAnt.Build.Sdk` at the version it pins (`sdk: 11.0.0`). `--check` writes nothing and fails when a file would change.
- `da-sdk update <sdk.yml> [<version>]` pins the newest stable version, or the one named, and generates.
- `da-sdk test <sdk.yml>` checks the copy as its CI does: the generated files, the package, a repository that restores it, the shape and docs of every check, and the copy's own test projects.
- `da-sdk pack <sdk.yml> [<version>]` packs the copy; `da-sdk docs <sdk.yml>` writes its `codes.md` and `properties.md`.
- `da-sdk migrate <repository> [--config <sdk.yml>]` moves a git repository to the SDK: folders, names, check codes and switches, as `migration.yml` lists them. Without a configuration: from the kit's releases before 11.0.0.

The tool has a version of its own. A newer tool works with every older `DragoAnt.Build.Sdk`; one that needs a newer tool carries the tag `da-sdk-tool-<version>`, and an older tool says so and writes nothing.

The configuration and the commands: [Generating your own copy of the SDK](https://github.com/DragoAnt/MSBuildKit/blob/main/docs/how-tos/generate-sdk.md).
