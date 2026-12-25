# DragoAnt.Build.Sdk.Gen

`da-sdk-gen`, the maintainers' tool of [DragoAnt.Build.Sdk](https://github.com/DragoAnt/MSBuildKit). A repository that only uses an MSBuild SDK of the kit never needs it: its `global.json` pin is enough.

- `da-sdk-gen generate <sdk.conf>` writes an MSBuild SDK package project (`gen/`) from the kit, which ships inside the tool, and one configuration file, and reports the upgrade against the previous generation; it keeps the tool's line of `.config/dotnet-tools.json` at its own version. `--check` writes nothing and names a generated file edited by hand.
- `da-sdk-gen pack <sdk.conf> [<version>]` packs `gen/`; `da-sdk-gen verify <package> --config <sdk.conf>` checks the package as a consumer receives it; `da-sdk-gen docs <sdk.conf>` writes its static docs site.
- `da-sdk-gen rename --repo <path> [--config <sdk.conf>]` moves the old local-file folders and renames an SDK's names in a repository: the ones the configuration retires, or from one pair of prefixes to another.
- `da-sdk-gen scan <folder>` lists every name of the kit in a generated copy.

The configuration and the commands: [Your own copy of the SDK](https://github.com/DragoAnt/MSBuildKit/blob/main/docs/how-tos/generate-sdk.md).
