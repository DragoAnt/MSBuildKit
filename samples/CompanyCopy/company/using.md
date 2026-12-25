# Using the SDK at Contoso

Every repository pins the SDK in `global.json` and imports it from `Directory.Build.props` and
`Directory.Build.targets`. The [properties](properties.md) page lists what a repository can set; a build error
links to its section of the [codes](codes.md) page.

- Ask in the build channel before switching a module off.
- A repository that still has a `.init/` folder runs the SDK generator once: `dotnet tool run <command> rename --repo . --config <sdk.conf>`, with the command `.config/dotnet-tools.json` names.
