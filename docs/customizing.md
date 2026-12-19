# Customizing

Three ways to change what the kit does without editing its files (an SDK update replaces them): set a property, add one of the extension files the kit looks for, or hook your own file in around the kit. To use the kit for another owner, publish a [company SDK](./company-sdk.md) on top of it.

## Overriding a default

Almost every default is written as `<X Condition="'$(X)'==''">`, so the first value set wins ([load order](./parts.md#load-order)):

| Where you set it | Effect |
| --- | --- |
| `Directory.Build.props`, above the kit import | every project, before the kit's defaults — the place for repository-wide choices such as `DASDK_VersionStrategy` or `DASDK_TestsAssertions` |
| `Directory.Build.props`, below the kit import | every project, after the kit's props-phase defaults — for values the kit sets unconditionally |
| the csproj | one project; it runs after all props, so it wins except for what the kit decides in the props phase (test-project detection, Roslyn role detection, `TargetFramework` shape) |
| `-p:Name=Value` | one build; a global property beats everything |

## The owner layer

`init.company.props` in the kit's `msbuild/` folder is loaded before every part and holds the owner's defaults; `init.company.targets` is its targets-phase twin (empty for DragoAnt).

| Setting | DragoAnt value | Note |
| --- | --- | --- |
| `ManufacturerName`, `FullManufacturerName` | `DragoAnt` | set them above the kit import; `Authors` and `LegalTrademarks` follow `ManufacturerName`, `Company` and `Copyright` follow `FullManufacturerName` |
| `PackageLicenseExpression` | `MIT`, unless `PackageLicenseFile` is set | |
| `PackageIconPath` | the kit's `res/package.icon.png`, in the SDK package's `Sdk/res/` | |
| `DASDK_DefaultPackageIconUrl` | not set | another owner sets it here to a hosted copy of its icon, so older clients show it too ([Packaging](./packaging.md#package-metadata)) |
| `DASDK_PrereleasePackagePrefix` | `DragoAnt.` | [prerelease check](./build.md#reference-checks) |
| `DASDK_IsStableBranchRegex` | `^(main\|release/.+)$` | |
| `DASDK_VersionStrategy` | `ReleaseTag` | [Versioning](./versioning.md) |
| `IsPackable` | `True` | test projects and code fixes opt out |
| `TreatWarningsAsErrors` | `True` | |
| `NoWarn` | adds `CS1591;xUnit1051` | missing XML docs on public members; `CancellationToken` overloads in tests. Remove `CS1591` below the kit import to gate on XML docs |
| `WarningsNotAsErrors` | adds `NU1901;NU1902;NU1903;NU1904` | a newly disclosed vulnerability stays a warning, so the fix can be scheduled |
| `DASDK_TestingFramework`, `DASDK_TestsAssertions` | `xunit.v3`, `AwesomeAssertions` | [Testing](./testing.md) |
| `DASDK_RestrictPackageReference` | `Moq` as an error | [reference checks](./build.md#reference-checks) |

**Another owner:** publish a [company SDK](./company-sdk.md) that sets your owner, icon and defaults and imports this one; nothing is forked. When your builds may load only packages of your own, [your own copy of the SDK](./rebrand-sdk.md) renames the whole kit. No part names an owner.

## Extension files

The kit imports these from the solution folder (`DASDK_SlnFileDirectory`) when they exist:

| File | Phase | Use |
| --- | --- | --- |
| `Directory.Version.props` | props | `VersionPrefix` ([Versioning](./versioning.md)) |
| `Directory.GlobalUsings.props`, `Directory.GlobalUsings.targets` | props, targets | your own `<Using>` items |
| `Directory.Packages.Metadata.targets` | targets | `PackageReference Update` items with metadata such as `PrivateAssets` |
| `Directory.PackageAsProj.targets` | targets | the package-to-project switches ([PackageAsProj](./optional-parts.md#packageasproj)) |

## Hooks around the kit

Name your own files in `Directory.Build.props` above the kit import; each is imported only when it exists:

| Property | Imported |
| --- | --- |
| `DASDK_BeforeInitProps` | before the owner layer and every part's props |
| `DASDK_AfterInitProps` | after every part's props, the version engine included |
| `DASDK_BeforeInitTargets` | before every part's targets |
| `DASDK_AfterInitTargets` | after every part's targets and audits |

```xml
<PropertyGroup>
  <DASDK_AfterInitTargets>$(MSBuildThisFileDirectory)build/after-kit.targets</DASDK_AfterInitTargets>
</PropertyGroup>
<Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" />
```

`DASDK_BeforeInitTargets` and `DASDK_AfterInitTargets` are read in the targets phase, so they can also be set in the csproj.
