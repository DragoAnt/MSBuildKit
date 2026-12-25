# Install and update

The kit is the [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) package, an MSBuild SDK pinned in `global.json`. No kit file is committed to your repository; [SDK delivery](./sdk.md) explains how the package is found and loaded.

| To | Do |
| --- | --- |
| install | add `"msbuild-sdks": { "DragoAnt.Build.Sdk": "<version>" }` to `global.json`, and import `Sdk.props` / `Sdk.targets` from `Directory.Build.props` / `Directory.Build.targets` ([Getting started](./getting-started.md#1-install)) |
| move to another version | change the version in `global.json` and reload the solution ([Pinning and updating](./sdk.md#pinning-and-updating)) |
| switch a module on or off | set `DASDK_Module_<Name>` in `Directory.Build.props` above the `Sdk.props` import ([Choosing modules](./modules.md#choosing-modules)) |
| try a local build of the kit | pack it with `tools/pack-sdk.sh` and use a local feed ([Testing a local build](./sdk.md#testing-a-local-build)) |
| move off the plain files of 0.4.0 and earlier (`.mskit/` or `.toolkit/`) | [Migrating to the SDK](./migrating-to-sdk.md) |

Releases up to 0.4.0 also came as plain files that `update.sh` / `update.ps1` installed into the repository. 11.0.0 ships only the SDK; a plain-files install keeps working at the version it has, and is not updated any more.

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
