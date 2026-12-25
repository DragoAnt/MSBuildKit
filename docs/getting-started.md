# Getting started

From an empty repository to a packed library with passing tests. You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) or the .NET 10 SDK, the two lines kit 11.0 supports and is tested on ([Supported .NET SDKs](./sdk.md#supported-net-sdks)), and access to nuget.org, or a feed that mirrors it. The examples use SDK 11; on SDK 10, pin `10.0.100` and target up to `net10.0`.

This page installs the kit as an [MSBuild SDK](./sdk.md), the way it ships, step by step; [Use the SDK as it is](./direct-use.md) has the same files on one page.

## 1 Install

Create `global.json` at the repository root. It pins the .NET SDK, the kit and the test runner:

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.Build.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

The version in `msbuild-sdks` is exact; the [releases page](https://github.com/DragoAnt/MSBuildKit/releases) lists the versions. `"test"` makes `dotnet test` run on [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro), which the kit's test projects use.

Import the kit from two files next to it:

```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <ManufacturerName>Jane Doe</ManufacturerName>
    <PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

The properties say who makes your packages; the SDK itself names nobody ([author properties](./direct-use.md#say-who-you-are)).

If you keep package versions in one place, turn on [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) in `Directory.Packages.props`; the kit works with it or without it:

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
```

Commit the files. The first build downloads the SDK package into the NuGet global-packages folder; later builds use that copy ([How MSBuild finds the SDK](./sdk.md#how-msbuild-finds-the-sdk)).

## 2 Declare the next version

Next to `Directory.Build.props`, create `Directory.Version.props`:

```xml
<Project>
  <PropertyGroup>
    <VersionPrefix>1.4.0</VersionPrefix>
  </PropertyGroup>
</Project>
```

`VersionPrefix` is the version the repository will release next. Release builds take their version from the tag, branch and pull-request builds from this prefix ([Versioning](./versioning.md)).

## 3 Projects

A library that ships as a package says so, with a description and tags; Source Link, symbols and the repository links come from the kit, the author and licence from step 1:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>
    <IsPackable>true</IsPackable>
    <Description>What the package does and what sets it apart, in one or two sentences.</Description>
    <PackageTags>json;masking;logging</PackageTags>
  </PropertyGroup>
</Project>
```

Add a `package.readme.md` next to it ([Packaging](./packaging.md)).

A project whose name ends in `.Tests` is a test project: [xUnit v3](https://xunit.net/), an assertion library, [NSubstitute](https://nsubstitute.github.io/) and coverage are wired in, so it only references the code it tests:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="../../src/Acme.Masking/Acme.Masking.csproj" />
  </ItemGroup>
</Project>
```

With [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management), leave the test packages out of `Directory.Packages.props`: the kit provides their versions ([`DASDKDUP001`](./reference/codes.md#dasdkdup001) reports a duplicate).

## 4 Build, test, pack

```sh
dotnet build MyRepo.slnx -c Release
dotnet test --solution MyRepo.slnx -c Release --coverage --coverage-output-format cobertura --report-trx --report-xunit-junit --results-directory TestResults
dotnet pack MyRepo.slnx -c Release -o artifacts
```

On your machine the version is `9999.0.0`; on GitHub Actions and GitLab CI the version comes from the run and the package carries the repository's branch and commit ([CI modules](./ci.md)).

## A complete example

[`samples/MinimalLibrary`](../samples/MinimalLibrary) is a repository with one library and one test project that passes every check, set up as in step 1, with the optional `GitLab` module switched on. The kit's self-test builds, tests and packs a copy of it on Linux and Windows against an SDK packed from the working tree.

## Next

- [SDK delivery](./sdk.md): how the SDK is resolved, pinned and updated, and where the repository root is.
- [Modules](./modules.md): what each module does and how to switch an optional one on.
- [Customizing](./customizing.md): another owner name, your own files around the kit, a default you want changed.
- [Troubleshooting](./troubleshooting.md) when a build or an update fails.
