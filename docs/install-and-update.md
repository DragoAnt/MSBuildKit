# Install and update

The kit comes two ways, built from one source tree: as the [`DragoAnt.MSBuildKit.Sdk`](https://www.nuget.org/packages/DragoAnt.MSBuildKit.Sdk) package, an MSBuild SDK pinned in `global.json` (the default), or as plain files in your repository's `.toolkit/` folder, installed by a script. [SDK delivery](./sdk.md#sdk-or-plain-files) compares the two.

## SDK

| To | Do |
| --- | --- |
| install | add `"msbuild-sdks": { "DragoAnt.MSBuildKit.Sdk": "<version>" }` to `global.json`, import `Sdk.props` / `Sdk.targets` from `Directory.Build.props` / `Directory.Build.targets`, and add a `Directory.Packages.props` ([Getting started](./getting-started.md#1-install)) |
| move to another version | change the version in `global.json` and reload the solution ([Pinning and updating](./sdk.md#pinning-and-updating)) |
| add or remove a part | set `MSKit_Part_<Name>` in `Directory.Build.props` above the `Sdk.props` import ([Choosing parts](./parts.md#choosing-parts)) |
| try a local build of the kit | pack it with `tools/pack-sdk.sh` and use a local feed ([Testing a local build](./sdk.md#testing-a-local-build)) |
| switch a repository from plain files | [Migrating to the SDK](./migrating-to-sdk.md) |

## Plain files

The vendored alternative: every kit file lives in `.toolkit/` and is reviewed in pull requests like any other change, and a build restores nothing of the kit. It is installed and updated by one script, `update.sh` (POSIX `sh`) or its twin `update.ps1` ([PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell)); both produce the same `.toolkit/`.

### First install

From the repository root:

```sh
curl -fsSLO https://github.com/DragoAnt/MSBuildKit/releases/latest/download/update.sh
sh update.sh && rm update.sh
```

```powershell
Invoke-WebRequest https://github.com/DragoAnt/MSBuildKit/releases/latest/download/update.ps1 -OutFile update.ps1
pwsh ./update.ps1; Remove-Item update.ps1
```

The script downloads the latest release, checks its SHA-256, and writes:

| Path | What |
| --- | --- |
| `.toolkit/msbuild/` | the kit: one folder per [part](./parts.md) and the `init.props` / `init.targets` entry points |
| `.toolkit/res/package.icon.png` | the package icon |
| `.toolkit/kit.json` | the pinned version, its SHA-256 and your optional parts |
| `.toolkit/kit.parts`, `.toolkit/update.sh`, `.toolkit/update.ps1` | the part list and the update scripts |
| `Directory.Build.props`, `Directory.Build.targets` | only when missing: one import each |

If the two `Directory.Build.*` files already exist, the script prints the line each needs instead of editing them:

```xml
<!-- Directory.Build.props -->
<Import Project="$(MSBuildThisFileDirectory).toolkit/msbuild/init.props" />
<!-- Directory.Build.targets -->
<Import Project="$(MSBuildThisFileDirectory).toolkit/msbuild/init.targets" />
```

Commit `.toolkit/` with the rest of the repository. A copy of each script lives in `.toolkit/` after the first install:

```sh
sh .toolkit/update.sh                         # reinstall the version pinned in .toolkit/kit.json
sh .toolkit/update.sh --version 0.2.1         # move to another version
sh .toolkit/update.sh --add EF --dry-run      # preview adding an optional part
sh .toolkit/update.sh --remove EF             # uninstall it again
```

### Options

| `update.sh` | `update.ps1` | Meaning |
| --- | --- | --- |
| `--version X.Y.Z` | `-Version` | The kit version to install; a leading `v` is ignored. Default: the version in `.toolkit/kit.json`, else the latest release |
| `--add PART` | `-Add` | Install an optional part; repeat for several. Parts it requires come with it |
| `--remove PART` | `-Remove` | Uninstall an optional part; a default part cannot be removed |
| `--dry-run` | `-DryRun` | List the files under `.toolkit/msbuild/` that would be added, removed or changed, and change nothing |
| `--source DIR\|ZIP` | `-Source` | Install a local build of the kit: a folder holding `.toolkit/msbuild/init.props`, or a release zip |
| `--sha256 HEX` | `-Sha256` | The SHA-256 the release zip (or a `--source` zip) must have |
| `--repo OWNER/NAME` | `-Repo` | The GitHub repository to download from. Default: the one in `kit.json`, else `DragoAnt/MSBuildKit` |
| `--root DIR` | `-Root` | The repository root. Default: the current folder |

**Moving to the newest release:** once `kit.json` exists, a run without `--version` reinstalls the pinned version. Pass the version you want; the [releases page](https://github.com/DragoAnt/MSBuildKit/releases) lists them, with what changed.

### What a run checks and writes

1. It downloads `msbuildkit-<version>.zip` and its `.sha256` from the release, and stops unless the zip matches the published hash. When the version is the one already pinned, the zip must also match the `sha256` in `kit.json`, so a release replaced after you installed it is refused.
2. It selects the parts: every default part, the optional parts recorded in `kit.json`, plus `--add`, minus `--remove`, plus everything those require ([Parts](./parts.md)).
3. It replaces `.toolkit/msbuild/` with the selected parts, copies `.toolkit/res/`, `.toolkit/kit.parts` and the two update scripts, and rewrites `kit.json`.
4. It creates `Directory.Build.props` and `Directory.Build.targets` when they are missing; when they exist without the kit import, it prints the line to add.

`.toolkit/.local/` and every other file of yours are left alone. `--dry-run` reports step 3 for `.toolkit/msbuild/` only and writes nothing.

### `kit.json`

```json
{
  "repository": "DragoAnt/MSBuildKit",
  "version": "0.2.1",
  "sha256": "<sha-256 of msbuildkit-0.2.1.zip>",
  "parts": ["PackageAsProj", "EF"]
}
```

Commit it with `.toolkit/`. `parts` lists only the optional parts you chose; default parts are always installed. A `--source` install records the local build's version (or `0.0.0-local`) and the zip's hash, empty for a folder.

### Installing a local build

To try a change to the kit in a consumer repository before it is released:

```sh
sh <kit-checkout>/kit/.toolkit/update.sh --source <kit-checkout>/kit --root <consumer>
```

`tools/pack-kit.sh <version>` in the kit repository builds the same zip a release publishes ([CONTRIBUTING.md](../CONTRIBUTING.md)).

### Updating from 0.2.0 or earlier

An update started from 0.2.0 or earlier still runs the old script, which can stop with a `syntax error` after copying the files and before writing `kit.json` when the new `update.sh` differs in length (a CRLF checkout does). Run the same command once more; updates started from 0.2.1 on finish in one run.

## No separate tool

Earlier development builds carried `mskit-manager`, a .NET tool meant to install, update and migrate the kit. It was never published and is gone; each of its jobs has a plainer home:

| The tool's job | Now |
| --- | --- |
| `status`: which kit version a repository uses | the `msbuild-sdks` entry in `global.json`, or `version` in `.toolkit/kit.json`; a build reports `MSKit_Delivery` |
| install and update the kit | SDK: one version in `global.json`. Plain files: `update.sh` / `update.ps1` |
| choose parts, with company and team defaults and parts a company locks | `MSKit_Part_<Name>` properties; a [company SDK](./company-sdk.md) sets the company's defaults, and a repository overrides them in `Directory.Build.props` |
| migrate a repository | [Migrating to the SDK](./migrating-to-sdk.md), step by step |
| an install manifest and `kit.json` schema 2 | not needed: the SDK package is the manifest, and plain files keep `kit.json` as above |

A company that must stop repositories from switching a part back can check it in its own SDK's `Sdk.targets` and fail the build ([Company SDK](./company-sdk.md#enforcing-a-part)).
