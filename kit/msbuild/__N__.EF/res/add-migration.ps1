param (
# migration name (required)
    [Parameter(Mandatory = $true)][string]$migrationName = '',
# Path to an initialization file instead of __LOCAL_FOLDER__/.init/*.ps1
    [string]$initFile = '',
# $False keeps a migration with an empty Up
    [bool]$removeEmptyMigration = $True,
# $True prints the output of dotnet ef only when it fails
    [bool]$AIAgentRun = $False
)

if ([string]::IsNullOrWhiteSpace($migrationName))
{
    $host.UI.WriteErrorLine("__CHECK:EF005__")
    exit 1
}

. "$PSScriptRoot/init.ps1" -initFile $initFile
if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

$efCommand = "dotnet ef migrations add $migrationName"
$efArguments = @('ef', 'migrations', 'add', $migrationName, '-c', $dbContext, '-p', $dbContextProj, '-v', '--no-build')
if ($AIAgentRun) { $efOutput = & dotnet @efArguments 2>&1 } else { & dotnet @efArguments }
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    if ($AIAgentRun) { $efOutput | ForEach-Object { Write-Host $_ } }
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}
Write-Host "Migration '$migrationName' added."

if ($removeEmptyMigration)
{
    . "$PSScriptRoot/test-migration-file.ps1"
    Test-MigrationFile -migrationName $migrationName -dbContextProj $dbContextProj
}
