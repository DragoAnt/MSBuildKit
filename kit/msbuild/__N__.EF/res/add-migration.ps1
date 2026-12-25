param (
# migration name (required)
    [Parameter(Mandatory = $true)][string]$migrationName = '',
# Path to an initialization file instead of __LOCAL_FOLDER__/.init/*.ps1
    [string]$initFile = ''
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

. "$PSScriptRoot/test-migration-file.ps1"

$efCommand = "dotnet ef migrations add $migrationName"
dotnet ef migrations add $migrationName -c $dbContext -p $dbContextProj -v --no-build
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}

Write-Host

Test-MigrationFile -migrationName $migrationName -dbContextProj $dbContextProj
