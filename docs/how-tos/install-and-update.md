# Installing and updating the SDK

The kit is one NuGet package pinned in `global.json`, so installing and updating it are edits of files you already have. [SDK delivery](../concepts/sdk.md) explains how the package is found and loaded.

## Installing the SDK

The [quickstart](../quickstart.md#installing-the-sdk) has the three files to create at the repository root. Two choices they leave to you:

- **Your own settings** go into the same two `Directory.Build.*` files: repository-wide choices **above** the `Sdk.props` import, so they win over the kit's defaults ([Customizing the defaults](./customizing.md#overriding-a-default)), module switches included ([Choosing modules](../reference/modules.md#choosing-modules)).
- **[Central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management)** in `Directory.Packages.props` is recommended but not required: the kit gives its test and Roslyn packages their versions either way, as central `PackageVersion` items or on the references themselves.

A repository with the plain files of 0.4.0 or earlier (`.mskit/` or `.toolkit/`) follows [Migrating to the SDK](./migrating-to-sdk.md) instead. Those releases came as files that `update.sh` / `update.ps1` installed into the repository; 11.0.0 ships only the SDK, and a plain-files install keeps working at the version it has but is not updated any more.

## Updating the SDK

1. Read what changed on the [releases page](https://github.com/DragoAnt/MSBuildKit/releases).
2. Change the version in `global.json` and commit it.
3. Build. On the command line the new pin took effect on the next `dotnet build` without anything else (measured). An IDE resolves SDKs when it loads the solution, so close and reopen it there; `dotnet build-server shutdown` may help an IDE or a long-lived build server that still shows the old version (not verified).

Which version fits your .NET SDK: [Kit versions and .NET SDK versions](../concepts/sdk.md#kit-versions-and-net-sdk-versions).

## Checking the loaded version

To see which version a project loaded and from where:

```sh
dotnet msbuild src/MyLibrary/MyLibrary.csproj -getProperty:TestsProjectCommonPropsPath
```

The answer is a file of the package in the NuGet packages folder, `~/.nuget/packages/dragoant.build.sdk/<version>/Sdk/…`; the version is part of the path. `dotnet msbuild <csproj> -preprocess:all.xml` writes every imported file with its path.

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

Set `"DragoAnt.Build.Sdk": "0.0.0-local.1"` in the consumer's `global.json` and build with `NUGET_PACKAGES` pointing at a folder of its own, so the local package never lands in the machine's global-packages folder, where every other build would find it. Use a new version for every pack: a version already in the packages folder is never downloaded again, so a repack under the same version is not seen. Remove the source and that folder when you are done.

## No separate tool

Earlier development builds carried `mskit-manager`, a .NET tool meant to install, update and migrate the kit. It was never published and is gone; each of its jobs has a plainer home:

| The tool's job | Now |
| --- | --- |
| `status`: which kit version a repository uses | the `msbuild-sdks` entry in `global.json` |
| install and update the kit | one version in `global.json` |
| choose parts, with company and team defaults and parts a company locks | `DASDK_Module_<Name>` properties; a [company SDK](./company-sdk.md) sets the company's defaults, and a repository overrides them in `Directory.Build.props` |
| migrate a repository | [Migrating to the SDK](./migrating-to-sdk.md), step by step |
| an install manifest and `kit.json` schema 2 | not needed: the SDK package is the manifest |

A company that must stop repositories from switching a module back can check it in its own SDK's `Sdk.targets` and fail the build ([Company SDK](./company-sdk.md#enforcing-a-module)).
