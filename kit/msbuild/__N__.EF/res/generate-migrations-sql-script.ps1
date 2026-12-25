param (
# The migration the script starts after (its changes are not in the script); 0 for the first one
    [Parameter(Mandatory = $true)][string]$fromMigration = '',
# The file of the script, relative to the repository root
    [string]$outputScriptName = 'migrations.sql',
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

# Idempotent: each migration checks the history table first, so the script runs on a database at any of them.
$outputPath = Join-Path $searchRoot $outputScriptName
$efCommand = "dotnet ef migrations script $fromMigration --idempotent"
dotnet ef migrations script $fromMigration --idempotent -o $outputPath -c $dbContext -p $dbContextProj -v --no-build
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}
Write-Host "SQL script written: $outputPath"
