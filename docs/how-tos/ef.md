# Running EF migrations from scripts

The optional `EF` module ships PowerShell scripts around [`dotnet ef`](https://learn.microsoft.com/ef/core/cli/dotnet) migrations in its `res/` folder, so a repository adds, applies and scripts migrations without repeating the context and its project.

## Setting up the scripts

Switch the module on with `DASDK_Module_EF=true` ([Choosing modules](../reference/modules.md#choosing-modules)). The scripts read the context and its project from every `*.ps1` in the repository's `.msbuild/.init/` folder (in name order), or from `ef-scripts-init.ps1` at the repository root when there is no such folder:

```powershell
# .msbuild/.init/ef-init.ps1
$dbContext = 'OrdersDbContext'
$dbContextProj = "$PSScriptRoot/../../src/Acme.Orders.Data/Acme.Orders.Data.csproj"
```

## Running a script

The scripts are in the package; ask a project for their folder and run them from there:

```sh
dotnet msbuild src/Acme.Orders.Data/Acme.Orders.Data.csproj -getProperty:DASDK_EFScriptsDir
pwsh <that folder>/add-migration.ps1 -migrationName AddShippingAddress
pwsh <that folder>/apply-migrations.ps1
pwsh <that folder>/apply-specific-migration.ps1 -migrationName AddOrders
pwsh <that folder>/generate-migrations-sql-script.ps1 -fromMigration AddOrders
pwsh <that folder>/remove-migration.ps1
```

`DASDK_EFScriptsDir` is the `DragoAnt.Build.EF/res/` folder inside the package (it is empty unless the module is on). The scripts look for `.msbuild/.init/` in the folder you run them in and each folder above it; without it, `ef-scripts-init.ps1` at the repository root, found by the [repository-root rule](../concepts/sdk.md#the-repository-root): the `DASDK_SlnFileDirectory` environment variable when set, else the nearest folder above with a `global.json`, else with a `Directory.Build.props`.

## EF scripts

What each script runs:

| Script | Runs |
| --- | --- |
| `add-migration.ps1 -migrationName <Name>` | `dotnet ef migrations add`; a migration with an empty `Up` is deleted again (`-removeEmptyMigration $False` keeps it). `-AIAgentRun $True` prints the output of `dotnet ef` only when it fails |
| `apply-migrations.ps1` | `dotnet ef database update` |
| `apply-specific-migration.ps1 -migrationName <Name>` | `dotnet ef database update <Name>`: the database up or down to that migration, `0` for none (the feature `EF.ApplySpecific`, `DASDK_EFApplySpecificMigrationScript`) |
| `generate-migrations-sql-script.ps1 -fromMigration <Name> [-outputScriptName <file>] [-idempotent]` | `dotnet ef migrations script <Name>`: one SQL script of the migrations after `<Name>`, written to `generatedEfMigrationsScript.sql` at the repository root; with `-idempotent` it runs on a database at any of them, which a migration that creates a view or a procedure in plain SQL does not allow (the feature `EF.SqlScript`, `DASDK_EFSqlScriptScript`) |
| `remove-migration.ps1` | `dotnet ef migrations remove` |

Each script first sources the init scripts, builds the context project (`--no-restore`), and updates `dotnet-ef` in the repository's tool manifest (`.config/dotnet-tools.json`, created when missing) at the major of `$efToolMajorVersion` of an init script, else of the first `netN.0` target framework of a `Directory.Build.props` above, else of the `sdk.version` of the nearest `global.json`. A relative `$dbContextProj` is a path from the repository root. An init script may set any variable; the repository root the scripts found stays theirs. `-initFile <path>` uses that one script instead (absolute, or relative to the folder you run the script in). Every error names the file or value and exits with `1`, a failed `dotnet ef` with its own exit code, under a code of the [code reference](../reference/codes.md#entity-framework).

A copy can leave either new script out (`EF.ApplySpecific: off`, `EF.SqlScript: off` under `feature`).
