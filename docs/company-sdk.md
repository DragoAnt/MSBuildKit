# Company SDK

A company with many repositories usually wants the same few changes everywhere: its own owner name and icon, its package-id prefix for the prerelease check, its branch names, a part every repository uses. Instead of forking the kit, publish a small MSBuild SDK of your own that sets those defaults and then imports this one. Your repositories pin only your SDK; you decide when they move to a new kit version.

The examples use a company called Acme; replace the names.

## Layout

```text
Acme.MSBuildKit.Sdk/
  Acme.MSBuildKit.Sdk.csproj
  Sdk/
    Sdk.props
    Sdk.targets
    res/
      icon.png
```

## The project

The package carries only the `Sdk/` folder, no assembly:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <PackageId>Acme.MSBuildKit.Sdk</PackageId>
    <PackageType>MSBuildSdk</PackageType>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <NoWarn>$(NoWarn);NU5128</NoWarn>
    <Description>Acme's build defaults for .NET repositories, on top of DragoAnt.MSBuildKit.</Description>
    <PackageTags>msbuild;sdk</PackageTags>
  </PropertyGroup>
  <ItemGroup>
    <None Include="Sdk/**" Pack="true" PackagePath="Sdk/" />
  </ItemGroup>
</Project>
```

`NU5128` is the warning NuGet gives a package with a target framework and no `lib/` folder, which is what an SDK package is. If the repository that builds this package uses the kit itself, the [package checks](./packaging.md#checks) apply to it like to any other package: give it a readme.

## `Sdk/Sdk.props`

Your defaults go **before** the import, written with a condition so that a repository can still choose otherwise; the kit keeps the first value it sees ([load order](./parts.md#load-order)):

```xml
<Project>
  <PropertyGroup>
    <Authors Condition="'$(Authors)'==''">Acme</Authors>
    <Company Condition="'$(Company)'==''">Acme Corporation</Company>
    <LegalTrademarks Condition="'$(LegalTrademarks)'==''">Acme</LegalTrademarks>
    <Copyright Condition="'$(Copyright)'==''">Copyright (c) $([System.DateTime]::UtcNow.Year) Acme Corporation</Copyright>
    <PackageIconPath Condition="'$(PackageIconPath)'==''">$(MSBuildThisFileDirectory)res/icon.png</PackageIconPath>
    <MSKit_DefaultPackageIconUrl Condition="'$(MSKit_DefaultPackageIconUrl)'==''">https://acme.example/nuget/icon.png</MSKit_DefaultPackageIconUrl>
    <MSKit_PrereleasePackagePrefix Condition="'$(MSKit_PrereleasePackagePrefix)'==''">Acme.</MSKit_PrereleasePackagePrefix>
    <MSKit_IsStableBranchRegex Condition="'$(MSKit_IsStableBranchRegex)'==''">^(main|release/.+)$</MSKit_IsStableBranchRegex>
    <MSKit_Part_ProjMetadata Condition="'$(MSKit_Part_ProjMetadata)'==''">true</MSKit_Part_ProjMetadata>
  </PropertyGroup>

  <Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" Version="0.3.0" />

  <PropertyGroup>
    <ManufacturerName>Acme</ManufacturerName>
    <FullManufacturerName>Acme Corporation</FullManufacturerName>
  </PropertyGroup>
</Project>
```

- **The version on the import** is the kit version every repository that uses your SDK builds with. Moving to a new kit release is a new version of your SDK.
- **The owner.** The kit's owner layer sets `ManufacturerName` and `FullManufacturerName` unconditionally, and its props derive `Authors`, `Company`, `LegalTrademarks` and `Copyright` from them. Set those four before the import, as above, and the two names after it, for anything that reads them later. TODO(SA-KIT): if the SDK gains a way to replace the owner layer, show it here instead.
- **Parts.** `MSKit_Part_<Name>` with a condition changes a part's default for your repositories ([Choosing parts](./parts.md#choosing-parts)).
- **Every other default** in the [owner layer table](./customizing.md#the-owner-layer) and the [property reference](./reference/properties.md) works the same way. To point the code links at your own copy of the code reference, set `MSKit_CodesHelpBaseUrl`.

## `Sdk/Sdk.targets`

```xml
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.MSBuildKit.Sdk" Version="0.3.0" />
</Project>
```

Use the same version as in `Sdk.props`. Your own targets, if any, go before or after the import.

## A repository that uses it

```json
{
  "sdk": { "version": "10.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "Acme.MSBuildKit.Sdk": "1.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="Sdk.props" Sdk="Acme.MSBuildKit.Sdk" />
</Project>

<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="Acme.MSBuildKit.Sdk" />
</Project>
```

plus the `Directory.Packages.props` every SDK repository needs ([Setup](./sdk.md#setup)). Do not list `DragoAnt.MSBuildKit.Sdk` in the repository's `global.json` as well: a build uses one version of an SDK, and your SDK names it.

The repository root, the local files and everything else work as with the kit's own SDK ([SDK delivery](./sdk.md#the-repository-root)).

## Enforcing a part

A default with a condition can be switched back by a repository. To make a part mandatory for every repository on your SDK, set it **without** a condition before the import:

```xml
<MSKit_Part_PackageAsProj>true</MSKit_Part_PackageAsProj>
```

A value a repository sets in its `Directory.Build.props` is overwritten by yours, because your `Sdk.props` runs after it; only `-p:` on the command line still wins. Do the same for a check you want on everywhere, such as a banned package:

```xml
<ItemGroup>
  <MSKit_RestrictPackageReference Include="Newtonsoft.Json" Type="Error" Message="Use System.Text.Json." />
</ItemGroup>
```

## Testing your SDK

Pack it to a local folder and build one of your repositories against it, with a version you have not used before and `NUGET_PACKAGES` pointing at a folder of its own, as in [Testing a local build](./sdk.md#testing-a-local-build). Check the result with `dotnet msbuild <project> -getProperty:Authors -getProperty:PackageIconPath -getProperty:MSKit_Delivery`.
