# Contents of a company repository

The repository of your own copy of the SDK ([Generating it](../how-tos/generate-sdk.md)) holds the configuration, your files, the generated package project and a short CI file of your own. Nothing else: no rename script, no name map, no check script of your own.

```text
sdk.yml                     the configuration of the generator: the content's version, names, modules, features
sdk.lock                    written by generate: the tool and the content that wrote Sdk/, and each file's hash
migration.yml               what a repository changes when it moves to your SDK
company/                    everything of the company, packed whole: MSBuild files, scripts, package.icon.png, folder-readme.md
  init.props, init.targets  its values, and what needs the csproj
  implicit-packages/        a file per package family
  teams/, chapters/         a file per team, and per level above the teams; .globalconfig files have rule severities
Sdk/                        written by da-sdk generate, committed, never edited by hand
  Sdk.props, Sdk.targets    the SDK's entry points: the load order, one flat list each
  Contoso.Build.Core/ ...   one folder per module the copy keeps
  docs/                     the reference pages, codes.md and properties.md, for your docs site
  Contoso.Build.Sdk.csproj  the package project, with Directory.Build.props and .targets that import the SDK beside it
tests/                      your own test projects, run by da-sdk test
.config/dotnet-tools.json   the tool, at an exact version
nuget.config                your feed, which has to hold DragoAnt.Build.Sdk
Directory.Version.props     <VersionPrefix> of your SDK, read by da-sdk pack
.gitlab-ci.yml              GitLab, or .github/workflows/sdk.yml: test, pack, publish
```

**One layout.** The package has `Sdk/` and `company/` side by side as the repository has them, so every file finds the others by the same relative path in the repository and in the package. `Sdk/` holds no copy of your files, and the next package carries an edit of one. Only what the generated pages say of your files needs a generate: a check, a property, `folder-readme.md`.

**The SDK packs itself.** The package project is a consumer of the SDK in `Sdk/`, as your repositories are: the authors, copyright, licence, icon and repository URL come from `company/` through the SDK's own modules. The project states what they cannot know: the package type, the description, the tags `msbuild` and `sdk` beside the company's and its team's, the readme and the files; and it switches off what suits a library only, symbols, package validation, a documentation file and the lock file of the restore. A module or feature the copy leaves out moves its value into the project.

## The tool manifest

`dotnet new tool-manifest` and `dotnet tool install --local DragoAnt.Build.Sdk.Tool` write it; `dotnet tool restore` gives the CI and your colleagues the same tool. `sdk.lock` names the tool and the content that wrote `Sdk/`, so `generate --check` fails when the manifest or `sdk.yml` has another version: generate again.

## The CI

Two commands: [`test`](../how-tos/generate-sdk.md#testing-a-copy) checks everything, your own test projects in `tests/` included, and `pack` writes the package to `dist/`. Test the package you publish: pack first, and give it to `test`.

### GitLab

```yaml
sdk:
  image: mcr.microsoft.com/dotnet/sdk:10.0
  script:
    - dotnet tool restore
    - dotnet tool run da-sdk pack sdk.yml "${CI_COMMIT_TAG:-0.0.0-ci.$CI_PIPELINE_IID}"
    - dotnet tool run da-sdk test sdk.yml --package dist/*.nupkg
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
      - run: dotnet tool run da-sdk pack sdk.yml "$VERSION"
        env:
          VERSION: ${{ github.ref_type == 'tag' && github.ref_name || format('0.0.0-ci.{0}', github.run_number) }}
      - run: dotnet tool run da-sdk test sdk.yml --package dist/*.nupkg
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

Publish the [reference pages](../how-tos/generate-sdk.md#the-reference-pages) with your docs engine, `mkdocs build --no-directory-urls` for example. Set `help-url` to the published `codes.html`, `https://contoso.gitlab.io/build/sdk/codes.html`: every warning and error then links to its own section of it.

## Updating to a new kit release

1. Run `da-sdk update sdk.yml`: it pins the newest stable content and generates ([Updating](../how-tos/generate-sdk.md#updating)). When it says that the tool is too old, run `dotnet tool update --local DragoAnt.Build.Sdk.Tool` first.
2. Read `git diff`, and run `da-sdk test sdk.yml`.
3. Commit `Sdk/`, `sdk.yml`, `sdk.lock` and the manifest, bump `Directory.Version.props`, and tag.
