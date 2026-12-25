# Publishing a company SDK

A company with many repositories usually wants the same few changes everywhere: its own owner name and icon, its package-id prefix for the prerelease check, its branch names, a module every repository uses. Instead of forking the kit, publish a small MSBuild SDK of your own that sets those defaults and then imports this one. Your repositories pin only your SDK; you decide when they move to a new kit version. If your builds must not load a third-party package at all, generate [your own copy of the SDK](./generate-sdk.md) instead; [Company modes](../concepts/company-modes.md) compares the two and switches a repository between them.

The examples use a company called Acme; replace the names.

## Layout

```text
Acme.Build.Sdk/
  Acme.Build.Sdk.csproj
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
    <PackageId>Acme.Build.Sdk</PackageId>
    <PackageType>MSBuildSdk</PackageType>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <NoWarn>$(NoWarn);NU5128</NoWarn>
    <Description>Acme's build defaults for .NET repositories, on top of DragoAnt.Build.Sdk.</Description>
    <PackageTags>msbuild;sdk</PackageTags>
  </PropertyGroup>
  <ItemGroup>
    <None Include="Sdk/**" Pack="true" PackagePath="Sdk/" />
  </ItemGroup>
</Project>
```

`NU5128` is the warning NuGet gives a package with a target framework and no `lib/` folder, which is what an SDK package is. If the repository that builds this package uses the kit itself, the [Packaging module](../reference/packaging.md) applies to it like to any other package: give it a readme.

## `Sdk/Sdk.props`

Your defaults go **before** the import, written with a condition so that a repository can still choose otherwise; the kit keeps the first value it sees ([load order](../reference/modules.md#load-order)):

```xml
<Project>
  <PropertyGroup>
    <ManufacturerName Condition="'$(ManufacturerName)'==''">Acme</ManufacturerName>
    <FullManufacturerName Condition="'$(FullManufacturerName)'==''">Acme Corporation</FullManufacturerName>
    <PackageIconPath Condition="'$(PackageIconPath)'==''">$(MSBuildThisFileDirectory)res/icon.png</PackageIconPath>
    <DASDK_DefaultPackageIconUrl Condition="'$(DASDK_DefaultPackageIconUrl)'==''">https://acme.example/nuget/icon.png</DASDK_DefaultPackageIconUrl>
    <DASDK_PrereleasePackagePrefix Condition="'$(DASDK_PrereleasePackagePrefix)'==''">Acme.</DASDK_PrereleasePackagePrefix>
    <DASDK_IsStableBranchRegex Condition="'$(DASDK_IsStableBranchRegex)'==''">^(main|release/.+)$</DASDK_IsStableBranchRegex>
    <IsPackable Condition="'$(IsPackable)'==''">True</IsPackable>
    <DASDK_Module_Roslyn Condition="'$(DASDK_Module_Roslyn)'==''">true</DASDK_Module_Roslyn>
  </PropertyGroup>

  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" Version="11.0.0" />
</Project>
```

- **The version on the import** is the kit version every repository that uses your SDK builds with: it wins over a `DragoAnt.Build.Sdk` entry in the repository's `global.json`, which is then ignored without a warning. Moving to a new kit release is a new version of your SDK.
- **The owner.** `ManufacturerName` and `FullManufacturerName` are empty in the kit, so nothing but your name reaches a package; the kit derives `Authors` and `LegalTrademarks` from the first, `Company` and `Copyright` from the second. With the file above, a library packs with `<authors>Acme</authors>`, `<copyright>Copyright (c) <year> Acme Corporation</copyright>`, your icon and its `iconUrl`.
- **The version strategy** is `ReleaseTag` unless you choose another. Set another for CI only (`Condition="'$(CI)'=='true'"`): a value on a developer machine would replace its `9999.0.0`, with the warning [`DASDKOVR001`](../reference/codes.md#dasdkovr001).
- **Modules.** `DASDK_Module_<Name>` with a condition changes a module's default for your repositories ([Choosing modules](../reference/modules.md#choosing-modules)).
- **Every other default** in the [owner layer table](./customizing.md#the-owner-layer) and the [property reference](../reference/properties.md) works the same way. To point the code links at your own copy of the code reference, set `DASDK_CodesHelpBaseUrl`.

## `Sdk/Sdk.targets`

```xml
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" Version="11.0.0" />
</Project>
```

Use the same version as in `Sdk.props`. Your own targets, if any, go before or after the import.

## A repository that uses it

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "Acme.Build.Sdk": "1.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="Sdk.props" Sdk="Acme.Build.Sdk" />
</Project>

<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="Acme.Build.Sdk" />
</Project>
```

Do not list `DragoAnt.Build.Sdk` in the repository's `global.json` as well: your SDK's `Version` decides, and a second entry only misleads the reader.

The repository root, the local files and everything else work as with the kit's own SDK ([SDK delivery](../concepts/sdk.md#the-repository-root)).

## Enforcing a module

A default with a condition can be switched back by a repository. To make a module mandatory for every repository on your SDK, set it **without** a condition before the import:

```xml
<DASDK_Module_EF>true</DASDK_Module_EF>
```

A value a repository sets in its `Directory.Build.props` is overwritten by yours, because your `Sdk.props` runs after it; only `-p:` on the command line still wins, since MSBuild never overrides a global property. Add a check you want on everywhere, such as a banned package, the same way; it joins the kit's own list:

```xml
<ItemGroup>
  <DASDK_RestrictPackageReference Include="Newtonsoft.Json" Type="Error" Message="Use System.Text.Json." />
</ItemGroup>
```

## Testing your SDK

Pack it to a local folder and build one of your repositories against it, with a version you have not used before and `NUGET_PACKAGES` pointing at a folder of its own, as in [Testing a local build](./install-and-update.md#testing-a-local-build). Check the result with `dotnet msbuild <project> -getProperty:Authors -getProperty:PackageIconPath -getProperty:DASDK_ToolkitDir`.
