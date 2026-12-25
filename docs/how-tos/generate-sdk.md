# Generating your own copy of the SDK

Some organisations cannot build on a third-party SDK package: every package their builds load must be their own. `da-sdk generate` writes an independent copy of the kit's SDK package project under names you choose, from **one configuration file**, and your repository holds that file, your own files in `company/`, and the generated output. A [company SDK](./company-sdk.md) is the other route: a thin package of yours that sets your defaults and imports this one, and the better one unless the third-party package itself is the problem ([Company modes](../concepts/company-modes.md)).

## The da-sdk tool

`da-sdk` is the [`DragoAnt.Build.Sdk.Tool`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Tool) package, a .NET tool of the same version as the SDK; the kit ships inside it, so no checkout of the kit is needed. It is for the maintainers of a copy: a repository that **uses** an SDK, the kit's or a copy, needs nothing but its `global.json` pin, and the tool once, to [move to it](#moving-a-repository). Install it as a local tool of the copy's repository; the tool manifest then says which version generates `gen/`:

```sh
cd contoso-build-sdk
dotnet new tool-manifest
dotnet tool install --local DragoAnt.Build.Sdk.Tool --version 11.0.0
dotnet tool run da-sdk generate sdk.yml
dotnet tool run da-sdk test sdk.yml
dotnet tool run da-sdk pack sdk.yml 1.0.0
```

