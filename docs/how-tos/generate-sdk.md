# Generating your own copy of the SDK

Some organisations cannot build on a third-party SDK package: every package their builds load must be their own. `da-sdk generate` writes an independent copy of the kit's SDK package project under names you choose, from **one configuration file**, and your repository holds that file, your own files in `company/`, and the generated output. A [company SDK](./company-sdk.md) is the other route: a thin package of yours that sets your defaults and imports this one, and the better one unless the third-party package itself is the problem ([Company modes](../concepts/company-modes.md)).

## The da-sdk tool

`da-sdk` is the [`DragoAnt.Build.Sdk.Tool`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Tool) package, a .NET tool with [a version of its own](#the-tool-and-the-content). What it generates from, the **content**, is the package `DragoAnt.Build.Sdk` at the version your `sdk.yml` pins. It is for the maintainers of a copy: a repository that **uses** an SDK, the kit's or a copy, needs nothing but its `global.json` pin, and the tool once, to [move to it](#moving-a-repository). Install it as a local tool of the copy's repository; the tool manifest then pins the tool, and `sdk.yml` the content:

```sh
cd contoso-build-sdk
dotnet new tool-manifest
dotnet tool install --local DragoAnt.Build.Sdk.Tool --version 1.0.0
dotnet tool run da-sdk generate sdk.yml
dotnet tool run da-sdk test sdk.yml
dotnet tool run da-sdk pack sdk.yml 1.0.0
```

| Command | Does |
| --- | --- |
| `da-sdk generate <config>` | writes `gen/` (or the folder [`generated-folder`](#the-name-of-the-generated-folder) names) and the lock beside the configuration, and lists the files that changed |
| `da-sdk generate <config> --check` | writes nothing: `0` when `gen/` is what this tool and configuration generate, `1` when a file or the lock differs |
| `da-sdk generate <config> --force` | writes over the generated files that were changed by hand (otherwise exit `3`); a file the generator did not write stops the run with or without it |
| `da-sdk update <config> [<version>]` | pins another content, the newest stable one unless you name a version, and generates ([Updating](#updating)) |
| `da-sdk test <config> [--package <nupkg>]` | checks the copy and its package, your own tests included ([Testing a copy](#testing-a-copy)); `1` when a check fails |
| `da-sdk pack <config> [<version>] [--out <dir>]` | packs `gen/` into `dist/<id>.<version>.nupkg` beside the configuration; the version defaults to the `VersionPrefix` of a `Directory.Version.props` beside the configuration |
| `da-sdk docs <config> [--out <dir>]` | writes the reference pages of the copy, `dist/docs/` by default ([The reference pages](#the-reference-pages)) |
| `da-sdk migrate <repository> [--config <config>] [--dry-run]` | moves a repository to the SDK ([Moving a repository](#moving-a-repository)) |

`--kit <checkout>` takes the content of a checkout of the kit instead of the pinned package, for every command but `update`; it is for work on the kit itself.

Exit codes of `generate`: `0` written or unchanged, `1` a configuration error, `2` a name it cannot rename or kit text left in the output, `3` `gen/` holds something a run would lose.

## The repository of a copy

```text
sdk.yml             the configuration: everything the generator needs
sdk.lock            written by generate: the tool, the content, and the hash of each file of gen/
company/            everything of the company, packed whole: MSBuild files, scripts, the icon
gen/                the generated package project: never edited by hand, and no copy of a company file
  Sdk.props         the SDK's entry points, one flat list of imports each
  Sdk.targets
  Contoso.Build.Core/ ...  one folder per module
migration.yml       what a repository changes when it moves to your SDK
tests/              your own test projects, if you have any
.config/dotnet-tools.json  the tool, at its exact version
```

This page and the others write `gen/` for the generated folder; [`generated-folder`](#the-name-of-the-generated-folder) gives it another name.

[`samples/CompanyCopy`](https://github.com/DragoAnt/MSBuildKit/blob/main/samples/CompanyCopy/sdk.yml) is a complete example; [Contents of a company repository](../reference/company-repository.md) adds the CI.

## The configuration

A YAML file of keys. Paths are relative to its folder and stay inside it. The lock takes its name: `sdk.yml` and `sdk.lock`.

| Key | Value | Required |
| --- | --- | --- |
| `sdk` | the content: one exact version of `DragoAnt.Build.Sdk`, `11.0.0`; never a range or "latest" | yes |
| `prefix` | the prefix of the package id and the module folders, `Contoso.Build`: the package is `Contoso.Build.Sdk`, the folders `Contoso.Build.Core`, … | yes |
| `property-prefix` | your property prefix, `CTSDK_` (a letter, letters, digits or `_`, ending in `_`) | yes |
| `code-prefix` | your warning and error code prefix, `CTSDK` | yes |
| `ci` | `github`, `gitlab`, a list of both, or `none`, each on by default (a module reads only its own CI): a copy holds nothing of a CI vendor it does not name | yes |
| `help-url` | where the codes' help links point, an `http(s)` URL; without it no code carries a help link | no |
| `module` | a map, `<Module>: on`, `off` or `out`: a module's default, on, off (shipped, a repository switches it on) or left out of the copy | no |
| `feature` | a map, `<Module>.<Feature>: out`: a feature left out: the lines of the module that make it, and every property, code and target they set, are not in the copy | no |
| `rename` | a map, `<kit name>: <new name>`: a kit property under a name of yours, `IsStableBranchRegex: CTSDK_StableBranchRegex` (the kit name without its prefix) | no |
| `generated-folder` | the folder beside the configuration the copy is generated into, `gen` by default ([The name of the generated folder](#the-name-of-the-generated-folder)) | no |
| `local-folder` | the folder at a repository's root that holds what the repository customizes (`<name>/.local/`, `<name>/.init/`), `.msbuild` by default; every read, message and doc line of the copy uses it, and the SDK writes `<name>/README.md` with the link to your docs site when it is missing | no |
| `docs-url` | the root of your docs site: the folder README links it, and `help-url` defaults to its `codes.html` | no |
| `tests-csproj-switch` | `read` (the default) or `refuse`: a csproj's own `<IsTestsProject>` is not read and fails with `<CODE>TEST013`; a test project is one by its name or by importing `$(TestsProjectCommonPropsPath)` | no |
| `readme` | the package readme, instead of the generated one | no |
| `team` | the team the SDK's own package belongs to: its file in `company/teams/`, which has to be there, is loaded for the package, and the package gets the tag `team:<team>` | no |
| `notice` | `keep` or `omit`: the licence notice ([The licence](#the-licence)); `keep` by default | no |

A key the tool does not know stops the run with its line and the list of keys.

**The company's values are no keys.** The owner of the packages, the licence, the version strategy, warnings as errors and every other default are properties, each written once in [`company/init.props`](./customizing.md#company-and-team-files). A key is here because the generator needs it before MSBuild runs. The first `generate` of a new company writes a small `company/init.props` to fill in, and no run writes over it. The Packaging module fills a package's metadata for `IsPackable=True` projects, so a company whose libraries are packages sets that there, as [`samples/CompanyCopy`](https://github.com/DragoAnt/MSBuildKit/blob/main/samples/CompanyCopy/company/init.props) does.

### Company files

Your own MSBuild goes into `company/`; `gen/` is rewritten on every run, so nothing else survives there. The package carries the folder whole, beside `Sdk/`. The SDK finds a few files by their names, `init.*` for every repository and `teams/<team>.*` for a team ([Company and team files](./customizing.md#company-and-team-files)), and these import whatever else you keep in the folder, in your own order:

```xml
<!-- company/init.targets -->
<Project>
  <Import Project="$(MSBuildThisFileDirectory)checks.targets" />
  <Import Project="$(MSBuildThisFileDirectory)packaging.targets" />
</Project>
```

- `company/` holds files, no links: `generate` and `pack` stop at one.
- `generate` stops at a file no build would read: a name the SDK looks for in another case (`Init.props`, `Teams/`), which only Windows finds, and a `.props` or `.targets` right in `company/` that no other company file names. Rename it to `init.props` or `init.targets`, or import it; a file that repositories import themselves goes into a folder of its own.
- The files stay where you keep them: the package project includes them by link, so an edit needs no generate; the next pack carries it. The package readme is named by its key and stays outside `company/`, or the package holds it twice.
- **Add, never replace.** A company file may not redefine a target of the SDK (hook into it with `BeforeTargets` / `AfterTargets`); the run fails with the file and line. Neither may two company files that one repository loads define the same target, since MSBuild keeps only the one it reads last; two teams may. Give private names a word of your own, `_CTSDK_Co_Refused`: the SDK's own are `_CTSDK_…`.
- **The package's repository URL, branch and commit** come from the CI that packs it.
- A repository's own `<prefix>BeforeInitProps` and friends (the feature `Core.InitHooks`) load right after your files.

### A check of your own

Raise a code of the SDK in a company file, and your check replaces the SDK's: its `Error` or `Warning` of that code is not in the copy, so yours decides the text, the severity and the condition. There is nothing to configure: `generate` prints a line for each, `CTSDKVER001: company/checks.targets raises it in place of the SDK`.

Only a check a build can reach replaces one: `company/init.props` or `init.targets` imports its file, directly or through others, by a path relative to the file or with `$(MSBuildThisFileDirectory)`, or an `MSBuild` task in one of them builds it. A check with `Condition="false"`, one in a file neither leads to, one in a team's file (the others still need the SDK's) and a code in a script leave the SDK's check in place. `generate` names such a check, and an `Import` whose path it cannot work out.

```xml
<!-- company/checks.targets, imported by init.targets -->
<Target Name="RestrictManualVersion" BeforeTargets="CoreCompile">
  <!-- CTSDKVER001: a project sets its own version, which the release tag gives. -->
  <Warning Condition="'$(ProjectVersion)'!=''" Code="CTSDKVER001" HelpLink="$(CTSDK_CodesHelpBaseUrl)#ctsdkver001" File="$(MSBuildProjectFullPath)"
           Text="$(MSBuildProjectFile) sets a version. Fix: remove &lt;ProjectVersion&gt;. Silence: &lt;NoWarn&gt;%24(NoWarn);CTSDKVER001&lt;/NoWarn&gt;. Docs: $(CTSDK_CodesHelpBaseUrl)#ctsdkver001" />
</Target>
```

- **To leave a check out**, leave its feature out.
- **The target goes too** when it holds nothing but such checks and nothing else in the SDK uses it, so your file may define a target of its name. Otherwise it stays, and your target needs another name.
- The [reference pages](#the-reference-pages) list the code with your message and the comment above it. The EF scripts keep their codes.
- **A name your repositories used before** is a check of your own as well: an `Error` on `'$(CT_OldName)'!=''`, as in the sample's `company/init.targets`. Without one, MSBuild ignores the old name in silence.

### Modules and features

Every module and feature of the kit is in the copy unless the configuration says otherwise. The features are named on each module's page, for example `Core.TfmRoutine` on [Build](../reference/build.md). A feature left out leaves no line, file, property, code or startup target behind.

## The name of the generated folder

`generated-folder: src` generates the copy into `src/` instead of `gen/`, and every command uses it. The value is one plain folder name. The run refuses a path, `..`, `.git` and the other folders with a use of their own (`company`, `.config`, `dist`, `site`, `bin`, `obj`, `.github`, `.gitlab`, the `local-folder`), and a folder that holds a file the configuration names. To rename the folder of a copy, delete the old one, change the key and generate.

**A name that looks like sources.** People edit a folder called `src`. So in a folder with a name of its own, every text file but the licence notice says at its top that it is generated. The files in `gen/` say nothing of it; there the folder's name does.

## The tool and the content

| | Package | Pinned in | Version |
| --- | --- | --- | --- |
| the tool | `DragoAnt.Build.Sdk.Tool` | `.config/dotnet-tools.json` | its own, from 1.0.0 on |
| the content: the modules, their checks and their docs | `DragoAnt.Build.Sdk` | `sdk.yml`, the key `sdk` | follows .NET: 11.0.x is made for the .NET 11 SDK |

- **A new content seldom needs a new tool.** Each states the oldest tool that reads it, in its file `template/tool-version`; `1.0` means tool 1.0 or any later one. For people the same version is a tag of the package, `da-sdk-tool-1.0`.
- **A newer tool reads every older content**, from tool 1.0 on; the prereleases of 1.0 promise nothing. The tool's major version rises when the structure of the content changes.
- **A tool too old for the content** writes nothing, exits with `1` and says which version it needs: `dotnet tool update dragoant.build.sdk.tool`.
- **NuGet fetches the content**, with an ordinary restore: the sources, the source mapping, the credentials and the packages folder are the ones the `nuget.config` files above your `sdk.yml` give. Your feed or its upstream has to hold `DragoAnt.Build.Sdk`. Once the version is in the packages folder, no command needs the network for it.

## Updating

```sh
dotnet tool run da-sdk update sdk.yml          # the newest stable content; a prerelease only when you name it
dotnet tool run da-sdk update sdk.yml 11.0.2   # this one
dotnet tool run da-sdk test sdk.yml
```

`update` changes the key `sdk` and generates. It lists the files it added, changed and removed; `git diff` shows the rest, a changed default included. When the copy cannot be generated, `sdk.yml` stays as it was. `dotnet tool update --local DragoAnt.Build.Sdk.Tool` updates the tool; generate afterwards, since the lock names it.

**The lock.** `generate` writes one file beside the configuration, named after it: the versions of the tool and the content, and the SHA-256 of every generated file. `generate --check` fails when the lock, the pin in `sdk.yml` and the generated files do not agree. Commit it with the generated folder. By it the tool tells its own files from yours: a generated file changed by hand and a file it did not write stop the run, and nothing is written. `--force` discards changes to generated files; it never deletes a file of yours. A lock that is edited or half merged stops the run too: restore it from source control.

## Moving a repository

`migration.yml` beside the configuration is the one list of what a repository changes when it moves to your SDK:

```yaml
old-prefixes:                 # text that starts with one and is no name below is listed
  - CT_
vendored:                     # files the repository vendored: their names stay
  - .build-kit
folders:                      # at the root and at every folder with a global.json
  .init: .msbuild/.init
  .templates/*/secrets.json: .msbuild/.local/*.secrets.json
names:                        # whole names, in MSBuild, CI, scripts, configuration and Markdown
  CT_PackageGitLabel: CTSDK_PackageGitLabel
msbuild-names:                # names a script may use for a purpose of its own: MSBuild files only
  TestsDir: CTSDK_TestsDir
codes:                        # check codes, and their help anchors in lower case
  CT0001: CTSDKVER001
removed:                      # listed, with what to do
  CT_Sign: 'the CI signs packages: delete it'
switches:                     # by value: nowarn <codes>, warnaserror <codes>, set <name>=<value>, delete
  CT_SkipFrameworkCheck:
    'true': nowarn CTSDKSHARED008;CTSDKSHARED009
    'false': delete
metadata:                     # an attribute of a PackageReference, by package: the one that replaces it
  CT_Allow:
    '*': NoWarn CTSDKRES002
```

`da-sdk migrate <repository> --config sdk.yml --dry-run` prints every change as `file:line: old -> new`; without `--dry-run` it makes them, in the tracked files of a repository with nothing uncommitted (`--force` takes one with changes). A second run changes nothing.

- Look-alikes, changelogs, source files, `bin` and `obj` stay, and so do line ends and encodings.
- A file that ships in one of the repository's packages is listed with `review:` and left alone (exit `3`): the package's users may still set the old names.
- A folder moves with `git mv`. When the new one is there already, a file with the same content is dropped and one with other content stays as a `conflict` (exit `4`). A link moves as it is, and nothing behind it; one that would name another place from the new folder is a `conflict`, and so is a read-only file.
- `left:` lines name what needs a person: a removed name, a switch in another shape or outside an MSBuild element (`-p:<name>=true`, a CI variable, `$(<name>)`), an old name in a UTF-16 file.

Without `--config` the tool moves a repository from the kit's releases before 11.0.0 to the version of `DragoAnt.Build.Sdk` its `global.json` pins ([Migrating to the SDK](./migrating-to-sdk.md)).

## Testing a copy

`da-sdk test sdk.yml` is the one command of a copy's CI, and of its maintainer before a commit. It prints a line per check and exits with `1` when one failed:

1. `gen/` is what the configuration generates (`generate --check`).
2. The copy packs, into a scratch folder, or `--package <nupkg>` names the package to test. The package holds `gen/` and `company/` byte for byte.
3. A repository that restores the package, from a feed of its own into a package folder of its own, gets the default of each module and your files, loads each team, and stops on the old local-file folder.
4. Every check, yours included, has the one shape: a code of the SDK on one element, `HelpLink` and `File`, and a text of one line that ends with how to fix it, how to silence it and the docs link; a comment `<code>: <when it fires>` above it.
5. Every code has its section in the reference pages, and nothing names the kit.
6. Each test project under `tests/` passes. It runs with `DA_SDK_PACKAGE`, the path of the package, and `DA_SDK_VERSION` set.

The scratch repositories see no CI variable and never your user secrets.

## The reference pages

`da-sdk docs sdk.yml --out <dir>` writes two Markdown pages for the docs engine you use, [MkDocs](https://www.mkdocs.org/) for example: `codes.md`, every check of the SDK, of `company/` and of its scripts, with its message, cause and fix, and `properties.md`, every public property and item with its default, module and meaning. They hold only what the copy has. Put them beside your own pages, and set `help-url` to the published `codes.html`: every code's `HelpLink` lands on its section.

A company file documents itself with comments: `<!-- CTSDKVER001: ... -->` (or `<!-- doc: ... -->`) right above an `Error` or `Warning`, and `<!-- doc: ... -->` right above a property it sets. A PowerShell script has `# CTSDKEF901: ...` for each code it reports.

## No name of the kit

A copy carries no name of the kit, in a file name or in a file: not in the generated files, not in `company/`, not in the readme the configuration names. The generator stops when one is left; `test` looks at the reference pages too. The licence notice is exempt.

## Folder names that stay

Before 11.0 the local-file templates lived in `.toolkit/.local/` or `.mskit/.local/`, and a repository that still has one of them fails with `<CODE>CORE003` until they move (the feature `Core.LegacyLocalFolders`). These names are folders on disk, not the kit's brand: every copy looks for them as they are, and the SDK puts the second name together when a project loads, so the copy holds it nowhere.

## The licence

The kit is under the [MIT licence](https://github.com/DragoAnt/MSBuildKit/blob/main/LICENSE). It permits using, copying, modifying, merging, publishing, distributing, sublicensing and selling copies, renamed ones included, on one condition: "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software." The licence asks nothing else: no attribution in names, documentation or builds. The software comes "as is", without warranty.

So the copy keeps that notice: `gen/THIRD-PARTY-NOTICES.txt` is the kit's `LICENSE`, unchanged, packed at the package root. It is the one file that names the kit's copyright holder. `notice: omit` leaves it out, and then nothing is exempt. The MIT licence requires the notice in every copy unless the copyright holder has granted otherwise, and the generator cannot check whether that is so. The licence of your own package is `PackageLicenseExpression` in `company/init.props`.
