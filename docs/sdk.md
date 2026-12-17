# SDK delivery

The kit ships as [`DragoAnt.MSBuildKit.Sdk`](https://www.nuget.org/packages/DragoAnt.MSBuildKit.Sdk), an [MSBuild project SDK](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk): a NuGet package that MSBuild downloads and imports while it loads your projects. One entry in `global.json` pins it, two import lines load it, and nothing of the kit is committed to your repository. This page covers how the SDK is found, pinned and updated, and where its files and yours live. The first build is in [Getting started](./getting-started.md).

## SDK or plain files

The same kit, built from one source tree, comes two ways:

| | SDK (default) | Plain files (vendored) |
| --- | --- | --- |
| In your repository | one `global.json` entry and two imports | `.toolkit/` with every kit file, reviewed in pull requests |
| Version pin | the exact version in `global.json` | `.toolkit/kit.json`, with the release zip's SHA-256 |
| Update | change one version and reload | run `update.sh` / `update.ps1` ([Install and update](./install-and-update.md#plain-files)) |
| Optional parts | `MSKit_Part_<Name>` properties ([Parts](./parts.md#choosing-parts)) | `update.sh --add` / `--remove` |
| A build on a clean machine | downloads the SDK from your NuGet feed while projects load | reads only the repository |
| A company layer | a company SDK that imports this one ([Company SDK](./company-sdk.md)) | a fork of the kit ([Customizing](./customizing.md#the-owner-layer)) |

**The trade-off:** with the SDK, the kit's MSBuild files are not in your repository, and loading a project needs the package. On a machine or CI runner that has never restored it, the feed in your `nuget.config` (nuget.org by default) must be reachable before the first build can even evaluate a project. Pick plain files when every kit change must go through your own review, or when builds run without access to a feed.

`MSKit_Delivery` tells a build which one loaded the kit: `Sdk` or `Files`.

## Setup

Three files at the repository root, next to the `.slnx`:

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.MSBuildKit.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.MSBuildKit.Sdk" />
</Project>
```

A `Directory.Packages.props` with [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) is recommended but not required: the kit gives its test and Roslyn packages their versions either way, as central `PackageVersion` items or on the references themselves.

Your own settings go into the same two `Directory.Build.*` files: repository-wide choices **above** the `Sdk.props` import, so they win over the kit's defaults ([Customizing](./customizing.md#overriding-a-default)). There is no `.toolkit/msbuild/` folder in the repository; `.toolkit/.local/` holds your local-file templates, as before ([Local files](./local-files.md)).

## How MSBuild finds the SDK

An `Import` with `Sdk="DragoAnt.MSBuildKit.Sdk"` goes to the [NuGet SDK resolver](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk#how-project-sdks-are-resolved), which:

1. reads the version from the `msbuild-sdks` section of `global.json`, the nearest one above the project;
2. takes the package from the NuGet global-packages folder (`dotnet nuget locals global-packages --list`), or downloads it into that folder from the feeds of your `nuget.config`;
3. imports `Sdk/Sdk.props` (or `Sdk/Sdk.targets`) from it.

This happens while MSBuild evaluates a project, before `dotnet restore` runs, and once per build: every project of a build uses the same version. The version is exact: `global.json` takes no ranges and no floating versions.

When the package cannot be resolved, every case ends with `MSB4236: The SDK 'DragoAnt.MSBuildKit.Sdk' specified could not be found`, preceded by the resolver's reason:

- **The version is not on the feed:** `Unable to find package DragoAnt.MSBuildKit.Sdk with version (= …)` and the versions each feed has.
- **The feed cannot be reached:** `Unable to find package DragoAnt.MSBuildKit.Sdk. No packages exist with this id in source(s): <source names>`, with a warning before it, `Unable to load the service index for source <feed URL>`. The error names the dead feed as if it only lacked the package; the warning is the real cause.

Check the version in `global.json` exists on your feed, that the feed is reachable, and that `nuget.config` lists it ([Troubleshooting](./troubleshooting.md#sdk-delivery)).

## Pinning and updating

The version in `global.json` is the whole pin. To update:

1. Read what changed on the [releases page](https://github.com/DragoAnt/MSBuildKit/releases).
2. Change the version in `global.json` and commit it.
3. Build. On the command line the new pin took effect on the next `dotnet build` without anything else (measured). An IDE resolves SDKs when it loads the solution, so close and reopen it there; `dotnet build-server shutdown` may help an IDE or a long-lived build server that still shows the old version (not verified).

### Which version to pin

**From 11.0.0 on, the kit's major and minor version follow the .NET SDK it is built and tested for: kit 11.0.x is for the .NET 11 SDK, and its patch number counts the kit's own releases on that line, not the SDK's patches or feature bands.** Pin the kit line that matches the `sdk` version in the same `global.json`. A line keeps the target frameworks its predecessors supported: kit 11.0 builds, tests and packs `net8.0` to `net11.0`. Releases before 11.0.0 (0.1.0 to 0.2.1) were numbered on their own and shipped plain files only.

To see which version a project loaded and from where:

```sh
dotnet msbuild src/MyLibrary/MyLibrary.csproj -getProperty:MSKit_Delivery -getProperty:MSKit_ToolkitDir
```

In SDK delivery `MSKit_ToolkitDir` is the package's `Sdk/` folder in the NuGet packages folder, for example `~/.nuget/packages/dragoant.msbuildkit.sdk/<version>/Sdk/`, and `MSKit_ToolkitMSBuildDir` its `Sdk/msbuild/`; the version is part of the path.

## The repository root

In plain-files delivery the kit knows the root from where `.toolkit/` sits. In SDK delivery the kit's files sit in the package cache, so the root, `MSKit_SlnFileDirectory`, is:

1. the value you set for `MSKit_SlnFileDirectory` before the `Sdk.props` import, if any;
2. else the folder of the **nearest `global.json`** above the project;
3. else the folder of the nearest `Directory.Build.props`.

The folder of the `.slnx` being built does not count in SDK delivery, unlike with plain files. Everything root-relative follows the root:

| What | Where |
| --- | --- |
| Extension files: `Directory.Version.props`, `Directory.GlobalUsings.props`, … | the root ([Customizing](./customizing.md#extension-files)) |
| Local-file templates (`MSKit_Templates`) | `<root>/.toolkit/.local/` ([Local files](./local-files.md)) |
| Test projects for `InternalsVisibleTo` (`MSKit_TestsDir`) | the root ([Testing](./testing.md#internalsvisibleto)) |

A repository with a second `global.json` below its root (a tool folder with another .NET SDK, for example) makes that folder the root for the projects under it. Set the root yourself in that case, in `Directory.Build.props` above the `Sdk.props` import:

```xml
<PropertyGroup>
  <MSKit_SlnFileDirectory>$(MSBuildThisFileDirectory)</MSKit_SlnFileDirectory>
</PropertyGroup>
```

Give the nested `global.json` the same `msbuild-sdks` entry as well: the resolver reads only the nearest one, and without the entry evaluation stops with `MSB4236` and "no version specified in the project or global.json".

## What changes against plain files

| Plain files | SDK |
| --- | --- |
| `.toolkit/msbuild/`, `.toolkit/res/`, `.toolkit/kit.parts`, the update scripts | in the package, under `Sdk/msbuild/` and `Sdk/res/` |
| `.toolkit/kit.json` | the `global.json` entry; optional parts are properties |
| `.toolkit/.local/` | unchanged |
| The package icon, `PackageIconPath` | the package's `Sdk/res/package.icon.png` |
| The root: the `.slnx` folder, else the folder holding `.toolkit/` | the nearest `global.json` folder, else the nearest `Directory.Build.props` folder |
| The EF scripts under `.toolkit/msbuild/DragoAnt.MSBuildKit.EF/scripts/` | the same folder inside the package; `MSKit_EFScriptsDir` holds its path; run from inside the repository, the scripts find `ef-scripts-init.ps1` in its root ([EF](./optional-parts.md#ef)) |
| A local build of the kit: `update.sh --source` | a locally packed SDK on a local feed ([Testing a local build](#testing-a-local-build)) |

## Testing a local build

To try a change to the kit in a consumer before it is released, pack the SDK from a kit checkout and point the consumer at the folder:

```sh
sh <kit-checkout>/tools/pack-sdk.sh 0.0.0-local.1 <kit-checkout>/dist/sdk
```

```xml
<!-- <consumer>/nuget.config -->
<configuration>
  <packageSources>
    <clear />
    <add key="kit" value="<kit-checkout>/dist/sdk" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
```

Set `"DragoAnt.MSBuildKit.Sdk": "0.0.0-local.1"` in the consumer's `global.json` and build with `NUGET_PACKAGES` pointing at a folder of its own, so the local package never lands in the machine's global-packages folder, where every other build would find it. Use a new version for every pack: a version already in the packages folder is never downloaded again, so a repack under the same version is not seen. Remove the source and that folder when you are done.

## Next

- [Parts](./parts.md#choosing-parts): switch optional parts on, default parts off.
- [Company SDK](./company-sdk.md): your owner, icon and defaults in a package of your own.
- [Migrating to the SDK](./migrating-to-sdk.md): a repository that installed plain files.
