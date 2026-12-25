# Customizing the defaults

Three ways to change what the kit does without editing its files (an SDK update replaces them): set a property, add one of the extension files the kit looks for, or hook your own file in around the kit. To use the kit for another owner, publish a [company SDK](./company-sdk.md) on top of it.

## Overriding a default

Almost every default is written as `<X Condition="'$(X)'==''">`, so the first value set wins ([load order](../reference/modules.md#load-order)):

| Where you set it | Effect |
| --- | --- |
| `Directory.Build.props`, above the kit import | every project, before the kit's defaults — the place for repository-wide choices such as `DASDK_VersionStrategy` or `DASDK_TestsAssertions` |
| `Directory.Build.props`, below the kit import | every project, after the kit's props-phase defaults — for values the kit sets unconditionally |
| the csproj | one project; it runs after all props, so it wins except for what the kit decides in the props phase (test-project detection, Roslyn role detection, `TargetFramework` shape) |
| `-p:Name=Value` | one build; a global property beats everything |

## The owner layer

The published package is neutral: it gives a repository no name, licence, icon or rule. Whose defaults apply is decided in one of three places:

| Default | Neutral: `DragoAnt.Build.Sdk` as it is | With `DASDK_OwnerDefaults=true` | A [generated copy](./generate-sdk.md) |
| --- | --- | --- | --- |
| `ManufacturerName`, `FullManufacturerName` | none | `DragoAnt` | `manufacturer`, `full-manufacturer` |
| `PackageLicenseExpression` | none | `MIT` | `license` |
| `PackageIconPath` | none | the kit's icon | `company/package.icon.png`, else none |
| `IsPackable` | `false` | `True` | `packable` (`false`) |
| `TreatWarningsAsErrors` | not set | `True` | `warnings-as-errors` (`true`) |
| `DASDK_IsStableBranchRegex` | `^main$` | `^(main\|release/.+)$` | `stable-branches` (`^main$`) |
| `DASDK_VersionStrategy` | `ReleaseTag` | `ReleaseTag` | `version-strategy` (`ReleaseTag`) |
| `DASDK_PrereleasePackagePrefix` | none | `DragoAnt.` | a company file |
| `NoWarn` | nothing added | `CS1591;xUnit1051` | a company file |
| `WarningsNotAsErrors` | nothing added | `NU1901` to `NU1904`: a newly disclosed vulnerability stays a warning, so the fix can be scheduled | the same, with `warnings-as-errors true` |

The middle column is [`company/before-sdk.props`](https://github.com/DragoAnt/MSBuildKit/blob/main/company/before-sdk.props), for the repositories of the kit's owner; the kit's own sample uses it. Set the switch, like every value here, above the import. `Authors` and `LegalTrademarks` follow `ManufacturerName`; `Company` and `Copyright` follow `FullManufacturerName`, which is `ManufacturerName` when you set only that.

**Another owner:** publish a [company SDK](./company-sdk.md) that sets your owner, icon and defaults and imports this one; nothing is forked. When your builds may load only packages of your own, [your own copy of the SDK](./generate-sdk.md) renames the whole kit. No module names an owner.

## Extension files

The kit imports these from the solution folder (`DASDK_SlnFileDirectory`) when they exist:

| File | Phase | Use |
| --- | --- | --- |
| `Directory.Version.props` | props | `VersionPrefix` ([Versioning](../reference/versioning.md)) |
| `Directory.GlobalUsings.props`, `Directory.GlobalUsings.targets` | props, targets | your own `<Using>` items |
| `Directory.Packages.Metadata.targets` | targets | `PackageReference Update` items with metadata such as `PrivateAssets` |

## Hooks around the kit

Name your own files in `Directory.Build.props` above the kit import; each is imported only when it exists (the feature `Core.InitHooks`; a generated copy can leave the four properties out):

| Property | Imported |
| --- | --- |
| `DASDK_BeforeInitProps` | before the owner's defaults and every module's props |
| `DASDK_AfterInitProps` | after every module's props, the version engine included |
| `DASDK_BeforeInitTargets` | before every module's targets |
| `DASDK_AfterInitTargets` | after every module's targets and audits |

```xml
<PropertyGroup>
  <DASDK_AfterInitTargets>$(MSBuildThisFileDirectory)build/after-kit.targets</DASDK_AfterInitTargets>
</PropertyGroup>
<Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
```

`DASDK_BeforeInitTargets` and `DASDK_AfterInitTargets` are read in the targets phase, so they can also be set in the csproj.
