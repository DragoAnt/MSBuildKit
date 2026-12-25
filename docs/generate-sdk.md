# Your own copy of the SDK

Some organisations cannot build on a third-party SDK package: every package their builds load must be their own. `da-sdk-gen generate` writes an independent copy of the kit's SDK package project under names you choose, from **one configuration file**, and your repository holds only that file, the files of your own it lists, and the generated output. A [company SDK](./company-sdk.md) is the other route: a thin package of yours that sets your defaults and imports this one.

## Which route

| | Company SDK | Your own copy |
| --- | --- | --- |
| What you publish | a few lines of your defaults | the kit under your names |
| What your builds load | your package and this one | your package only |
| A fix in the kit | change one version and republish | regenerate with the new tool, read the upgrade report, republish |
| Names in builds | `DASDK_*` properties, `DASDK*` codes | your prefixes |

**The trade-off:** a copy is yours to carry. It receives no fix until you regenerate it from a later release. Pick the company SDK unless the third-party package itself is the problem. Switching between the two: [Company modes](./company-modes.md).

## The da-sdk-gen tool

`da-sdk-gen` is the [`DragoAnt.Build.Sdk.Gen`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Gen) package, a .NET tool of the same version as the SDK; the kit ships inside it, so no checkout of the kit is needed. It is for the maintainers of a copy only: a repository that **uses** an SDK, the kit's or a copy, needs nothing but its `global.json` pin. Install it as a local tool of the copy's repository; `generate` then keeps its line of `.config/dotnet-tools.json` at the version that generated `gen/`. That manifest is the one place a copy's repository names the tool: the command `da-sdk-gen` carries the kit's word `da`, so the generated CI reads the command from the manifest, and the name scan reports the word anywhere else.

```sh
cd contoso-build-sdk
dotnet new tool-manifest
dotnet tool install --local DragoAnt.Build.Sdk.Gen --version 11.0.0
dotnet tool run da-sdk-gen generate sdk.conf
dotnet tool run da-sdk-gen pack sdk.conf 1.0.0
dotnet tool run da-sdk-gen verify dist/Contoso.Build.Sdk.1.0.0.nupkg --config sdk.conf
dotnet tool run da-sdk-gen docs sdk.conf
```

