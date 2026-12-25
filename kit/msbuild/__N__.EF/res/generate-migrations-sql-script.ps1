param (
# The migration the script starts after (its changes are not in the script); 0 for the first one
    [Parameter(Mandatory = $true)][string]$fromMigration = '',
# The file of the script, relative to the repository root
    [string]$outputScriptName = 'generatedEfMigrationsScript.sql',
# The script checks the history table before each migration, so it runs on a database at any of them
    [switch]$idempotent,
# Path to an initialization file instead of __LOCAL_FOLDER__/.init/*.ps1
    [string]$initFile = ''
)

if ([string]::IsNullOrWhiteSpace($fromMigration))
{
    $migrationName = $fromMigration
    $host.UI.WriteErrorLine("__CHECK:EF005__")
    exit 1
}

. "$PSScriptRoot/init.ps1" -initFile $initFile
if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

$outputPath = Join-Path $searchRoot $outputScriptName
$efCommand = "dotnet ef migrations script $fromMigration"
$efOptions = @(if ($idempotent) { '--idempotent' })
dotnet ef migrations script $fromMigration @efOptions -o $outputPath -c $dbContext -p $dbContextProj -v --no-build
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}
Write-Host "SQL script written: $outputPath"
