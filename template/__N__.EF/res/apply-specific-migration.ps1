param (
# The migration the database goes to, up or down: the name of one migration, or 0 for none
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

$efCommand = "dotnet ef database update $migrationName"
dotnet ef database update $migrationName -c $dbContext -p $dbContextProj -v --no-build
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}
