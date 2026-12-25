# Migrating to the SDK

From 11.0.0 the kit ships only as the [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) package. A repository that installed the plain files with `update.sh` / `update.ps1` moves to it in one pull request:

| Installed with | The kit folder | Local-file templates |
| --- | --- | --- |
| 0.3.0 to 0.4.0 | `.mskit/` (or the name given to `--kit-dir`, recorded as `kitDir` in `kit.json`) | `.mskit/.local/` |
| 0.2.1 and earlier | `.toolkit/` | `.toolkit/.local/` |

The steps are the same for both; below, `<kit>` is your kit folder. `update.sh` is not run again: the plain files stay at the version they have until you delete them in step 5.

Two things behave differently afterwards, besides what changed between your version and 11.0.0 ([CHANGELOG](https://github.com/DragoAnt/MSBuildKit/blob/main/CHANGELOG.md)):

- **The repository root** is the folder of the nearest `global.json`, not the folder of the `.slnx` or of `<kit>` ([The repository root](../concepts/sdk.md#the-repository-root)).
- **Local-file templates** live in `.msbuild/.local/` under that root ([Local files](../reference/local-files.md)).

Work on a branch, and build and pack once **before** you start, so you have something to compare with:

```sh
cat <kit>/kit.json                         # the kit version and your optional parts
dotnet pack MyRepo.slnx -c Release -o artifacts/before
```

## 1 Move your edits out of the kit folder

The SDK has no place for edits inside the kit. If you changed a file under `<kit>/msbuild/`, move the change to a [hook or an override](./customizing.md) first, or to a [company SDK](./company-sdk.md) if it is an owner change. To find such edits, compare `<kit>/msbuild/` with the `kit/` folder of your version's release on GitHub, or run the old script's `--dry-run`, which lists the files that differ from the pinned release.

## 2 Pin the SDK

Add `msbuild-sdks` to `global.json` at the repository root (create the file if there is none):

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.Build.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

The SDK exists from 11.0.0 on, and supports the .NET SDK 11 and 10 ([Supported .NET SDKs](../concepts/sdk.md#supported-net-sdks)). The folder of this `global.json` is the repository root from now on.

## 3 Replace the two imports

```xml
<!-- Directory.Build.props: was <Import Project="$(MSBuildThisFileDirectory)<kit>/msbuild/init.props" /> -->
<Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />

<!-- Directory.Build.targets: was <Import Project="$(MSBuildThisFileDirectory)<kit>/msbuild/init.targets" /> -->
<Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" />
```

Everything you set above and below the old imports stays where it is.

## 4 Rename the properties, turn your optional parts into modules

The plain-files releases named their properties `MSKit_*` and their codes `MSKIT*`; from 11.0.0 they are `DASDK_*` and `DASDK*`, and a build that still sets an old name stops with [`DASDKCORE005`](../reference/codes.md#dasdkcore005). Change them all with the kit's tool, run once without installing it (`dnx` comes with the .NET 10 SDK and later), from a commit with the pin of step 2, which says what it moves to:

```sh
dnx DragoAnt.Build.Sdk.Tool@1.0.0 migrate . --dry-run   # every change, as file:line: old -> new
dnx DragoAnt.Build.Sdk.Tool@1.0.0 migrate .
```

It moves the old local-file folders ([step 5](#5-move-the-local-files-delete-the-kit-folder)), changes your MSBuild files, scripts, CI files, configuration and Markdown, rewrites the switches 11.0 replaced, and lists what needs you: a removed setting with what to do instead, and files that ship inside your packages ([Moving a repository](./generate-sdk.md#moving-a-repository)).

Each name in the `parts` array of `kit.json` maps to a module, switched on by a property above the `Sdk.props` import ([the table in Modules](../reference/modules.md#from-parts-to-modules)):

```xml
<!-- kit.json had "parts": ["Vcs.GitLab", "Project.CodeFixer"]; GitLab is on by default -->
<PropertyGroup>
  <DASDK_Module_Roslyn>true</DASDK_Module_Roslyn>
</PropertyGroup>
```

Default modules need nothing. `PackageAsProj` and `ProjMetadata` have no successor: remove their files from the repository.

## 5 Move the local files, delete the kit folder

```sh
git mv <kit>/.local .msbuild/.local        # only for a kit folder of another name: step 4 moved .mskit/ and .toolkit/
git rm -r <kit>
```

The kit folder holds `msbuild/`, `res/`, `kit.json`, `kit.parts` and the two update scripts; all of them go. If `<kit>/res/` holds an icon of your own that `PackageIconPath` points at, move it elsewhere in the repository and point `PackageIconPath` there first.

A repository whose templates are still in `.toolkit/.local/` or `.mskit/.local/` and that has no `.msbuild/.local/` fails the build with [`DASDKCORE003`](../reference/codes.md#dasdkcore003), so templates are never skipped silently. To keep them where they are, set `DASDK_Templates` to that folder above the `Sdk.props` import.

## 6 Fix what pointed into the kit folder

Search the repository, its scripts and its CI workflows for `<kit>/`, `kit.json` and `update.sh`:

| Was | Now |
| --- | --- |
| `<kit>/` lines in `.gitignore` and `.github/dependabot.yml`, which `update.sh` wrote | delete them |
| `pwsh <kit>/msbuild/DragoAnt.MSBuildKit.EF/scripts/<script>.ps1` | the same script in the package: `DASDK_EFScriptsDir` holds its folder; run from inside the repository it finds `ef-scripts-init.ps1` in the root as before ([EF](./ef.md)) |
| a CI step that runs `update.sh` or checks `kit.json` | nothing; the version is in `global.json` |
| `$(DASDK_ToolkitMSBuildDir)`, `$(MSKit_KitDirName)` or `<kit>/msbuild/` in your own MSBuild files | the kit's path properties ([property reference](../reference/properties.md#machine-ci-and-paths)), which point into the package; `MSKit_KitDirName` is gone |
| `MSKit_Delivery` in a condition | nothing: the SDK is the only delivery, and the property is gone |
| extension files (`Directory.Version.props`, `Directory.GlobalUsings.props`, …) next to the `.slnx` but not next to `global.json` | move them, or `global.json`, so they sit in the root |

## 7 Build and compare

Close and reopen the solution in your IDE, then:

```sh
dotnet build MyRepo.slnx -c Release
dotnet test --solution MyRepo.slnx -c Release
dotnet pack MyRepo.slnx -c Release -o artifacts/after
```

Compare the `.nuspec` inside each package in `artifacts/before` and `artifacts/after`. The `repository` element's `commit` and `branch` attributes follow the checkout; anything else that differs comes from the changes between your version and 11.0.0, listed in the [CHANGELOG](https://github.com/DragoAnt/MSBuildKit/blob/main/CHANGELOG.md). A CI runner now downloads the SDK on its first build, so its NuGet feed must be reachable; cache the NuGet global-packages folder between runs if your CI caches restores.

## Going back

Revert the pull request. The plain-files releases stay downloadable from the [releases page](https://github.com/DragoAnt/MSBuildKit/releases), and their `update.sh` keeps working at the version you had.
