# What a company repository contains

The repository of your own copy of the SDK ([Your own copy of the SDK](./generate-sdk.md)) holds the configuration, your files, the generated package project and a short CI file of your own. Nothing else: no rename script, no name map, no package settings file, no pipeline script of your own.

```text
sdk.conf                    the configuration: names, modules, retired names and folders, docs pages, checks
company/                    your custom .props/.targets, resources, icon, readme, docs pages and verify scripts
gen/                        written by da-sdk-gen generate, committed, never edited by hand
  Sdk.props, Sdk.targets    the SDK's entry points: the load order, one flat list each
  Contoso.Build.Core/ ...   one folder per module the copy keeps
  res/                      the kit's package icon (when you give none)
  Contoso.Build.Sdk.csproj  the package project: packs gen/ and your company files from where they are
  pack.sh                   packs dist/<id>.<version>.nupkg
  GENERATED.json, .manifest the tool and kit that wrote gen/, and the hash of every generated file
  changes.md                what changed for repositories in the last generation (the docs site shows it)
  ci/                       the one CI job, kept current by every generate
.config/dotnet-tools.json   the tool at the exact version that generated gen/ (generate writes it)
Directory.Version.props     <VersionPrefix> of your SDK, read by da-sdk-gen pack
.gitlab-ci.yml              GitLab: includes gen/ci/gitlab-ci.yml, plus your publish job
.github/workflows/sdk.yml   GitHub: calls gen/ci/github, plus your publish job
```

The folder is `gen/` unless the configuration names another with [`generated-folder`](./generate-sdk.md#the-name-of-the-generated-folder); with `generated-folder src`, read `src/` for `gen/` on this page, in the CI lines too.

`gen/` holds no copy of your files: the package project includes them by link, at their package paths (`Sdk/custom/<path>`, the icon in `Sdk/res/`, the readme at the root). Editing a company file needs no generate: `generate --check` still says no change, and the next package carries the edit. The nupkg keeps the layout the MSBuild SDK resolver reads: `Sdk/Sdk.props`, `Sdk/Sdk.targets`, `Sdk/msbuild/<module>/`.

## The tool manifest

`da-sdk-gen generate` writes `.config/dotnet-tools.json` (or updates its line in the manifest you have, keeping your other tools; `dotnet new tool-manifest` puts it at the repository root as `dotnet-tools.json`) with the tool package and the exact version that generated `gen/`, so the CI restores that tool. Only a released tool is written there: a local build of the tool is on no feed, so `generate` leaves the manifest alone and says to install a released version with `dotnet tool install --local` and generate again.

`GENERATED.json` records the tool's version and the SHA-256 of its content, and `.manifest` the SHA-256 of every generated file. `generate --check` names a generated file that was edited, added or removed by hand, and fails when `gen/` was written by a different build of the same tool version.

## The CI

`da-sdk-gen generate` writes ONE job for the vendors of your `ci` key: it restores the tool, runs `generate --check`, packs `dist/` and runs `verify` on the package (your own `verify` checks included). Publishing is yours: your CI file includes the generated job and adds its publish job.

The generated files never spell the command: they run `dotnet tool run "$(sh gen/ci/tool-command.sh)" …`, and `tool-command.sh` reads the command from `.config/dotnet-tools.json`. Write your own README and scripts the same way, because `da-sdk-gen scan` reports the kit's names, and the word `da` anywhere but in the tool manifest. Without the manifest the job only packs, and you run these by hand before a release:

```sh
da-sdk-gen generate sdk.conf --check
da-sdk-gen pack sdk.conf && da-sdk-gen verify dist/Contoso.Build.Sdk.1.0.0.nupkg --config sdk.conf
da-sdk-gen docs sdk.conf --out public
```

### GitLab

A whole `.gitlab-ci.yml`: the generated job `sdk` (stage `build`, image `mcr.microsoft.com/dotnet/sdk:10.0`, `dist/` as its artifact) and a publish job of your own on a tag:

```yaml
include:
  - local: gen/ci/gitlab-ci.yml

publish:
  stage: deploy
  image: mcr.microsoft.com/dotnet/sdk:10.0
  needs:
    - sdk
  rules:
    - if: $CI_COMMIT_TAG
  script:
    - dotnet nuget add source "$CI_API_V4_URL/projects/$CI_PROJECT_ID/packages/nuget/index.json" --name project --username gitlab-ci-token --password "$CI_JOB_TOKEN" --store-password-in-clear-text
    - dotnet nuget push "dist/*.nupkg" --source project
```

### GitHub

A whole `.github/workflows/sdk.yml`: the generated composite action `gen/ci/github` and a publish job of your own on a `v*` tag:

```yaml
name: sdk

on:
  push:
    branches:
      - main
    tags:
      - v*
  pull_request:

permissions:
  contents: read

jobs:
  sdk:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v5
      - uses: actions/setup-dotnet@v5
        with:
          dotnet-version: 10.0.x
      - uses: ./gen/ci/github
        with:
          version: ${{ github.ref_type == 'tag' && github.ref_name || format('0.0.0-ci.{0}', github.run_number) }}
      - uses: actions/upload-artifact@v5
        with:
          name: sdk
          path: dist/

  publish:
    needs: sdk
    if: github.ref_type == 'tag'
    runs-on: ubuntu-latest
    permissions:
      packages: write
    steps:
      - uses: actions/download-artifact@v5
        with:
          name: sdk
          path: dist
      - run: dotnet nuget push "dist/*.nupkg" --source "https://nuget.pkg.github.com/${{ github.repository_owner }}/index.json" --api-key "${{ secrets.GITHUB_TOKEN }}"
```

Pin the actions to commit SHAs in your own file, as your policy asks. The docs site is a job of your own too: `da-sdk-gen docs sdk.conf --out public` (GitLab Pages) or `--out site` with `actions/upload-pages-artifact` and `actions/deploy-pages` (GitHub Pages).

## Pointing the codes at the site

Set `help-url` to the `codes.html` of the published site, for example `https://contoso.gitlab.io/build/sdk/codes.html`: every warning and error then links to its own section of it.

## Updating to a new kit release

1. Install the new tool: `dotnet tool update --local DragoAnt.Build.Sdk.Gen --version <version>`.
2. Run `da-sdk-gen generate sdk.conf` and read the upgrade report ([Regenerating](./generate-sdk.md#regenerating-and-the-upgrade-report)); a key of `sdk.conf` that changed since its `config-version` is reported with what to write instead, and `generate` then raises `config-version`.
3. Commit `gen/`, `sdk.conf` and the manifest, bump `Directory.Version.props`, and tag. `gen/changes.md` (the docs site's "What changed" page) tells the repositories what changed for them.
