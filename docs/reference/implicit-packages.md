# Implicit package versions

With [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) (`ManagePackageVersionsCentrally=true`) the kit declares the `PackageVersion` of packages its modules reference or that a repository commonly needs, so a project writes only `<PackageReference Include="..." />`. Each such item carries `ControlledBy` metadata; a `PackageVersion` of your own for the same id fails with [`DASDKDUP001`](./codes.md#dasdkdup001): set the kit's version property instead. `DASDK_ImplicitPackageVersions=False` turns all of them off. The test stack's versions are on the [Testing](./testing.md) page.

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

The module has the ids in four lists: framework-bound, runtime, first released with .NET 10 (`new10`), and without an 11.x release (`no11`). A [generated copy](../how-tos/generate-sdk.md) moves an id to another list, or adds one, with `microsoft <list> <id>...`; with `microsoft-lists replace` its lines are the only ids. A company whose repositories already split the two kinds otherwise keeps its split, and the module replaces its own family lines:

```text
module             Microsoft on
microsoft          framework Microsoft.Extensions.Validation Microsoft.AspNetCore.JsonPatch.SystemTextJson Microsoft.EntityFrameworkCore.Tasks
microsoft          runtime System.Drawing.Common Microsoft.Windows.Compatibility Microsoft.Net.Http.Headers
```

## Families

The optional `Families` module declares the versions of package **families**: packages a company releases together, sharing one version property. The kit itself declares none; a [generated copy](../how-tos/generate-sdk.md) lists its families in its configuration, and the generator writes the module from them:

```text
family             Platform CTSDK_PlatformPackagesVersion 2.4.0
family-packages    Platform Contoso.Platform.Abstractions Contoso.Platform.Hosting
family             Toolkit CTSDK_ToolkitPackagesVersion
family-packages    Toolkit Contoso.Toolkit.Shared Contoso.Toolkit.Testing
```

Every package of a family gets a `PackageVersion` at the family's version property. A family with a default version applies to every repository; a family without one applies once a repository sets its property, for example `<CTSDK_ToolkitPackagesVersion>3.1.0</CTSDK_ToolkitPackagesVersion>` in `Directory.Build.props`. A default may also name another family's property, `$(CTSDK_ToolkitPackagesVersion)`, to keep two families in step.

Like every implicit version, a family applies under central package management only, by design: a `PackageVersion` item means nothing to a repository without it, where each `PackageReference` carries its own `Version`.
