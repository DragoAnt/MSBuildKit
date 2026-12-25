# Implicit package versions

With [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) (`ManagePackageVersionsCentrally=true`) the kit declares the `PackageVersion` of packages its modules reference or that a repository commonly needs, so a project writes only `<PackageReference Include="..." />`. A `PackageVersion` of your own for the same id wins, with the warning [`DASDKDUP001`](./codes.md#dasdkdup001), which names your file, the SDK's file and the property that pins the whole family. Your file is the one that includes the item; a version it does not write, set by a `<PackageVersion Update="..." />` elsewhere, gets a remark that says so. An item is the SDK's when a file of the SDK package defines it; a company SDK of its own package sets `SdkFile="$(MSBuildThisFileFullPath)"` on its items to have them count so. `DASDK_ImplicitPackageVersions=False` turns all of them off. The test stack's versions are on the [Testing](./testing.md) page.

## Microsoft

The optional `Microsoft` module (`DASDK_Module_Microsoft=true`) declares the versions of Microsoft's packages that do not ship with the .NET SDK: ASP.NET Core (`Microsoft.AspNetCore.*`), Entity Framework Core (`Microsoft.EntityFrameworkCore.*`) and the `Microsoft.Extensions.*` and `System.*` runtime packages, 210 ids.

Two kinds of package, one version property each, and every target framework can be moved on its own:

| Kind | One version for every target | Per target framework | Default per target |
| --- | --- | --- | --- |
| framework-bound: ASP.NET Core, EF Core | `DASDK_MicrosoftPackagesVersion` | `DASDK_MicrosoftPackagesVersion_Net8` … `_Net11` | `net8.0` `8.0.34`, `net9.0` `9.0.23`, `net10.0` `10.0.16`, `net11.0` `11.0.1` |
| runtime: `Microsoft.Extensions.*`, `System.*`, `Microsoft.Bcl.*` | `DASDK_MicrosoftRuntimePackagesVersion` (unset: the framework-bound one) | `DASDK_MicrosoftRuntimePackagesVersion_Net8` … `_Net11` | `net8.0` `10.0.16`, `net9.0` `9.0.23`, `net10.0` `10.0.16`, `net11.0` `11.0.1` |

A per-target property wins over the one for every target, which wins over the default. Set nothing, and each target framework gets its own release line, because an ASP.NET Core or EF Core release targets only its own .NET: a `net8.0` project gets the 8.0 line, a `net10.0` project the 10.0 line, also when the build runs on the .NET SDK 11. A target without a line of its own (`netstandard2.0`, .NET Framework) takes the `net10.0` version.

```xml
<!-- One line for every target, but net11.0 on its own: -->
<DASDK_MicrosoftPackagesVersion>10.0.16</DASDK_MicrosoftPackagesVersion>
<DASDK_MicrosoftPackagesVersion_Net11>11.0.1</DASDK_MicrosoftPackagesVersion_Net11>
```

The runtime packages no longer ship on every .NET 8 patch, so on `net8.0` they default to the .NET 10 line, which targets `net8.0` as well; the three first released with .NET 10 (`Microsoft.Extensions.Validation`, `Microsoft.AspNetCore.JsonPatch.SystemTextJson`, `System.Linq.AsyncEnumerable`) take the runtime packages' `net10.0` version on `net9.0` too. Two packages have no 11.x release (`Microsoft.Extensions.ApiDescription.Client`, `Microsoft.AspNetCore.ConcurrencyLimiter`): on `net11.0` they take the framework-bound `net10.0` version, and the .NET 10 line when that is an 11.x version too (one version for every target).

### The lists

The module has the ids in four lists: framework-bound, runtime, first released with .NET 10 (`new10`), and without an 11.x release (`no11`). A company with ids of its own adds `PackageVersion` items in a file of its own: `<PackageVersion Include="Contoso.Platform.Hosting" Version="$(CTSDK_PlatformPackagesVersion)" />`.