| Command | Does |
| --- | --- |
| `da-sdk generate <config>` | writes `gen/` (or the folder [`generated-folder`](#the-name-of-the-generated-folder) names) and the lock beside the configuration, and lists the files that changed |
| `da-sdk generate <config> --check` | writes nothing: `0` when `gen/` is what this tool and configuration generate, `1` when a file or the lock differs |
| `da-sdk generate <config> --force` | writes over the generated files that were changed by hand (otherwise exit `3`); a file the generator did not write stops the run with or without it |
| `da-sdk test <config> [--package <nupkg>]` | checks the copy and its package, your own tests included ([Testing a copy](#testing-a-copy)); `1` when a check fails |
| `da-sdk pack <config> [<version>] [--out <dir>]` | packs `gen/` into `dist/<id>.<version>.nupkg` beside the configuration; the version defaults to the `VersionPrefix` of a `Directory.Version.props` beside the configuration |
| `da-sdk docs <config> [--out <dir>]` | writes the reference pages of the copy, `dist/docs/` by default ([The reference pages](#the-reference-pages)) |
| `da-sdk migrate <repository> [--config <config>] [--dry-run]` | moves a repository to the SDK ([Moving a repository](#moving-a-repository)) |

Exit codes of `generate`: `0` written or unchanged, `1` a configuration error, `2` a name it cannot rename or kit text left in the output, `3` `gen/` holds something a run would lose.

## The repository of a copy

```text
sdk.yml             the configuration: everything the generator needs
sdk.lock            written by generate: the tool, and the hash of each file of gen/
company/            your own MSBuild files and scripts, packed whole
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

A YAML file of keys. Paths are relative to its folder and stay inside it. The lock takes its name: `modules.yml` and `modules.lock`.

| Key | Value | Required |
| --- | --- | --- |
| `prefix` | the prefix of the package id and the module folders, `Contoso.Build`: the package is `Contoso.Build.Sdk`, the folders `Contoso.Build.Core`, … | yes |
| `manufacturer`, `full-manufacturer` | the default `Authors` and `Company` of your packages | `manufacturer` |
| `property-prefix` | your property prefix, `CTSDK_` (a letter, letters, digits or `_`, ending in `_`) | yes |
| `code-prefix` | your warning and error code prefix, `CTSDK` | yes |
| `ci` | `github`, `gitlab`, a list of both, or `none`, each on by default (a module reads only its own CI): a copy holds nothing of a CI vendor it does not name | yes |
| `help-url` | where the codes' help links point, an `http(s)` URL; without it no code carries a help link | no |
| `license` | an SPDX expression: the default `PackageLicenseExpression` of your packages and the licence of the SDK package; without it, neither has one | no |
| `warnings-as-errors` | the default `TreatWarningsAsErrors` of your repositories, `true` unless you say otherwise. With `true`, a NuGet advisory (`NU1901` to `NU1904`) stays a warning. The Packaging module writes XML documentation, so with `true` a public member without a comment (`CS1591`) stops the build: document it, or add `CS1591` to `NoWarn` in a custom file | no |
| `packable` | the default `IsPackable`: `false` unless you say `true` | no |
| `stable-branches` | the branches whose builds are stable versions (`<prefix>IsStableBranchRegex`), `^main$` by default | no |
| `version-strategy` | the default [version strategy](../reference/versioning.md#other-strategies), `ReleaseTag` by default | no |
| `owner-defaults` | `none`: the packages built on the SDK get no name, copyright, licence or icon from it, only the SDK package itself does; `keep` by default | no |
| `icon` | a PNG for the default package icon, packed from where it is at `Sdk/res/` | no |
| `module` | a map, `<Module>: on`, `off` or `out`: a module's default, on, off (shipped, a repository switches it on) or left out of the copy | no |
| `feature` | a map, `<Module>.<Feature>: out`: a feature left out: the lines of the module that make it, and every property, code and target they set, are not in the copy | no |
| `rename` | a map, `<kit name>: <new name>`: a kit property under a name of yours, `IsStableBranchRegex: CTSDK_StableBranchRegex` (the kit name without its prefix) | no |
| `package-versions` | `always`: the packages of the Microsoft module are `PackageVersion` items in every project, for a tool or a check that reads them without central package management; `central` by default | no |
| `package-url`, `package-description`, `package-tags` | the SDK package's own `PackageProjectUrl` and `RepositoryUrl` (`ci`: the packing run's repository URL, with `.git`, its branch and commit, from the CI vendors of `ci`; no project URL), description and tags | no |
| `copyright` | the default `Copyright` of your packages | no |
| `ci-host` | the host of a self-hosted GitLab, for Source Link and release-notes links when the CI's variables do not name it (`<prefix>GitLabHost`) | no |
| `build-number` | the CI number `{buildNumber}` takes: `counter`, the per-project one (`CI_PIPELINE_IID`, `GITHUB_RUN_NUMBER`, the default), or `id`, the instance-wide one (`CI_PIPELINE_ID`, `GITHUB_RUN_ID`) | no |
| `generated-folder` | the folder beside the configuration the copy is generated into, `gen` by default ([The name of the generated folder](#the-name-of-the-generated-folder)) | no |
| `local-folder` | the folder at a repository's root that holds what the repository customizes (`<name>/.local/`, `<name>/.init/`), `.msbuild` by default; every read, message and doc line of the copy uses it, and the SDK writes `<name>/README.md` with the link to your docs site when it is missing | no |
| `local-folder-readme` | your text for `<folder>/README.md` instead of the kit's; `{docs-url}`, `{package}` and `{folder}` are replaced | no |
| `deferred-version` | what a [deferred build](../reference/versioning.md#deferred-versions) (`<prefix>DeferredVersion`) packs: a placeholder until its run number comes (`run-number`, the default), or `VersionPrefix` for a later job to version (`version-prefix`) | no |
| `docs-url` | the root of your docs site: the folder README links it, and `help-url` defaults to its `codes.html` | no |
| `tests-csproj-switch` | `read` (the default) or `refuse`: a csproj's own `<IsTestsProject>` is not read and fails with `<CODE>TEST013`; a test project is one by its name or by importing `$(TestsProjectCommonPropsPath)` | no |
| `package-props` | an MSBuild file with package settings of your own for the generated project, beyond the keys above | no |
| `readme` | the package readme, instead of the generated one | no |
| `notice` | `keep` or `omit`: the licence notice ([The licence](#the-licence)); `keep` by default | no |

A key the tool does not know stops the run with its line and the list of keys. A copy gets none of the kit owner's defaults. Its own come from the keys above and from your files; a value `company/before-sdk.props` sets wins over a key ([who sets what](./customizing.md#the-owner-layer)). The Packaging module fills a package's metadata for `IsPackable=True` projects, so a copy whose libraries are packages says `packable: true`, as [`samples/CompanyCopy`](https://github.com/DragoAnt/MSBuildKit/blob/main/samples/CompanyCopy/sdk.yml) does.

### Company files

Your own MSBuild goes into `company/`; `gen/` is rewritten on every run, so nothing else survives there. The package carries the folder whole, as `Sdk/custom/company/`, and the SDK imports four files of it when they are there:

| File | Imported |
| --- | --- |
| `company/before-sdk.props` | before the SDK's props: your defaults, written with `Condition="'$(X)'==''"` so a repository can still override them |
| `company/after-sdk.props` | after them: values that read the SDK's |
| `company/before-sdk.targets` | before the SDK's targets |
| `company/after-sdk.targets` | after them |

They import whatever else you keep in the folder, in your own order:

```xml
<!-- company/after-sdk.targets -->
<Project>
  <Import Project="$(MSBuildThisFileDirectory)checks.targets" />
  <Import Project="$(MSBuildThisFileDirectory)packaging.targets" />
</Project>
```

- `company/` holds files, no links: `generate` and `pack` stop at one.
- The files stay where you keep them: the package project includes them by link, so an edit needs no generate; the next pack carries it. The icon and the readme are named by their keys and stay outside `company/`, or the package holds them twice.
- **Add, never replace.** A company file may not redefine a target of the SDK (hook into it with `BeforeTargets` / `AfterTargets`); the run fails with the file and line. Give private names a word of your own, `_CTSDK_Co_Refused`: the SDK's own are `_CTSDK_…`.
- A repository's own `<prefix>BeforeInitProps` and friends (the feature `Core.InitHooks`) load just inside your hooks.

### A check of your own

Raise a code of the SDK in a company file, and your check replaces the SDK's: its `Error` or `Warning` of that code is not in the copy, so yours decides the text, the severity and the condition. There is nothing to configure: `generate` prints a line for each, `CTSDKVER001: company/checks.targets raises it in place of the SDK`.

Only a check a build can reach replaces one: a hook file imports its file, directly or through others, by a path relative to the file or with `$(MSBuildThisFileDirectory)`, or an `MSBuild` task in one of them builds it. A check with `Condition="false"`, one in a file no hook leads to and a code in a script leave the SDK's check in place. `generate` names such a check, and an `Import` whose path it cannot work out.

```xml
<!-- company/checks.targets, imported by after-sdk.targets -->
<Target Name="RestrictManualVersion" BeforeTargets="CoreCompile">
  <!-- CTSDKVER001: a project sets its own version, which the release tag gives. -->
  <Warning Condition="'$(ProjectVersion)'!=''" Code="CTSDKVER001" HelpLink="$(CTSDK_CodesHelpBaseUrl)#ctsdkver001" File="$(MSBuildProjectFullPath)"
           Text="$(MSBuildProjectFile) sets a version. Fix: remove &lt;ProjectVersion&gt;. Silence: &lt;NoWarn&gt;%24(NoWarn);CTSDKVER001&lt;/NoWarn&gt;. Docs: $(CTSDK_CodesHelpBaseUrl)#ctsdkver001" />
</Target>
```

- **To leave a check out**, leave its feature out.
- **The target goes too** when it holds nothing but such checks and nothing else in the SDK uses it, so your file may define a target of its name. Otherwise it stays, and your target needs another name.
- The [reference pages](#the-reference-pages) list the code with your message and the comment above it. The EF scripts keep their codes.
- **A name your repositories used before** is a check of your own as well: an `Error` on `'$(CT_OldName)'!=''`, as in the sample's `company/before-sdk.targets`. Without one, MSBuild ignores the old name in silence.

### Modules and features

Every module and feature of the kit is in the copy unless the configuration says otherwise. The features are named on each module's page, for example `Core.TfmRoutine` on [Build](../reference/build.md). A feature left out leaves no line, file, property, code or startup target behind.

## The name of the generated folder

`generated-folder: src` generates the copy into `src/` instead of `gen/`, and every command uses it. The value is one plain folder name. The run refuses a path, `..`, `.git` and the other folders with a use of their own (`company`, `.config`, `dist`, `site`, `bin`, `obj`, `.github`, `.gitlab`, the `local-folder`), and a folder that holds a file the configuration names. To rename the folder of a copy, delete the old one, change the key and generate.

**A name that looks like sources.** People edit a folder called `src`. So in a folder with a name of its own, every text file but the licence notice says at its top that it is generated. The files in `gen/` say nothing of it; there the folder's name does.

## Regenerating

Regenerate after every kit release, with that release's tool: `dotnet tool update --local DragoAnt.Build.Sdk.Tool`, then `generate`. It lists the files it added, changed and removed; `git diff` shows the rest, a changed default included.

**The lock.** `generate` writes one file beside the configuration, named after it: the tool's version (with the kit's commit when it is no release) and the SHA-256 of every generated file. Commit it with the generated folder. By it the tool tells its own files from yours: a generated file changed by hand and a file it did not write stop the run, and nothing is written. `--force` discards changes to generated files; it never deletes a file of yours. A lock that is edited or half merged stops the run too: restore it from source control.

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

Without `--config` the tool moves a repository from the kit's releases before 11.0.0 ([Migrating to the SDK](./migrating-to-sdk.md)).

## Testing a copy

`da-sdk test sdk.yml` is the one command of a copy's CI, and of its maintainer before a commit. It prints a line per check and exits with `1` when one failed:

1. `gen/` is what the configuration generates (`generate --check`).
2. The copy packs, into a scratch folder, or `--package <nupkg>` names the package to test. The package holds `gen/` and `company/` byte for byte.
3. A repository that restores the package, from a feed of its own into a package folder of its own, gets the default of each module and your hook files, and stops on the old local-file folder.
4. Every check, yours included, has the one shape: a code of the SDK on one element, `HelpLink` and `File`, and a text of one line that ends with how to fix it, how to silence it and the docs link; a comment `<code>: <when it fires>` above it.
5. Every code has its section in the reference pages, and nothing names the kit.
6. Each test project under `tests/` passes. It runs with `DA_SDK_PACKAGE`, the path of the package, and `DA_SDK_VERSION` set.

The scratch repositories see no CI variable and never your user secrets.

## The reference pages

`da-sdk docs sdk.yml --out <dir>` writes two Markdown pages for the docs engine you use, [MkDocs](https://www.mkdocs.org/) for example: `codes.md`, every check of the SDK, of `company/` and of its scripts, with its message, cause and fix, and `properties.md`, every public property and item with its default, module and meaning. They hold only what the copy has. Put them beside your own pages, and set `help-url` to the published `codes.html`: every code's `HelpLink` lands on its section.

A company file documents itself with comments: `<!-- CTSDKVER001: ... -->` (or `<!-- doc: ... -->`) right above an `Error` or `Warning`, and `<!-- doc: ... -->` right above a property it sets. A PowerShell script has `# CTSDKEF901: ...` for each code it reports.

## No name of the kit

A copy carries no name of the kit, in a file name or in a file: not in the generated files, not in `company/`, not in the readme, the package props and the folder readme the configuration names. The generator stops when one is left; `test` looks at the reference pages too. The licence notice is exempt.

## Folder names that stay

Before 11.0 the local-file templates lived in `.toolkit/.local/` or `.mskit/.local/`, and a repository that still has one of them fails with `<CODE>CORE003` until they move (the feature `Core.LegacyLocalFolders`). These names are folders on disk, not the kit's brand: every copy looks for them as they are, and the SDK puts the second name together when a project loads, so the copy holds it nowhere.

## The licence

The kit is under the [MIT licence](https://github.com/DragoAnt/MSBuildKit/blob/main/LICENSE). It permits using, copying, modifying, merging, publishing, distributing, sublicensing and selling copies, renamed ones included, on one condition: "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software." The licence asks nothing else: no attribution in names, documentation or builds. The software comes "as is", without warranty.

So the copy keeps that notice: `gen/THIRD-PARTY-NOTICES.txt` is the kit's `LICENSE`, unchanged, packed at the package root. It is the one file that names the kit's copyright holder. `notice: omit` leaves it out, and then nothing is exempt. The MIT licence requires the notice in every copy unless the copyright holder has granted otherwise, and the generator cannot check whether that is so. The licence of your own package is your `license` key.
