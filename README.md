# DragoAnt.Build.Sdk

Shared MSBuild settings for .NET repositories that publish NuGet packages: nuget.org-ready package metadata, versions from release tags, and [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro) tests with coverage. Delivered as an [MSBuild project SDK](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk) pinned in `global.json`.

[![CI](https://img.shields.io/github/actions/workflow/status/DragoAnt/MSBuildKit/ci.yml?branch=main)](https://github.com/DragoAnt/MSBuildKit/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/DragoAnt/MSBuildKit)](https://github.com/DragoAnt/MSBuildKit/releases)
[![NuGet](https://img.shields.io/nuget/v/DragoAnt.Build.Sdk)](https://www.nuget.org/packages/DragoAnt.Build.Sdk)
[![License](https://img.shields.io/github/license/DragoAnt/MSBuildKit)](./LICENSE)

## Use it

One repository needs three files and no tool ([the complete files, the author properties and the module switches](./docs/how-tos/direct-use.md)).

`global.json` pins the version:

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.Build.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

`Directory.Build.props` says who you are and imports the SDK; `Directory.Build.targets` imports its other half:

```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <ManufacturerName>Jane Doe</ManufacturerName>
    <PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
</Project>

<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

A library that ships as a package sets `<IsPackable>true</IsPackable>` in its csproj. The package is neutral: what you build carries your name, licence and icon or none, and no rule about your code is switched on for you. Version 11.0 supports the .NET SDK 11 and 10 ([Supported .NET SDKs](./docs/concepts/sdk.md#supported-net-sdks)).

Several repositories with the same owner and defaults: [a company SDK](./docs/how-tos/company-sdk.md) on top, or [a copy of your own](./docs/how-tos/generate-sdk.md). [The quickstart](./docs/quickstart.md) walks through the first build, test and pack; [`samples/MinimalLibrary`](./samples/MinimalLibrary) is a complete repository with every check passing.

## Key features

- **Packages that pass nuget.org's rules by default.** Your name, licence and icon from three properties, README, [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink), symbols, repository and release-notes links, [package validation](https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/overview) and [NuGet audit](https://learn.microsoft.com/nuget/concepts/auditing-packages). [Packaging](./docs/reference/packaging.md)
- **Versions from release tags.** Publish the release `v1.4.0` and the packages are `1.4.0`; nothing to configure ([below](#releases)). [Versioning](./docs/reference/versioning.md)
- **Tests on Microsoft.Testing.Platform v2.** Projects named `*.Tests` become [xUnit v3](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) test projects with coverage, TRX and JUnit reports, an assertion library and [NSubstitute](https://nsubstitute.github.io/). [Testing](./docs/reference/testing.md)
- **Build checks that keep a repository consistent.** Target frameworks declared once, banned packages, prerelease dependencies on a stable branch, `TreatWarningsAsErrors` drift. [Build defaults and checks](./docs/reference/build.md)
- **A few modules, switched by one property each.** Core, the CI vendors (GitHub, GitLab), CI metadata, local files, packaging, testing, Roslyn components, EF migrations, central versions for Microsoft packages, and a check of a repository's own versions. [Modules](./docs/reference/modules.md)
- **One version line to update.** The [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) package is pinned to an exact version in `global.json` and imported by two lines; optional modules are switched on with a property. The SDK is downloaded while projects load, so a clean machine needs your NuGet feed. [SDK delivery](./docs/concepts/sdk.md)
- **A company layer on top.** Publish your own small SDK that sets your owner, icon and defaults and imports this one; an organisation that must not load this package generates its own copy from one configuration file with the `da-sdk` tool ([`DragoAnt.Build.Sdk.Tool`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Tool), for its maintainers only; a repository that uses an SDK needs nothing but its `global.json` pin): its names and prefixes, the modules and features it wants, its own props and targets wired in; every regeneration lists the files that changed. The copy carries no name of the kit. [Company modes](./docs/concepts/company-modes.md), [Your own copy](./docs/how-tos/generate-sdk.md)

## Releases

With nothing configured; `1.4.0` is the `VersionPrefix`, the version you release next, and you may leave it out:

| What you do | Version of the packages | With no `VersionPrefix` | Published |
| --- | --- | --- | --- |
| Build on your machine | `9999.0.0` | `9999.0.0` | never |
| Open pull request 15 | `1.4.0-pr.15.<run>` | `0.0.0-pr.15.<run>` | no |
| Push to `main` | `1.4.0-ci.<run>` | `0.0.0-ci.<run>` | no |
| Publish the GitHub release `v1.4.0` | `1.4.0` | `1.4.0` | by your release workflow |
| `dotnet pack -c Release -p:Version=1.4.0-beta.1` | `1.4.0-beta.1` | `1.4.0-beta.1` | by you, by hand |

The two workflows and the push of a beta: [Release it](./docs/how-tos/direct-use.md#release-it).

## Documentation

[docs/README.md](./docs/README.md) lists the pages: how-tos, concepts, reference and troubleshooting. Every property is in the [property reference](./docs/reference/properties.md), every warning and error in the [code reference](./docs/reference/codes.md). Moving a repository from the plain-files kit of 0.4.0 and earlier to the SDK: [migration guide](./docs/how-tos/migrating-to-sdk.md). Coming from MSBuild.Routine: [migration guide](./docs/how-tos/migrating-from-msbuild-routine.md).

## Contributing

See [CONTRIBUTING.md](./CONTRIBUTING.md). Changes are listed in [CHANGELOG.md](./CHANGELOG.md).

## License

[MIT](./LICENSE)
