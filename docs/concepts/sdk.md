# SDK delivery

The kit ships as [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk), an [MSBuild project SDK](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk): a NuGet package that MSBuild downloads and imports while it loads your projects.

One entry in `global.json` pins it, two import lines load it, and nothing of the kit is committed to your repository; `.msbuild/.local/` holds only your own local-file templates ([Local files](../reference/local-files.md)). No tool is needed either: the kit's [`da-sdk` tool](../how-tos/generate-sdk.md#the-da-sdk-tool) is for the maintainers of a copy of the SDK, never for a repository that uses one.

**What it needs:** the kit's MSBuild files are not in your repository, and loading a project needs the package. On a machine or CI runner that has never restored it, the feed in your `nuget.config` (nuget.org by default) must be reachable before the first build can even evaluate a project. A company layer goes into a company SDK that imports this one ([Publishing a company SDK](../how-tos/company-sdk.md)).

## How MSBuild finds the SDK

An `Import` with `Sdk="DragoAnt.Build.Sdk"` goes to the [NuGet SDK resolver](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk#how-project-sdks-are-resolved), which:

1. reads the version from the `msbuild-sdks` section of `global.json`, the nearest one above the project;
2. takes the package from the NuGet global-packages folder (`dotnet nuget locals global-packages --list`), or downloads it into that folder from the feeds of your `nuget.config`;
3. imports `Sdk/Sdk.props` (or `Sdk/Sdk.targets`) from it.

This happens while MSBuild evaluates a project, before `dotnet restore` runs, and once per build: every project of a build uses the same version. The version is exact: `global.json` takes no ranges and no floating versions.

When the package cannot be resolved, every case ends with `MSB4236: The SDK 'DragoAnt.Build.Sdk' specified could not be found`, preceded by the resolver's reason:

- **The version is not on the feed:** `Unable to find package DragoAnt.Build.Sdk with version (= …)` and the versions each feed has.
- **The feed cannot be reached:** `Unable to find package DragoAnt.Build.Sdk. No packages exist with this id in source(s): <source names>`, with a warning before it, `Unable to load the service index for source <feed URL>`. The error names the dead feed as if it only lacked the package; the warning is the real cause.

Check the version in `global.json` exists on your feed, that the feed is reachable, and that `nuget.config` lists it ([Troubleshooting](../troubleshooting.md#sdk-delivery)).

## Kit versions and .NET SDK versions

The version in `global.json` is the whole pin; [Installing and updating the SDK](../how-tos/install-and-update.md) changes it.

### Which version to pin

**From 11.0.0 on, the kit's major and minor version follow the newest .NET SDK it is built and tested for: kit 11.0.x is made for the .NET 11 SDK, and its patch number counts the kit's own releases on that line, not the SDK's patches or feature bands.** Pin the newest kit line for the `sdk` version in the same `global.json`; a kit line also supports the SDK line before its own (below). Releases before 11.0.0 (0.1.0 to 0.4.0) were numbered on their own and shipped plain files only ([Migrating to the SDK](../how-tos/migrating-to-sdk.md)).

### Supported .NET SDKs

A kit line `N.0.x` supports repositories on the .NET SDK `N` and the line before it, `N-1`, so a repository can update the kit first and move to a new SDK later, or the other way round. Every change to the kit runs its whole self-test on each supported SDK line, on Linux and Windows. Kit 11.0:

| .NET SDK | Target frameworks |
| --- | --- |
| `11` | `net8.0` to `net11.0` |
| `10` | `net8.0` to `net10.0` |

- **An older SDK** (9 or earlier) is not tested and not checked: it may build, or fail on the first property it does not know.
- **A newer SDK** than the kit line's own is not tested: pin the kit line made for it once it is released.
- **Target frameworks** are whatever the SDK can build; the kit's own frameworks floor is `net8.0` for xUnit v3 test projects ([`DASDKTEST005`](../reference/codes.md#dasdktest005)).

When a new .NET SDK ships, the next kit line adds it and keeps the one before: kit 12.0 will support the .NET SDK 12 and 11, and a repository on SDK 11 can move to kit 12.0 before it moves to SDK 12.

## The repository root

The kit's files sit in the package cache, so the kit finds the repository root, `DASDK_SlnFileDirectory`, from the project:

1. the value you set for `DASDK_SlnFileDirectory` before the `Sdk.props` import, if any;
2. else the folder of the **nearest `global.json`** above the project;
3. else the folder of the nearest `Directory.Build.props`.

The folder of the `.slnx` being built does not count. Everything root-relative follows the root:

| What | Where |
| --- | --- |
| Extension files: `Directory.Version.props`, `Directory.GlobalUsings.props`, … | the root; `Directory.Version.props` also in a folder between it and the projects, such as `src/`, when the root has none ([Customizing](../how-tos/customizing.md#extension-files)) |
| Local-file templates (`DASDK_Templates`) | `<root>/.msbuild/.local/` ([Local files](../reference/local-files.md)) |
| Test projects for `InternalsVisibleTo` (`DASDK_TestsDir`) | the root ([Testing](../reference/testing.md#internalsvisibleto)) |

A repository with a second `global.json` below its root (a tool folder with another .NET SDK, for example) makes that folder the root for the projects under it. Set the root yourself in that case, in `Directory.Build.props` above the `Sdk.props` import:

```xml
<PropertyGroup>
  <DASDK_SlnFileDirectory>$(MSBuildThisFileDirectory)</DASDK_SlnFileDirectory>
</PropertyGroup>
```

Give the nested `global.json` the same `msbuild-sdks` entry as well: the resolver reads only the nearest one, and without the entry evaluation stops with `MSB4236` and "no version specified in the project or global.json".

## Next steps

- [Quickstart](../quickstart.md): the first build, test and pack.
- [Installing and updating the SDK](../how-tos/install-and-update.md): move to another version, try a local build.
- [Modules](../reference/modules.md#choosing-modules): switch optional modules on, default modules off.
