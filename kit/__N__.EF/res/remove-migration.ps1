param (
# Path to an initialization file instead of __LOCAL_FOLDER__/.init/*.ps1
    [string]$initFile = ''
)

. "$PSScriptRoot/init.ps1" -initFile $initFile
if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

$efCommand = 'dotnet ef migrations remove'
dotnet ef migrations remove -c $dbContext -p $dbContextProj -v --no-build
if ($LASTEXITCODE -ne 0)
{
    $code = $LASTEXITCODE
    $host.UI.WriteErrorLine("__CHECK:EF006__")
    exit $code
}