| Command | Does |
| --- | --- |
| `da-sdk-gen generate <config>` | writes `gen/` (or the folder [`generated-folder`](#the-name-of-the-generated-folder) names) beside the configuration, with the upgrade report against the `gen/` already there; sets `config-version` in the configuration and (a released tool) the tool's line of `.config/dotnet-tools.json` |
| `da-sdk-gen generate <config> --check` | writes nothing: `0` when `gen/` is what this tool and configuration generate, `1` when it differs or a generated file was edited by hand (named), `4` when a decision is needed. The generated CI job runs it |
| `da-sdk-gen generate <config> --accept-upgrade` | writes even when a decision is pending |
| `da-sdk-gen generate <config> --force` | writes over the generated files in `gen/` that were changed by hand (otherwise exit `3`); a file the generator did not write stops the run with or without it |
| `da-sdk-gen pack <config> [<version>] [--out <dir>]` | packs `gen/` into `dist/<id>.<version>.nupkg` beside the configuration, as `gen/pack.sh` does, with no shell needed; the version defaults to the `VersionPrefix` of a `Directory.Version.props` beside the configuration |
| `da-sdk-gen verify <package> --config <config>` | checks a packed SDK as a consumer receives it ([Verifying a package](#verifying-a-package)); `1` when a check fails |
| `da-sdk-gen docs <config> [--out <dir>]` | writes the docs site of the copy, `site/` by default ([The docs site](#the-docs-site)) |
| `da-sdk-gen scan <folder> [--strict]` | lists every name of the kit in a folder, for your CI: `da-sdk-gen scan gen` |
| `da-sdk-gen rename --repo <path> --config <config>` | moves the retired folders and renames the names your configuration retires in a repository; without `--config`, between two pairs of prefixes ([Renaming a repository](./company-modes.md#renaming-a-repository)) |

Exit codes of `generate`: `0` written or unchanged, `1` a configuration error, `2` a name it cannot rename or kit text left in the output, `3` `gen/` was changed by hand, `4` the upgrade needs a decision.

## The repository of a copy

```text
sdk.conf            the configuration: everything the generator needs
sdk.lock            written by generate: what gen/ was generated with, and the hash of each of its files
company/            your custom files, resources and docs pages; every file here is listed in sdk.conf
gen/                the generated package project: never edited by hand, and no copy of a company file
  Sdk.props         the SDK's entry points, one flat list of imports each
  Sdk.targets
  Contoso.Build.Core/ ...  one folder per module
  ci/               the one CI job
.config/dotnet-tools.json  the tool that generated gen/, at its exact version
```

This page and the others write `gen/` for the generated folder; [`generated-folder`](#the-name-of-the-generated-folder) gives it another name.

[`samples/CompanyCopy`](../samples/CompanyCopy/sdk.conf) is a complete example; [What a company repository contains](./company-repository.md) adds the CI.

## The configuration

One `<key> <value>` per line; `#` starts a comment. Paths are relative to the configuration's folder and stay inside it.

**As YAML.** A configuration named `*.yml` holds the same keys as YAML, and its lock takes its name: `modules.yml` and `modules.lock`. A key with one value is `key: value`; a key that repeats is a list, a map or a map of lists, two spaces a level:

```yaml
prefix: Contoso.Build
docs-page:
  - docs/start.md
module:                       # module EF out
  EF: out
microsoft:                    # microsoft framework <package id>
  framework:
    - Microsoft.EntityFrameworkCore
```

Nothing else of YAML is read: a value that starts with a YAML sign or holds `: ` goes in single quotes, and anchors, `[...]` lists and folded text are refused with their line.

| Key | Value | Required |
| --- | --- | --- |
| `prefix` | the prefix of the package id and the module folders, `Contoso.Build`: the package is `Contoso.Build.Sdk`, the folders `Contoso.Build.Core`, … | yes |
| `manufacturer`, `full-manufacturer` | the default `Authors` and `Company` of your packages | `manufacturer` |
| `property-prefix` | your property prefix, `CTSDK_` (a letter, letters, digits or `_`, ending in `_`) | yes |
| `code-prefix` | your warning and error code prefix, `CTSDK` | yes |
| `ci` | `github`, `gitlab`, both or `none`, each on by default (a module reads only its own CI): a copy holds nothing of a CI vendor it does not name | yes |
| `help-url` | where the codes' help links point, an `http(s)` URL; without it no code carries a help link | no |
| `license` | an SPDX expression: the default `PackageLicenseExpression` of your packages and the licence of the SDK package; without it, neither has one | no |
| `warnings-as-errors true\|false\|unset` | the default `TreatWarningsAsErrors` of your repositories, `true` unless you say otherwise. With `true`, a NuGet advisory (`NU1901` to `NU1904`) stays a warning. The Packaging module writes XML documentation, so with `true` a public member without a comment (`CS1591`) stops the build: document it, or add `CS1591` to `NoWarn` in a custom file | no |
| `packable true\|false` | the default `IsPackable`: `false` unless you say `true` | no |
| `stable-branches <regex>` | the branches whose builds are stable versions (`<prefix>IsStableBranchRegex`), `^main$` by default | no |
| `version-strategy <name>` | the default [version strategy](./versioning.md#other-strategies), `ReleaseTag` by default | no |
| `owner-defaults keep\|none` | `none`: the packages built on the SDK get no name, copyright, licence or icon from it, only the SDK package itself does; `keep` by default | no |
| `icon` | a PNG for the default package icon, packed from where it is at `Sdk/res/` | no |
| `module <Module> on\|off\|out` | a module's default: on, off (shipped, a repository switches it on) or left out of the copy | no |
| `feature <Module>.<Feature> in\|out` | a feature left out: the lines of the module that make it, and every property, code and target they set, are not in the copy | no |
| `family <Name> <version property> [<default>]` and `family-packages <Name> <id>...` | an implicit package family ([Implicit packages](./implicit-packages.md#families)) | no |
| `rename <kit name> <new name> [refuse]` | a kit property under a name of yours: `rename IsStableBranchRegex CTSDK_StableBranchRegex`; with `refuse`, its kit spelling under your prefix fails with `<CODE>CORE005` | no |
| `retired <old name>[\|<other spelling>...] <new name>\|- [<code>] [<what to do instead>]` | a name your repositories used before (each spelling after `\|` too): setting it fails with `<CODE>CORE005`, or the code you give, naming the new one (`-`: removed, nothing replaces it); it takes the name out of a `retired-prefix` group. A name the SDK sets itself is refused: `rename` that setting first | no |
| `retired-text <code> <message>` | the message of a code's group: `{old}` and `{new}` (one error per name), `{list}` (the names), `{pairs}` (`old is now new; …`), `{removed}` (each as `name (what to do)`: the spelling that was set, and the first spelling of its `retired` line after it where they differ), or `{list:<format>}` with `%(Identity)`, `%(Shown)`, `%(Now)`, `%(Note)`; `\n` starts a line | no |
| `retired-per-name <code>...` | these codes report one error per name instead of one listing the names; the default message names the old and the new spelling | no |
| `own-check <code>...`, `own-check <code> as <your code>` | checks a file of yours raises instead of the SDK, with your own text, severity or condition ([A check of your own](#a-check-of-your-own)) | no |
| `package-versions central\|always` | `always`: the packages of the families and of the Microsoft lists are `PackageVersion` items in every project, for a tool or a check that reads them; `central`, the default: only under central package management, where NuGet reads them. The Testing module's versions do not follow it: without central package management they go onto the references | no |
| `retired-prefix <old prefix> [<code>]` | a property prefix your repositories used before: every public property and item set under it fails with `<CODE>CORE005`, or the code you give | no |
| `retired-env-exempt <old name>...` | old names a CI still exports: refused when set, but not when the value is the environment variable's | no |
| `old-part-switches all\|<part>...` | the part switches of the kit's releases before modules (`<prefix>Part_EF`, …) that fail with `<CODE>CORE007` naming the module; none unless listed | no |
| `custom <hook> <file>` | a `.props` or `.targets` of yours, packed from where it is as `Sdk/custom/<file>` and imported at the hook ([Custom files](#custom-files)) | no |
| `custom-hooks <folder>` | instead of `custom` and `resource` lines: the folder whose four hook files the SDK imports when present, and which the package carries whole ([Registering the files by hand](#registering-the-files-by-hand-four-hook-files)) | no |
| `custom-private <Name>_` | the sub-namespace of private names your custom files may define, `_<property prefix><Name>_…` | no |
| `microsoft <list> <id>...`, `microsoft-lists move\|replace` | the Microsoft module's package lists ([Implicit packages](./implicit-packages.md#microsoft)) | no |
| `resource <file>` | a file your custom files read, packed as `Sdk/custom/<file>`, not imported | no |
| `package-url <url>\|ci`, `package-description <text>`, `package-tags <tags>` | the SDK package's own `PackageProjectUrl` and `RepositoryUrl` (`ci`: the packing run's repository URL, with `.git`, its branch and commit, from the CI vendors of `ci`; no project URL), description and tags | no |
| `copyright <text>` | the default `Copyright` of your packages | no |
| `ci-host <host>` | the host of a self-hosted GitLab, for Source Link and release-notes links when the CI's variables do not name it (`<prefix>GitLabHost`) | no |
| `build-number counter\|id` | the CI number `{buildNumber}` takes: the per-project counter (`CI_PIPELINE_IID`, `GITHUB_RUN_NUMBER`, the default) or the instance-wide id (`CI_PIPELINE_ID`, `GITHUB_RUN_ID`) | no |
| `build-only-packages <id>...` | the packages `Core.BuildOnlyPackages` keeps from the consumers of a package, instead of the kit's list | no |
| `retired-folder <old> <new> [<code>] [always\|if-new-missing] [<text>]` | a folder your repositories had before: a build fails with `<CODE>CORE006`, or the code you give, while it is there (`if-new-missing`: only while the new one is missing), with your text if you give one (`{old}`, `{new}`, and `{old-path}` / `{new-path}`, the full path with a trailing slash). Every guard reports, and the build stops with the last one before it writes a file; `da-sdk-gen rename --config` moves it | no |
| `generated-folder <name>` | the folder beside the configuration the copy is generated into, `gen` by default ([The name of the generated folder](#the-name-of-the-generated-folder)) | no |
| `packing-files on\|out` | `out`: no `ci/` and no `pack.sh` in the generated folder, for a company whose own CI packs `<folder>/<id>.csproj`; `da-sdk-gen pack` still works (`on` by default) | no |
| `local-folder <name>` | the folder at a repository's root that holds what the repository customizes (`<name>/.local/`, `<name>/.init/`), `.msbuild` by default; every read, message and doc line of the copy uses it, and the SDK writes `<name>/README.md` with the link to your docs site when it is missing | no |
| `old-local-folder <name>[/<subfolder>] [<code>] [always\|if-new-missing] [<text>]` | an earlier name of that folder (or of one subfolder of it, `.msbuild/.local`; a `.local` one only while `<prefix>Templates` has its default): a repository that has it and not the new one (`always`: whenever it has it) fails with `<CODE>CORE006`, or the code you give, naming the `git mv` that fixes it, or with your text; `da-sdk-gen rename --config` moves it | no |
| `local-folder-readme <file>` | your text for `<folder>/README.md` instead of the kit's; `{docs-url}`, `{package}` and `{folder}` are replaced | no |
| `deferred-variable <name>...`, `deferred-version run-number\|version-prefix`, `deferred-text <message>` | CI variables or properties of yours that mark a deferred build (any of them), and what a deferred build packs: a placeholder until its run number comes (the default) or `VersionPrefix`, and the `<CODE>VER008` message (`{prefix}`, `{version}`, `{project}`) ([Deferred versions](./versioning.md#deferred-versions)) | no |
| `rename-target <target of the copy> <new name>` | a target under the name your own checks or callers use | no |
| `docs-url <url>` | the root of your docs site: the folder README links it, and `help-url` defaults to its `codes.html` | no |
| `tests-csproj-switch read\|refuse` | `refuse`: a csproj's own `<IsTestsProject>` is not read and fails with `<CODE>TEST013`; a test project is one by its name or by importing `$(TestsProjectCommonPropsPath)` | no |
| `docs-page <file>.md` | a Markdown page of yours on the docs site | no |
| `verify <file>.sh\|.ps1` | a check of yours that `da-sdk-gen verify` runs with the package path and a consumer folder; it passes with exit `0` | no |
| `package-props <file>` | package settings of your own for the generated project, beyond the keys above | no |
| `readme <file>` | the package readme, instead of the generated one | no |
| `notice keep\|omit` | the licence notice ([The licence](#the-licence)); `keep` by default | no |
| `config-version <n>` | the version of these keys the configuration is written for; `generate` writes it ([The configuration's version](#the-configurations-version)) | no |

A name in the configuration may be written with XML character references, `retired-prefix M&#83;Kit_` (each reference stands for one character: `&#83;` is `S`), so the file never spells it and a scan of your repository for that name stays clean; the tool reads the name it stands for. A code you give is one of your own, `<code prefix><FAMILY><nnn>`: each code reports its own group of names, so a company keeps the codes its repositories already know.

A copy gets none of the kit owner's defaults. Its own come from the keys above and from your custom files; a value a custom file sets before the SDK's props wins over a key ([who sets what](./customizing.md#the-owner-layer)). The Packaging module fills a package's metadata for `IsPackable=True` projects, so a copy whose libraries are packages says `packable true`, as [`samples/CompanyCopy`](../samples/CompanyCopy/sdk.conf) does.

### Custom files

A custom file is how your own MSBuild goes into the copy; `gen/` is rewritten on every run, so nothing else survives there. The rule is short and strict:

- **Four hooks.** `props-before` (before the SDK's props: your defaults, written with `Condition="'$(X)'==''"` so a repository can still override them), `props-after` (after them: values that read the SDK's), `targets-before` and `targets-after` (around the SDK's targets).
- **Line order is import order.** Within a hook the files load in the order of their `custom` lines; nothing else decides the order.
- **Every file is listed.** Every file under `company/` is a `custom`, `resource`, `icon`, `readme`, `docs-page`, `verify` or `package-props` line; an unlisted file, or a listed file that is missing, fails the run.
- **Add, never replace.** A custom file may not redefine a target of the SDK (hook into it with `BeforeTargets` / `AfterTargets`) or set a private property of it (`_<prefix>…`); the run fails with the file and line. Private names of your own go under the namespace `custom-private` reserves: with `custom-private Co_`, a custom file may define `_CTSDK_Co_Refused`, never one of the SDK's own `_CTSDK_…` names, and the run fails if the SDK itself has a name there.

```text
custom             props-before   company/defaults.props
custom             props-before   company/names.props
custom             targets-after  company/packaging.targets
resource           company/scripts/sign.ps1
```

`gen/Sdk.props` and `gen/Sdk.targets` are then the whole load order, one flat list each, top to bottom: `company/defaults.props`, `company/names.props`, the SDK's own props of every module kept, in the kit's fixed order; the SDK's targets, then `company/packaging.targets`. A repository's own `<prefix>BeforeInitProps` and friends (the feature `Core.InitHooks`) load just inside your hooks.

The files stay where you keep them: `gen/` holds no copy of them. The package project includes each one by link at `Sdk/custom/<path>` (the icon at `Sdk/res/`, the readme at the package root), so an edit to a company file needs no generate; the next pack carries it.

#### Registering the files by hand: four hook files

Instead of the `custom` lines, `custom-hooks <folder>` lets you register the files yourself. The SDK then imports four fixed files of that folder when they exist, one per hook, and you import whatever you want from them, in your own order:

| Hook | File |
| --- | --- |
| `props-before` | `<folder>/before-sdk.props` |
| `props-after` | `<folder>/after-sdk.props` |
| `targets-before` | `<folder>/before-sdk.targets` |
| `targets-after` | `<folder>/after-sdk.targets` |

```text
custom-hooks       company/msbuild
```

```xml
<!-- company/msbuild/before-sdk.props -->
<Project>
  <Import Project="$(MSBuildThisFileDirectory)defaults.props" />
  <Import Project="$(MSBuildThisFileDirectory)names.props" />
</Project>
```

The package carries the whole folder, so adding or reordering a file needs no tool run at all. The checks still apply whenever the tool runs (`generate`, `generate --check`, `verify`): they follow the hook files' `Import` elements (`$(MSBuildThisFileDirectory)` and relative paths) to find your files, report a `.props` or `.targets` file of the folder that no hook reaches and an import that leaves the folder, and refuse a redefined SDK target or a private SDK name as for a `custom` line. `custom-hooks` and `custom` / `resource` lines do not mix.

**The `custom` lines are the recommended way**: the whole order is visible in one file, `sdk.conf`, and the docs site lists each file at its hook. Take the hook files when your files change more often than your SDK is regenerated.

### A check of your own

`own-check CTSDKVER001` takes a check out of the SDK's hands: its `Error` or `Warning` is not in the copy, and a custom file of yours raises the code, with your own text, severity and condition. `own-check CTSDKOVR004 as CTSDKVER010` does the same for a file that raises it under a code of yours.

```xml
<!-- company/checks.targets, a targets-after file -->
<Target Name="RestrictManualVersion" BeforeTargets="CoreCompile">
  <!-- doc: A project sets its own version. The release tag gives it. -->
  <Warning Condition="'$(ProjectVersion)'!=''" Code="CTSDKVER001" HelpLink="$(CTSDK_CodesHelpBaseUrl)#ctsdkver001" Text="..." />
</Target>
```

- **A check never disappears in silence.** The run fails for a code the SDK does not have or this copy does not raise, and for one that no `Error` or `Warning` of a `custom` or `resource` file raises. To leave a check out, leave its feature out.
- **The target goes too** when it holds nothing but such checks and nothing else in the SDK uses it, so your file may define a target of its name. Otherwise it stays, and your target needs another name.
- The codes page of the docs site lists the code with your message and your `doc` comment, and the upgrade report does not count it as removed.
- The guards for old names, part switches and folders (`CORE005` to `CORE007`) take your code and text from their own lines, and the codes of the EF scripts stay with the scripts.

### Modules and features

Every module and feature of the kit is in the copy unless the configuration says otherwise; `sdk.lock` lists what the copy has. The features are named on each module's page, for example `Core.TfmRoutine` on [Build](./build.md). A feature left out leaves no line, file, property, code or startup target behind.

## The name of the generated folder

`generated-folder src` generates the copy into `src/` instead of `gen/`. `generate`, `--check`, `pack`, `verify`, `docs` and `rename --config` use it, and so do `pack.sh` and the CI files in it (`src/ci/gitlab-ci.yml`, `./src/ci/github`).

The value is one plain folder name. The run refuses a path, `..`, `.git` and the other folders with a use of their own (`company`, `.config`, `dist`, `site`, `bin`, `obj`, `.github`, `.gitlab`, the `local-folder`), a folder that holds a file the configuration names, and a folder with files the generator did not write or with the copy of another configuration. `--force` does not delete files the generator did not write in such a folder.

**Moving a copy.** Change the key and run `generate`. It compares with the copy in the old folder for the upgrade report, writes the new folder and deletes the generated files of the old one.

- A generated file edited by hand in the old folder stops the run with exit `3`, as always.
- A file the generator did not write stays where it is, and the run names it: move it out and delete the folder.
- Until you run it, `generate --check` fails and says that the copy is still in the old folder.
- Change what names the old folder yourself: the `include` or `uses` line of your CI file, `.gitignore`, your scripts and readme.

**A name that looks like sources.** People edit a folder called `src`. So in a folder with a name of its own, every text file but the licence notice says at its top that it is generated. The files in `gen/` say nothing of it; there the folder's name does.

## Regenerating and the upgrade report

Regenerate after every kit release, with that release's tool. Before it writes, `da-sdk-gen generate` compares the new output with the `gen/` already there and prints an **upgrade report**: per module, the files added, removed and changed, and the public properties, items and codes added, removed and renamed, each with its feature. With no change it says so in one line.

```text
da-sdk-gen generate: upgrade report, kit v11.0.0 -> v11.1.0:
  Packaging
    changed  Contoso.Build.Packaging/Packaging.props
    property added    CTSDK_NewSwitch (feature Packaging.NuGetAudit)
    property removed  CTSDK_ReleasesUrl
  Core
    default changed   CTSDK_VersionStrategy: SemVer -> ReleaseTag
  DECIDE: property removed CTSDK_ReleasesUrl, but company/releases.props:3 still uses it
  DECIDE: default changed CTSDK_VersionStrategy: SemVer -> ReleaseTag, for every repository that sets none, and sdk.conf does not say which; write 'version-strategy SemVer' to keep the old one or 'version-strategy ReleaseTag' to take the new one
```

A removed or renamed name that your configuration, a custom file or `package-props` still uses needs **your decision**; an item that only lists the name to refuse it (`Include="CTSDK_X"`, a guard of your own) and a `retired` line do not count as a use. So does a **default that changed** (`TreatWarningsAsErrors`, `IsPackable`, the stable branches, the version strategy) while neither the configuration nor a custom file says which one you want. The run writes nothing and exits with `4`. Change your files, or pass `--accept-upgrade` to write anyway.

**The lock.** `generate` writes one file beside the configuration, named after it (`sdk.conf`: `sdk.lock`; `modules.yml`: `modules.lock`): the kit version and commit the copy came from, the tool version with the SHA-256 of its content and whether it was a release or a local build (which cannot be reproduced from a release), each module with its version, the features, and the SHA-256 of every generated file, sorted by path. What it says is checked before anything is deleted or moved by it: a lock that is edited, half merged or of another configuration stops the run. Two configurations beside each other need two names (`a.yml`, `b.yml`). Commit it with the generated folder; `gen/` holds nothing but the package project. `generate --check` names a generated file edited by hand.

### The configuration's version

`generate` writes `config-version <n>` into the configuration. When a key changes in a later tool, the tool's table of changed keys names it for a configuration written for an older version, with what to write instead, never as a bare "unknown key":

| Since | Key | What to write instead |
| --- | --- | --- |
| 2 | `package-id` | nothing: the package id is `<prefix>.Sdk`; delete the line (reported at any version) |
| 3 | `help-url` naming the docs site | `docs-url <url>`; `help-url` names the codes page a `HelpLink` opens |
| 4 | the tool's command `sdkgen` in a value | `da-sdk-gen`, run through `.config/dotnet-tools.json` |

A configuration with a newer `config-version` than the tool knows stops the run: update the tool. The kit's renames between releases are listed in its `kit.renames`, so a rename reads as one in the report.

## Retired names have one home

Every old name lives in the configuration: `retired`, `retired-prefix`, `rename ... refuse`, `old-part-switches` and `retired-folder`. From those lines the generator writes the guard that stops a build setting one, and `da-sdk-gen rename --repo <path> --config sdk.conf` reads the same lines to rename them in a repository: there is no name map and no rename script of your own to keep in step. It first moves the old local-file folders (`.toolkit/.local/`, `.toolkit/.init/`, the kit's before 11.0, and each `retired-folder`) at the root and at every nested build root with a `global.json`: `git mv` for a tracked file; when the new folder exists, file by file, a file it already has with the same content is dropped and one with other content stays in place as a `conflict` (exit `4`). `--dry-run` prints every change and writes nothing.

## Verifying a package

`da-sdk-gen verify <package> --config sdk.conf` restores the package the way a repository receives it, from a feed of its own into a package folder of its own (never your machine's global cache), into scratch projects it creates and deletes, and checks it against the configuration: the package type, id and version (`--expect-version`), the package's `Sdk/` against `gen/` and your company files byte for byte, which modules are in and their defaults, the families and Microsoft lists, the retired-name, old-part-switch and old-folder guards with the codes the configuration gives, the custom files imported at their hooks in order (with `custom-hooks`: every file the hook files reach), and that no company file redefines an SDK target or private name. Each `verify <file>` line of the configuration then runs, with the package path and the consumer folder as its arguments. Every check prints `ok:` or `FAIL:`; exit `1` when one failed.

## The docs site

`da-sdk-gen docs sdk.conf --out public` writes a static site of the copy, plain HTML with relative links that GitLab Pages or GitHub Pages serve as is: the modules and features in it, every public property and item with its default, module and feature, every code with its message, cause and fix, your custom files and your `docs-page` pages. A section exists only for what the copy has, nothing names a module it leaves out, and nothing names the kit. Set `help-url` to the site's `codes.html`, and every code's `HelpLink` lands on its section (`codes.html#ctsdkver006`).

A custom file documents itself with `<!-- doc: ... -->` comments: one at the top of the file, one right above a property it sets, and one right above an `Error` or `Warning`, whose code the codes page lists.

```xml
<Project>
  <!-- doc: Contoso's defaults, imported before the SDK's props. -->
  <PropertyGroup>
    <!-- doc: The branches whose builds are stable versions. -->
    <CTSDK_StableBranchRegex Condition="'$(CTSDK_StableBranchRegex)'==''">^(main|release/.+)$</CTSDK_StableBranchRegex>
  </PropertyGroup>
</Project>
```

## No name of the kit

A copy carries no name of the kit: not in a file name, not in a file, not in your custom files. The generator stops when one is left, and `da-sdk-gen scan gen` runs the same check in your CI. The licence notice is exempt unless `--strict`. The guard lines of `<CODE>CORE005` write every old spelling with a character reference (`&#77;SKit_…`), so a copy holds no retired prefix either.

## Folder names that stay

Before 11.0 the local-file templates lived in `.toolkit/.local/` or `.mskit/.local/`, and a repository that still has one of them fails with `<CODE>CORE003` until they move (the feature `Core.LegacyLocalFolders`). These names are folders on disk, not the kit's brand: every copy looks for them as they are, and the SDK puts the second name together when a project loads, so the copy holds it nowhere.

## The licence

The kit is under the [MIT licence](../LICENSE). It permits using, copying, modifying, merging, publishing, distributing, sublicensing and selling copies, renamed ones included, on one condition: "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software." The licence asks nothing else: no attribution in names, documentation or builds. The software comes "as is", without warranty.

So the copy keeps that notice: `gen/THIRD-PARTY-NOTICES.txt` is the kit's `LICENSE`, unchanged, packed at the package root. It is the one file that names the kit's copyright holder. `notice omit` leaves it out, and then nothing is exempt from the name scan. The MIT licence requires the notice in every copy unless the copyright holder has granted otherwise, and the generator cannot check whether that is so. The licence of your own package is your `license` key.
