# What a company repository contains

The repository of your own copy of the SDK ([Your own copy of the SDK](./generate-sdk.md)) holds the configuration, your files, the generated package project and a short CI file of your own. Nothing else: no rename script, no name map, no check script of your own.

```text
sdk.yml                     the configuration: names, modules, features, defaults
sdk.lock                    written by generate: the tool that wrote gen/, and each file's hash
migration.yml               what a repository changes when it moves to your SDK
company/                    your own MSBuild files and scripts, packed whole
gen/                        written by da-sdk-gen generate, committed, never edited by hand
  Sdk.props, Sdk.targets    the SDK's entry points: the load order, one flat list each
  Contoso.Build.Core/ ...   one folder per module the copy keeps
  res/                      the kit's package icon (when you give none)
  Contoso.Build.Sdk.csproj  the package project: packs gen/ and your company files from where they are
tests/                      your own test projects, run by da-sdk-gen test
.config/dotnet-tools.json   the tool, at the exact version that generated gen/
Directory.Version.props     <VersionPrefix> of your SDK, read by da-sdk-gen pack
.gitlab-ci.yml              GitLab, or .github/workflows/sdk.yml: test, pack, publish
```

The folder is `gen/` unless the configuration names another with [`generated-folder`](./generate-sdk.md#the-name-of-the-generated-folder).

`gen/` holds no copy of your files: the package project includes them by link, at their package paths (`Sdk/custom/company/`, the icon in `Sdk/res/`, the readme at the root). Editing a company file needs no generate: `generate --check` still says no change, and the next package carries the edit. The nupkg keeps the layout the MSBuild SDK resolver reads: `Sdk/Sdk.props`, `Sdk/Sdk.targets`, `Sdk/msbuild/<module>/`.

## The tool manifest

`dotnet new tool-manifest` and `dotnet tool install --local DragoAnt.Build.Sdk.Gen` write it; `dotnet tool restore` gives the CI and your colleagues the same tool. `sdk.lock` names the tool that wrote `gen/`, so `generate --check` fails when the manifest has another version: generate again with the new one.

## The CI

Two commands: [`test`](./generate-sdk.md#testing-a-copy) checks everything, your own test projects in `tests/` included, and `pack` writes the package to `dist/`. Test the package you publish: pack first, and give it to `test`.

### GitLab

```yaml
sdk:
  image: mcr.microsoft.com/dotnet/sdk:10.0
  script:
    - dotnet tool restore
    - dotnet tool run da-sdk-gen pack sdk.yml "${CI_COMMIT_TAG:-0.0.0-ci.$CI_PIPELINE_IID}"
    - dotnet tool run da-sdk-gen test sdk.yml --package dist/*.nupkg
  artifacts:
    paths:
      - dist/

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
      - run: dotnet tool restore
      - run: dotnet tool run da-sdk-gen pack sdk.yml "$VERSION"
        env:
          VERSION: ${{ github.ref_type == 'tag' && github.ref_name || format('0.0.0-ci.{0}', github.run_number) }}
      - run: dotnet tool run da-sdk-gen test sdk.yml --package dist/*.nupkg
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

Pin the actions to commit SHAs in your own file, as your policy asks.

## Pointing the codes at the site

Publish the [reference pages](./generate-sdk.md#the-reference-pages) with your docs engine: `da-sdk-gen docs sdk.yml --out docs`, then `mkdocs build --no-directory-urls`, for example. Set `help-url` to the published `codes.html`, `https://contoso.gitlab.io/build/sdk/codes.html`: every warning and error then links to its own section of it.

## Updating to a new kit release

1. Install the new tool: `dotnet tool update --local DragoAnt.Build.Sdk.Gen --version <version>`.
2. Run `da-sdk-gen generate sdk.yml`, read `git diff`, and run `da-sdk-gen test sdk.yml`.
3. Commit `gen/`, `sdk.lock` and the manifest, bump `Directory.Version.props`, and tag.
