# Analyzers and rule severities

An analyzer reads the code while it compiles and reports what breaks a rule. A company, a chapter, a team and a repository can each bring rules, and none of it is on until one of them says so: a repository that sets nothing here builds as if this page did not exist.

| What | How | Where |
| --- | --- | --- |
| Microsoft's rules (`CA…`) | [one property](#microsofts-rules) | any level, or a repository |
| the severity of one rule | [a rule file](#rule-files) | any level; `.editorconfig` in a repository |
| rules of your own | [an analyzer package](#an-analyzer-package-of-your-own) with its own version | any level, or a repository |

The levels are the [files of a company SDK](./customizing.md#company-and-team-files): `company/init.*`, a file per chapter, a file per team. A repository on `DragoAnt.Build.Sdk` itself has the property and its `.editorconfig`.

## Microsoft's rules

The [code-quality rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/) are part of the .NET SDK, so there is no package to add. `DASDK_MicrosoftRules` (the feature `Core.MicrosoftRules`) switches them on:

| Value | Rules |
| --- | --- |
| nothing, or `off` | the .NET SDK's default: a handful of warnings, the rest hints of the IDE |
| `recommended` | about 150, the set Microsoft recommends |
| `all` | about 280, among them rules that contradict each other's style: a list to choose from rather than one to keep |

```xml
<!-- company/teams/payments.props: the team tries them -->
<DASDK_MicrosoftRules Condition="'$(DASDK_MicrosoftRules)'==''">recommended</DASDK_MicrosoftRules>
```

```xml
<!-- Directory.Build.props of one of its repositories, above the Sdk.props import: not here -->
<DASDK_MicrosoftRules>off</DASDK_MicrosoftRules>
```

The first that sets it wins: the project, the repository, its team, its chapter, the company. Another word stops the build with [`DASDKRULE001`](../reference/codes.md#dasdkrule001).

- **A finding is a warning**, also where `TreatWarningsAsErrors` is on, so switching a set on breaks no build. The few rules the .NET SDK warns of without a set, such as `CA2200` (a rethrow that loses the stack trace), stay the errors they were. `<CodeAnalysisTreatWarningsAsErrors>true</CodeAnalysisTreatWarningsAsErrors>` beside the property makes the whole set errors; [one at a time](#from-warning-to-error) is the usual way.
- **Test projects** and their helper libraries have no `CA1707`: the name of a test is a sentence with underscores.
- **Every target framework** gets the rules, .NET Standard and .NET Framework too, where the .NET SDK alone runs none.
- **Code style** (`IDE…`) stays as it is; its rules are the repository's `.editorconfig`.
- The set follows the target framework: a move to a new .NET can bring new rules, as warnings.

What you set of the .NET SDK's own properties, [`AnalysisMode`](https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#analysismode) or `AnalysisLevel`, wins over the value this switch gives it.

## Rule files

A `.globalconfig` file gives rules a severity: `error`, `warning`, `suggestion` (the IDE alone shows it) or `none`. It works for every rule: Microsoft's, the compiler's (`CS…`) and an analyzer package's.

```ini
# company/teams/payments.globalconfig
is_global = true
global_level = 40

# Money is written with the culture of the shop, never with the server's.
dotnet_diagnostic.CA1305.severity = error
```

A severity here also runs a rule that `DASDK_MicrosoftRules` leaves off, so a level can have two rules and no set.

**Who wins.** For a rule in two files the higher `global_level` counts, and when the numbers are the same the compiler takes **neither**. So each level has a fixed number:

| Level | File | `global_level` | Loaded by |
| --- | --- | --- | --- |
| company | `company/init.globalconfig` | `10` | its name |
| chapter | `company/chapters/shop.globalconfig` | `20` | a line in `shop.props`, below |
| part of a chapter | `company/chapters/shop.checkout.globalconfig` | `30` | a line in `shop.checkout.props` |
| team | `company/teams/payments.globalconfig` | `40` | its name |
| repository | `.globalconfig` in its root | `100`, by its name | the .NET SDK |
| repository | `.editorconfig` | above every number | the .NET SDK |

The SDK knows no chapters: the [file of a chapter](./customizing.md#levels-between-team-and-company), which its teams import, names the rule file beside it:

```xml
<!-- company/chapters/shop.props -->
<Project>
  <PropertyGroup>
    <PackageTags>$(PackageTags);shop</PackageTags>
  </PropertyGroup>
  <ItemGroup>
    <GlobalAnalyzerConfigFiles Include="$(MSBuildThisFileDirectory)shop.globalconfig" />
  </ItemGroup>
</Project>
```

`da-sdk generate` follows these imports for every team and refuses a file whose number does not win over the level above it, two files of one repository with the same number, a number outside `0` to `99`, a file without `is_global = true`, and one that nothing includes.

## From warning to error

1. Switch the set on for one team, and build. The list of what it finds, most frequent first:

    ```sh
    dotnet build --no-incremental | grep -oE 'warning CA[0-9]+' | sort | uniq -c | sort -rn
    ```

2. Switch off what the team will never fix, `severity = none` in the team's file, with the reason in a comment. A warning nobody acts on hides the one somebody should.
3. Take a rule that finds real defects and has few findings. Fix them in every repository of the team, then write `severity = error` in the same file. A new finding now stops the build.
4. Move a rule that two teams have into the file of their chapter or of the company, and delete the two lines.

A repository that is not ready writes `dotnet_diagnostic.CA1305.severity = warning` under `[*.cs]` in its `.editorconfig` and removes the line later.

## Silencing one finding

The rule stays on, the reason stays beside the code:

```csharp
[SuppressMessage("Globalization", "CA1305", Justification = "A log line, read by us alone.")]
```

`#pragma warning disable CA1305` and `restore` do it for a few lines. For a folder, an `.editorconfig` section does: `[src/Generated/**.cs]` with `dotnet_diagnostic.CA1305.severity = none`. `NoWarn` silences a rule in a whole project, and no file above can switch it on again.

## An analyzer package of your own

An analyzer is a package like any other ([building one](./roslyn.md)), and a [package family](../reference/implicit-packages.md#a-family-of-your-own) of one id brings it. The family's file has the reference too:

```xml
<!-- company/implicit-packages/shop-analyzers.targets -->
<Project>
  <ItemGroup>
    <PackageVersion Include="Acme.Shop.Analyzers" Version="$(ACME_ShopAnalyzersVersion)" VersionProperty="ACME_ShopAnalyzersVersion" />
    <PackageReference Include="Acme.Shop.Analyzers" Exclude="@(PackageReference)" PrivateAssets="all" Allowed="True"
                      Condition="'$(ACME_ShopAnalyzersVersion)'!='' AND '$(ACME_ShopAnalyzersVersion)'!='off'" />
  </ItemGroup>
</Project>
```

The version property is the switch. The level that wants the package gives it a value, a version of the analyzers' own that follows no other package:

```xml
<!-- company/chapters/shop.props -->
<ACME_ShopAnalyzersVersion Condition="'$(ACME_ShopAnalyzersVersion)'==''">1.4.0</ACME_ShopAnalyzersVersion>
```

| Where | Line | Effect |
| --- | --- | --- |
| a repository of the chapter | none | version 1.4.0 |
| a repository that tries the next one | `<ACME_ShopAnalyzersVersion>2.0.0-beta.1</ACME_ShopAnalyzersVersion>` | that version |
| a repository that does not want it | `<ACME_ShopAnalyzersVersion>off</ACME_ShopAnalyzersVersion>` | no reference |
| a repository of another chapter | none | no reference; with a version, that one |

`PrivateAssets="all"` keeps the analyzer out of the packages you publish, so their consumers never get it, and `Allowed="True"` lets it pass a repository that [allows only listed references](../reference/build.md#reference-checks). Its rules get their severities in the same rule files. Unlike Microsoft's, a warning of your own package is an error under `TreatWarningsAsErrors`: ship a new rule as `suggestion`, or name it in `WarningsNotAsErrors` until the repositories are clean.

## A review comment you keep writing

Said for the third time, it is a rule. The cheapest home first:

1. **A rule that exists.** Look in [Microsoft's list](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/) and set its severity in the team's file. "Pass the cancellation token on" is `CA2016`.
2. **A package nobody should use.** [`DASDK_RestrictPackageReference`](../reference/build.md#reference-checks), one line.
3. **A type or method nobody should call.** [`Microsoft.CodeAnalysis.BannedApiAnalyzers`](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md) as an analyzer package of the level, and a `BannedSymbols.txt` in `company/`, which the family's file adds with `<AdditionalFiles Include="$(MSBuildThisFileDirectory)../BannedSymbols.txt" />`. Its line `P:System.DateTime.Now;Use TimeProvider` reports `RS0030`.
4. **Anything else** is an analyzer of your own: a `Roslyn` project, a test with the code from the review, a `suggestion` at first.

Start every new rule as a warning in one team, and write the reason beside its severity: the comment you no longer have to give.

## An example company

Acme has the chapter `shop` with the teams `payments` and `web`:

| File | Says |
| --- | --- |
| `init.globalconfig` (`10`) | `CA2016` is an error: every service has to stop when it is told to |
| `chapters/shop.props` | `ACME_ShopAnalyzersVersion` 1.4.0, and the line for `shop.globalconfig` |
| `chapters/shop.globalconfig` (`20`) | `SHOP001` is an error |
| `teams/payments.props` | imports `shop.props`; `DASDK_MicrosoftRules` is `recommended` |
| `teams/payments.globalconfig` (`40`) | `CA1305` is an error, `CA1848` is `none` |
| `teams/web.props` | imports `shop.props` |

| A repository of | `CA2016` | `SHOP001` | `CA1305` | the other recommended rules |
| --- | --- | --- | --- | --- |
| `payments` | error | error | error | warnings, but for `CA1848` |
| `web` | error | error | off | off |
| no team | error | off | off | off |
