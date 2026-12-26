# ImplicitPackages: the versions of package families

This module, a part of every copy, gives packages their versions, so a project writes only `<PackageReference Include="..." />`. With [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) (`ManagePackageVersionsCentrally=true`) it declares `PackageVersion` items; without it the version goes onto a `PackageReference` that has none.

Packages come in **families**: a list of ids that share one version property. Every family, the SDK's own and a company's, follows the same rules:

| | |
| --- | --- |
| **On** | the version property has a value |
| **Off** | it has none, and nothing is said; or it is `off`, which switches a family off whose version comes from elsewhere: a default, a team, another family |
| **All off** | `<DASDK_ImplicitPackageVersions>False</DASDK_ImplicitPackageVersions>` |
| **A package without a version** | a project references a package of a family that is off, and no `Version`, `VersionOverride` or `PackageVersion` of yours gives one: [`DASDKFAM001`](./codes.md#dasdkfam001), one error with every such package and its property, in place of NuGet's `NU1010`; in an IDE's design-time build a warning. With all off it names the switch |
| **A version of your own** | a `PackageVersion` of yours for the same id wins, with the warning [`DASDKDUP001`](./codes.md#dasdkdup001), which names your file, the SDK's file and the property of the family. Your file is the one that includes the item; a version it does not write, set by a `<PackageVersion Update="..." />` elsewhere, gets a remark that says so. An `Update` alone does nothing to a family's package, which is declared after your files: write `Include` |

Set the properties in `Directory.Packages.props` or `Directory.Build.props`. The families of the SDK are the [test packages](./testing.md#package-versions), which have default versions, and Microsoft's.

## Microsoft

The feature `ImplicitPackages.Microsoft`: Microsoft's packages that do not ship with the .NET SDK, ASP.NET Core (`Microsoft.AspNetCore.*`), Entity Framework Core (`Microsoft.EntityFrameworkCore.*`) and the `Microsoft.Extensions.*` and `System.*` runtime packages, 210 ids. Two kinds of package, one version property each, and every target framework can be moved on its own:

| Kind | One version for every target | Per target framework |
| --- | --- | --- |
| framework-bound: ASP.NET Core, EF Core | `DASDK_MicrosoftPackagesVersion` | `DASDK_MicrosoftPackagesVersion_Net8` … `_Net11` |
| runtime: `Microsoft.Extensions.*`, `System.*`, `Microsoft.Bcl.*` | `DASDK_MicrosoftRuntimePackagesVersion` (unset: the framework-bound one) | `DASDK_MicrosoftRuntimePackagesVersion_Net8` … `_Net11` |

A per-target property wins over the one for every target. A target without a line of its own (`netstandard2.0`, .NET Framework) takes the `net10.0` version.

```xml
<!-- One line for every target, but net11.0 on its own: -->
<DASDK_MicrosoftPackagesVersion>10.0.16</DASDK_MicrosoftPackagesVersion>
<DASDK_MicrosoftPackagesVersion_Net11>11.0.1</DASDK_MicrosoftPackagesVersion_Net11>
```

The three packages first released with .NET 10 (`Microsoft.Extensions.Validation`, `Microsoft.AspNetCore.JsonPatch.SystemTextJson`, `System.Linq.AsyncEnumerable`) take the runtime packages' `net10.0` version on `net8.0` and `net9.0` too. Two have no 11.x release (`Microsoft.Extensions.ApiDescription.Client`, `Microsoft.AspNetCore.ConcurrencyLimiter`): on `net11.0` they take the framework-bound `net10.0` version, and none when that is an 11.x version too; `DASDKFAM001` then names `DASDK_MicrosoftPackagesVersion_Net10`.

### The tested versions

`<DASDK_MicrosoftTestedVersions>true</DASDK_MicrosoftTestedVersions>` gives what you leave unset the versions this release of the SDK is tested with (the feature `ImplicitPackages.MicrosoftVersions`):

| Kind | `net8.0` | `net9.0` | `net10.0` | `net11.0` |
| --- | --- | --- | --- | --- |
| framework-bound | `8.0.34` | `9.0.23` | `10.0.16` | `11.0.1` |
| runtime | `10.0.16` | `9.0.23` | `10.0.16` | `11.0.1` |

Each target framework gets its own release line, because an ASP.NET Core or EF Core release targets only its own .NET, also when the build runs on the .NET SDK 11. The runtime packages no longer ship on every .NET 8 patch, so on `net8.0` they take the .NET 10 line, which targets `net8.0` as well.

## A family of your own

A company, in its [company folder](../how-tos/customizing.md#company-and-team-files), writes a file per family, `company/implicit-packages/<family>.targets`, with data and no logic. `da-sdk generate` finds the files by their folder and lists them in `Sdk.targets`:

```xml
<!-- company/implicit-packages/platform.targets -->
<Project>
  <ItemGroup>
    <PackageVersion Include="Contoso.Platform.Hosting;
                             Contoso.Platform.Messaging"
                    Version="$(CTSDK_PlatformPackagesVersion)" VersionProperty="CTSDK_PlatformPackagesVersion" />
  </ItemGroup>
</Project>
```

The item is always there, also while the property is empty; `VersionProperty` is the name the messages print. A family that follows another sets its property from the other's above the items. The file may also hold what belongs to this family alone, a reference every project gets for example. A team or a level above it writes the same item in its `.targets` file.

An analyzer package is such a family, with its reference in the file and its version in the file of the level that wants it: [An analyzer package of your own](../how-tos/analyzers.md#an-analyzer-package-of-your-own).

**No version in the SDK.** A company whose repositories set every version, and whose test suite package brings the test stack, switches the two features with versions off: `Testing.Stack` and `ImplicitPackages.MicrosoftVersions`.
