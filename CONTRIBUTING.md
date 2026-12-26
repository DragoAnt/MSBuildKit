# Contributing

Issues and pull requests are welcome.

## Layout

- `template/` is the kit's source, a template: `Sdk.props` / `Sdk.targets` (the entry points, with the generator's placeholder lines), one folder per module, `__N__.<Module>/`, `kit.modules` (the modules in load order with their kind, doc page and imports, and the features), `kit.checks` (the text of every check) and `tool-version` (the oldest tool that reads it, [below](#the-tool-and-the-content)). No name of the kit is written there, only markers (below).
- `sdk.yml` and `company/` are the kit's own configuration: the kit's SDK package, `DragoAnt.Build.Sdk`, is generated from them like any copy and carries `template/` as the content other copies are generated from, and every test runs against that generated copy. `company/init.props` holds the owner's values, for the package itself and for his repositories, which set `DASDK_OwnerDefaults=true` as the sample and the fixtures do, so the package stays neutral for everyone else; `company/owner.icon.png` is the icon, not under the name that makes it every consumer's default; `company/init.targets` stops a build that sets a name of the releases before 11.0.0, and `migration.yml` has the same names for `da-sdk migrate`.
- `tool/` is the `da-sdk` tool (`DragoAnt.Build.Sdk.Tool`, a .NET tool with a version of its own, in its project): `generate`, `update`, `test`, `pack` and `migrate` ([docs/how-tos/generate-sdk.md](./docs/how-tos/generate-sdk.md)), and its tests (`tool/DragoAnt.Build.Sdk.Tool.Tests`, xunit.v3). `tool/Directory.Build.props` puts their build output under `dist/tool/`. `sh tools/da-sdk.sh <command>` builds it when needed and runs it on this checkout's content (`--kit`).
- `samples/MinimalLibrary` is a consumer with a library and a test project, set up as the docs describe: `global.json` pins `DragoAnt.Build.Sdk` and `Directory.Build.props` / `.targets` import it. The fixtures under `tests/fixtures/` import it the same way. `samples/CompanyCopy` is the example configuration of a generated copy.
- `tests/run.sh` is the self-test. `tests/fixtures/AppHost` is a `net8.0;net9.0;net10.0` xUnit v3 test project restored against an empty packs folder: restore must download the apphost pack for every framework, or the build would miss it.
- `template/kit-names` holds the kit's property and code prefixes (`DASDK_`, `DASDK`, the same as `sdk.yml`), its repository, and those of the releases before 11.0.0; only the history spells the old names, and `tools/docs-check.sh` fails on any other place. `tools/pack-sdk.sh <version> [out-dir]` generates and packs the SDK package, with `--tool` the tool package instead.
- `docs/` holds the user documentation, one content type per page: a quickstart, `how-tos/`, `concepts/`, `reference/` (every property and code included) and troubleshooting, listed in [docs/README.md](./docs/README.md). `mkdocs.yml` makes the site of it, and `.github/workflows/pages.yml` publishes that from `main`; a new page gets a line in both lists, and a link out of `docs/` is a full URL. `tools/docs-check.sh` keeps the pages honest against the kit; `docker run --rm -v "$PWD:/docs" squidfunk/mkdocs-material:9.7.7 build --strict` checks the site.

## Build and test

You need a .NET SDK of every line in `tools/sdk-lines` (today 10 and 11), the .NET 8 runtime, plus `sh` (Git Bash on Windows) and `unzip` or a `tar` that reads zip (macOS' `tar`, Windows' own `tar.exe`); `tools/zip.sh` picks one for every test that reads a package. The sample pins the newest line in its `global.json` and targets `net8.0`, `net10.0` and `net11.0`.

```sh
sh tests/run.sh               # every supported SDK line
sh tests/run.sh --sdk 11      # only the lines named
```

`tools/sdk-lines` is the one list of the .NET SDK lines the kit supports. `tests/run.sh` runs the whole suite, `tests/suite.sh`, once per line, each in `dist/selftest/sdk<major>/` with a `global.json` that selects that SDK, and fails when a listed SDK is not installed unless `--sdk` names the lines to run. It ends with the totals of each line, its passed, failed and not-applicable checks and its time, and lists every check that does not apply on a line with the reason (an `N/A` line); nothing is skipped silently.

Each suite starts with `tests/sdk.sh`, which generates the kit's own copy from `sdk.yml` and packs it with `tools/pack-sdk.sh` into a local feed and copies the sample and the fixtures under `dist/selftest/sdk<major>/sdk/`, each pinned to that build and to the line's SDK in its `global.json`, with a `nuget.config` for the feed; every `<TargetFrameworks>` of a copy loses the frameworks above the line (`net11.0` on SDK 10), and every later check builds those copies. It then checks the computed versions for local, branch, pull-request and tag builds, runs the sample's tests with coverage, inspects the packed nuspec, and runs `sh tools/docs-check.sh`. `tests/tool.sh` builds the tool and runs its tests, `tests/compat.sh` checks the promise between tool and content on packages of this checkout, `tests/company-copy.sh` generates, packs and builds on the sample company copy, `tests/modules.sh` checks that every module in `kit.modules` has its folder, gated import and page, `tests/sdk-modules.sh` the switches themselves, a company SDK on top of this one (`tests/fixtures/SdkDelivery/CompanySdk`) and a nested `global.json`, `tests/parity.sh` the `Parity` module on packages made for it and on Microsoft's, `tests/local-files.sh` the local-files folder and `DASDKCORE003`, and `tests/sdk-line-checks.sh` the SDK the run uses and a consumer on the line's newest framework alone. CI runs every SDK line on Linux and the newest on Windows for a push and a pull request, and every line on both for a release or a manual run (`sh tools/ci.sh cells <event>`); run the older line on Windows yourself before a change that touches paths, scripts or line ends.

### NuGet packages during a run

The self-test restores into folders of its own and shares third-party packages between runs. A run never restores from or writes to the machine's global-packages folder (`dotnet nuget locals global-packages --list`), so a package built by a test cannot reach it, where any other build on the machine would resolve it instead of the published one.

| Folder | What | Lifetime |
| --- | --- | --- |
| `dist/nuget-runs/<script>.<pid>.<time>/packages` | the run's global-packages folder (`NUGET_PACKAGES`) | removed when the run ends, also on Ctrl+C or a termination signal |
| `dist/nuget-runs/<script>.<pid>.<time>/http-cache` | the run's HTTP cache (`NUGET_HTTP_CACHE_PATH`) | the same |
| `dist/nuget-shared` | the shared fallback folder (`NUGET_FALLBACK_PACKAGES`): third-party packages earlier runs downloaded | kept; delete it to start cold |

- **Harvest.** When a run ends, each package it downloaded from an `https` feed moves into the shared folder, staged first and published with one rename, so parallel runs and a killed run cannot leave a half-written package. A package from a local folder, a loopback feed or plain `http` never moves there, and neither does a **kit package**: an id that starts with one of `DragoAnt.Build`, `DragoAnt.Fixture.`, `DragoAnt.Samples.`. So a restore never gets a shared copy in place of a fresh local build.
- **Variables.** `MSBUILDKIT_TESTS_NUGET_SHARED_DIR` names another shared folder, for example one that several checkouts use; the scripts refuse the machine's global-packages folder there, also behind a link or another spelling, and refuse a folder that already holds a kit package. `MSBUILDKIT_TESTS_KIT_PACKAGE_PREFIXES` replaces the kit prefixes (`;`-separated); a prefix matches the id itself and every id that continues it after a dot, in any case.
- **Clearing.** `rm -rf dist/nuget-shared` (or your own folder); the next run downloads again. A run killed outright leaves its `dist/nuget-runs` folder behind, and the next run removes it: only folders that carry the run marker file and whose process is gone.
- `--no-nuget-fallback` neither reads nor fills the shared folder. A caller's `NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH` or `NUGET_FALLBACK_PACKAGES` is used as it is; with your own `NUGET_PACKAGES` nothing is harvested.
- **Guard.** The check only reads the machine's folder: each run lists the kit packages there with their hashes when it starts, and fails at its end if that list changed (added, changed or removed) or the folder holds a package the run built. It cannot see a third-party package that was changed or deleted there, nor a package packed outside the run's output directory whose id has no kit prefix.
- A package that cannot be moved into the shared folder, and a run folder that cannot be removed, are reported in a `NOTE` line and do not fail the run; the next run removes the folder. The scripts stop no process and clear no machine-wide cache. `tests/nuget-isolation.test.sh` checks the rules on hand-made folders, with a stand-in for the machine's folder.
- A test reads restored packages through `ni_packages_dir`; a test file that names a packages folder itself fails the run. A scenario that needs a folder of its own sets `NUGET_PACKAGES` for that command: the variable outranks `globalPackagesFolder` in a `nuget.config`.
- Do not wrap the scripts in `timeout`: it ends a child `dotnet` process in the middle of a restore.

## Changing the kit

- **Markers, not names.** The kit's source writes every replaceable name with a marker, and generation is a plain replacement: `__P__` the property prefix with its `_` (`__P__VersionStrategy`, the kit's state `___P__Rendered`), `__C__` the code prefix (`__C__CORE005`), `__c__` the code prefix in lower case (help anchors, `#__c__core005`), `__N__` the prefix of the package id and the module folders (`__N__.Core`, `__N__.Sdk`), and `__HELP_URL__`, `__DOCS_URL__`, `__LOCAL_FOLDER__` the configuration's values. They are valid XML names and file names and cannot occur by accident; `da-sdk generate` fails when one is left in its output, and `tools/docs-check.sh` fails on a real name of the kit in `template/`.
- **What the template engine does, and what the tool does.** `da-sdk generate` instantiates `template/` as a dotnet template (Microsoft.TemplateEngine): symbols replace the markers in text and in file and folder names, a module left out excludes its folder, and `<!--#if (Module_<M>) -->`, `<!--#if (Feature_<M>_<F>) -->` regions with `<!--#else -->` / `<!--#endif -->` keep or drop text. MSBuild files go through the engine under a neutral extension, because the engine otherwise evaluates and drops `Condition` attributes it can decide. The tool's own code does what a template cannot express cleanly: the import lists of `Sdk.props` / `Sdk.targets` from `kit.modules` and the configuration (placeholder lines `<!-- generator:... -->`), the check messages from `kit.checks`, whole-word renames, `InitialTargets` kept to the targets a copy defines, help links left out without a `help-url`, the package project (a consumer of the generated SDK beside it; it states only what the modules of the copy do not give), the checks on the output and the company files, and the lock.
- A new property defaults with `Condition="'$(Name)'==''"`, so a consumer's value always wins, and gets a row in [docs/reference/properties.md](./docs/reference/properties.md) plus a mention on its topic page.
- **Comments are for who changes the kit.** `generate` leaves the comments of `template/`'s MSBuild files out of a copy; one that starts with `keep:` stays, without that word: a line somebody needs who reads the copy over a build problem.
- **A value a build reads is a property, never a key of the configuration.** A key shapes the generated text: a name, a module or feature on or off, an address a script prints. Everything of the owner goes into `company/init.props`, a team's into `company/teams/`, and a value that follows from another is derived in the kit.
- A new check gets a `DASDK<AREA><nnn>` code with no separator (a shipped code is never renumbered or reused), a `HelpLink="$(DASDK_CodesHelpBaseUrl)#<code, lower case>"`, a message that says how to fix it, a block in `template/kit.checks`, from which `generate` writes `Sdk/docs/codes.md`; [docs/reference/codes.md](./docs/reference/codes.md) is a copy of the kit's own (a test compares the two), a fixture that triggers it and a check in the self-test (`tests/suite.sh` or a script it sources).
- `sh tools/docs-check.sh` fails on a property, item or code without its reference entry, on a name the docs mention that the kit lacks, and on a broken relative link; `--list properties|items|codes` prints the kit's inventory with the file and line of each.
- The README stays short: key features, install, links. Detail goes to the topic page in `docs/`.
- A new module is a folder `template/__N__.<Module>/` with at most `<Module>.props`, `<Module>.targets` and `res/`, and a line in `template/kit.modules` at its place in the load order (kind, doc page, `props`, `targets` or `props+targets`); the generator writes its switch and its imports. It needs a row for the switch in [docs/reference/properties.md](./docs/reference/properties.md#modules) and a doc page whose heading starts with the module's name. Text of another module that names it goes in a `<!--#if (Module_<Module>) -->` region. `tools/docs-check.sh` fails on any other file in the folder, imports the folder lacks or a missing page.
- A feature a generated copy can switch off is a region `<!--#if (Feature_<Module>_<Feature>) -->` … `<!--#endif -->` (never inside another feature) in the kit's files, a `feature` line in `template/kit.modules`, and a mention of `` `<Module>.<Feature>` `` on the module's page. Off, it must leave no file, name or word behind, in the reference pages too; the tool's tests switch every module and feature off, one at a time.
- A CI vendor's module is the only place that names it: text of another module about GitHub or GitLab goes in its `<!--#if (Module_GitHub) -->` region, and the tool's tests check that a GitLab copy holds no `GitHub` and the reverse.
- A path the kit derives from its own location points into the package cache: the kit's files are not inside the repository, so a `GetPathOfFileAbove` / `GetDirectoryNameOfFileAbove` lookup for a repository file starts from `$(MSBuildProjectDirectory)`, never from the kit's own folder.
- Keep scripts POSIX `sh`; the EF scripts are PowerShell 7.
- A test that restores a package built in this repository, the SDK package included, runs from `tests/run.sh`, which keeps it out of the machine's global-packages folder and out of the shared folder.
- Add a line to `CHANGELOG.md` under `Unreleased`.

## The tool and the content

The tool reads a content, the package `DragoAnt.Build.Sdk` or a checkout with `--kit`, in one place, `Kit.Read`. It looks at `template/tool-version` before anything else; the path and the form of that file, one line `<major>.<minor>`, never change.

- **A newer tool reads every older content**, from tool 1.0 on. `sh tools/compat.sh content` generates the kit's own copy from the last released content of every major and compares it with the `Sdk/` that package holds.
- **A tool the content does not name must do.** `sh tools/compat.sh tool` generates the kit's own copy, the sample and `tests/fixtures/LargeCopy` with two released tools, the oldest that `template/tool-version` admits and the newest, and with this one. Other files mean a change of structure: raise `template/tool-version` and the `<Version>` in the tool's project together, the minor version for something new in the content, the major one when its structure changes. The next major version of the tool then brings older contents into the present form, with one adapter per older major in `Kit.Read`.
- Both run in CI on every change against nuget.org, and offline with a folder of packages as the second argument. Only released versions count, so before the first ones the checks say so and pass; when nuget.org cannot be read they fail.

## A new .NET SDK line

When a .NET SDK ships (12, say), the next kit line supports it and the line before it:

1. `tools/sdk-lines`: add `12` and remove `10`; CI and the release workflow pick the new cells up from it.
2. The sample's `global.json` and `TargetFrameworks` (`net12.0`), a `tests/fixtures/TfmConstants/Net12.Tests` fixture, and `net12.0` in `TfmConstants` if it is not there yet.
3. A `DASDK_MicrosoftPackagesVersion_Net<N>` property for the new framework (`Net12`) and its line in `template/__N__.Microsoft/Microsoft.targets` ([Implicit packages](./docs/reference/implicit-packages.md)), with every id checked on nuget.org at that version.
4. The table under [Supported .NET SDKs](./docs/concepts/sdk.md#supported-net-sdks), the README line, and the `global.json` examples in the docs.

`sh tools/docs-check.sh` fails until the docs and the README agree with `tools/sdk-lines`; the self-test fails when an SDK of the list is not installed.

## Releasing

Two packages, two tags; each release publishes one of them:

| Tag | Publishes | Version |
| --- | --- | --- |
| `v11.0.0` | `DragoAnt.Build.Sdk`, the SDK and the content | major and minor of the newest .NET SDK it is tested for, then the count of the releases on that line ([Which version to pin](./docs/concepts/sdk.md#which-version-to-pin)) |
| `tool-v1.0.0` | `DragoAnt.Build.Sdk.Tool`, the command `da-sdk` | the `<Version>` in the tool's project without `-local`; raise it after a release |

A content goes out after a tool it needs (`template/tool-version`): the workflow stops a `v` tag while nuget.org has none. A prerelease of the tool is enough for a prerelease of the content only. So the first release is `tool-v1.0.0-beta.1`, then `v11.0.0-beta.5`.

Publish a GitHub release with one of these tags. A tag with a suffix (`v11.0.0-beta.1`, `tool-v1.0.0-beta.1`) needs the release's pre-release tick, and only such a tag may have it; `9999.x` and build metadata are refused, and so is a tag that does not fit its package (`sh tools/ci.sh release-version <tag> <true|false> <run>`). Before tagging, replace the changelog's `## [Unreleased]` heading with the release's version and date, `## [11.0.0] - <date>` or `## [tool 1.0.0] - <date>`; the workflow looks for it before the tests. The release workflow runs the CI workflow, every cell of it, and only when all pass publishes the package of the tag to nuget.org and, when the release was published without notes, writes the changelog section of that version into them.

Publishing uses [nuget.org trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), so there is no key to store or renew: nuget.org has a policy for this repository, `release.yml` and the environment `nuget`, and the secret `NUGET_USER` names the nuget.org profile that made it. The workflow logs in once before the self-test, so a missing policy stops it in the first minute, and pushes with `--skip-duplicate`, so a rerun publishes what is missing. A pre-release needs no merge: tag any branch `v11.0.0-beta.1` and publish the GitHub release from that tag with its pre-release tick; the workflow builds the tagged commit, and its notes are the changelog's `Unreleased` section.

CI is the tool's first user: the self-test cells of the newest SDK line pack both packages, install the tool from `dist/sdk` into a tool manifest of its own, and run `da-sdk generate` and `test` with it on the kit's configuration, then `generate`, `--check` and `pack` on the sample copy; the content comes from the same folder through a `nuget.config` (`sh tools/ci.sh tool-first-user`). The release workflow runs the same step with the released version before it publishes.
