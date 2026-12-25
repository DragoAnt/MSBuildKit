# Parity: a repository's versions against its packages'

The optional `Parity` module (`DASDK_Module_Parity=true`, above the SDK import) compares the package versions a repository declares itself with the versions its packages ask for. A repository that updates by raising one family of packages keeps a few versions of its own beside it; they stay behind or run ahead, and nothing says so. NuGet stops an older version only of a package a project references directly (`NU1605`): a `PackageVersion` no project references, lower than what the graph asks for, passes in silence.

```xml
<!-- Directory.Packages.props -->
<ItemGroup>
  <DASDK_ParitySource Include="platform" Packages="Contoso.Platform.*" />
  <DASDK_ParitySource Include="toolkit" Packages="Contoso.Toolkit;Contoso.Toolkit.*" />
</ItemGroup>
```

A **source** is a set of packages, `Packages`: ids, or the start of ids with a `*` at the end, separated by `;`. What it asks for is what those of its packages that are in the restored graph depend on. Sources are ordered, and the first one that asks for a package decides:

- **[`DASDKPAR001`](./codes.md#dasdkpar001)**: the repository's version is older or newer than the one asked for. "Newer" needs the whole solution, so a build of one project reports "older" only.
- **[`DASDKPAR002`](./codes.md#dasdkpar002)**: a later source asks for a higher version than the first. Restore takes the higher one, so the fix is in that source.

Compared are `PackageVersion` and `VersionOverride`. Not compared: the versions the SDK declares, a package no source asks for, the packages of your own sources (you raise those yourself), and floating versions. A finding is printed once per build. The check runs before the compiler, never in a design-time build or before a restore, and only with central package management.

## Microsoft's packages

The last source is built in: `Microsoft.*` and `System.*`, with `Newer="ignore"`. That metadata, on any source, says a version above the asked one is normal, as a monthly patch is: only an older one is reported, and the source never makes a `DASDKPAR002`. `<DASDK_ParityMicrosoft>False</DASDK_ParityMicrosoft>` leaves the source out.

## Settings

- **One package at another version on purpose:** `NoWarn` on its line, `<PackageVersion Include="Acme.Json" Version="2.0.0" NoWarn="DASDKPAR001" />`. `$(NoWarn)` in `Directory.Build.props` silences a code everywhere; in one csproj it does not, as the finding is the solution's.
- **A source the repository does not reference:** download its packages beside the graph with NuGet's own item, at one exact version. The check reads them, and no project or package depends on them: `<PackageDownload Include="Contoso.Platform.Hosting" Version="[8.10.1]" />`.
- **A package that brings another in its own version**, where the sources ask only for the other: `<DASDK_ParityPair Include="protobuf-net" With="protobuf-net.Core" />` compares `protobuf-net` with the `protobuf-net.Core` they ask for.
- **A source of a company SDK** goes: `<DASDK_ParitySource Remove="toolkit" />`.
