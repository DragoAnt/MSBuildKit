# Quickstart for DragoAnt.Build.Sdk

From an empty repository to a packed library with passing tests, for a .NET developer who has built a class library before.

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) or the .NET 10 SDK, the two lines kit 11.0 supports and is tested on ([Supported .NET SDKs](./concepts/sdk.md#supported-net-sdks)), and access to nuget.org, or a feed that mirrors it. The examples use SDK 11; on SDK 10, pin `10.0.100` and target up to `net10.0`. [Using the SDK in one repository](./how-tos/direct-use.md) has the same files on one page, with the release workflows.

## Installing the SDK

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

The properties say who makes your packages; the SDK itself names nobody ([author properties](./how-tos/direct-use.md#say-who-you-are)).

[Central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) works with the kit but is not required ([Installing and updating the SDK](./how-tos/install-and-update.md#installing-the-sdk)).

Commit the files. The first build downloads the SDK package into the NuGet global-packages folder; later builds use that copy ([How MSBuild finds the SDK](./concepts/sdk.md#how-msbuild-finds-the-sdk)).

## Declaring the next version

Next to `Directory.Build.props`, create `Directory.Version.props`:

```xml
<Project>
  <PropertyGroup>
    <VersionPrefix>1.4.0</VersionPrefix>
  </PropertyGroup>
</Project>
```

`VersionPrefix` is the version the repository will release next. Release builds take their version from the tag, branch and pull-request builds from this prefix ([Versioning](./reference/versioning.md)).

## Adding a library and its tests

A library that ships as a package says so, with a description and tags; Source Link, symbols and the repository links come from the kit, the author and licence from `Directory.Build.props`:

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

Add a `package.readme.md` next to it ([Packaging](./reference/packaging.md)).

A project whose name ends in `.Tests` is a test project: [xUnit v3](https://xunit.net/), an assertion library, [NSubstitute](https://nsubstitute.github.io/) and coverage are wired in, so it only references the code it tests:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="../../src/Acme.Masking/Acme.Masking.csproj" />
  </ItemGroup>
</Project>
```

With central package management, leave the test packages out of `Directory.Packages.props`: the kit provides their versions ([`DASDKDUP001`](./reference/codes.md#dasdkdup001) reports a duplicate).

## Building, testing and packing

```sh
dotnet build MyRepo.slnx -c Release
dotnet test --solution MyRepo.slnx -c Release --coverage --coverage-output-format cobertura --report-trx --report-xunit-junit --results-directory TestResults
dotnet pack MyRepo.slnx -c Release -o artifacts
```

On your machine the version is `9999.0.0`; on GitHub Actions and GitLab CI the version comes from the run and the package carries the repository's branch and commit ([CI modules](./reference/ci.md)).

## A complete example

[`samples/MinimalLibrary`](https://github.com/DragoAnt/MSBuildKit/tree/main/samples/MinimalLibrary) is a repository with one library and one test project that passes every check, set up as above, with the optional `GitLab` module switched on. The kit's self-test builds, tests and packs a copy of it on Linux and Windows against an SDK packed from the working tree.

## Next steps

You have a repository that builds, tests and packs a library with the kit's defaults. From here:

- [SDK delivery](./concepts/sdk.md): how the SDK is resolved and pinned, and where the repository root is.
- [Using the SDK in one repository](./how-tos/direct-use.md#release-it): release the package to nuget.org.
- [Customizing the defaults](./how-tos/customizing.md): another owner name, your own files around the kit, a default you want changed.

When a build or an update fails: [Troubleshooting DragoAnt.Build.Sdk](./troubleshooting.md).
