param (
    [string]$initFile = ''
)

. "$PSScriptRoot/resolve-init-file.ps1"
$initFilePath = Resolve-DASDKEFInitFile $initFile $PSScriptRoot

if (-not (Test-Path $initFilePath)) {
    Write-Error "Initialization file not found at: $initFilePath"
    exit 1
}

# Source the initialization file and handle errors
try {
    . $initFilePath
}
catch {
    Write-Error "Failed to source initialization file: $_"
    exit 1
}

# Build the project
dotnet build $dbContextProj --no-restore
if ($LASTEXITCODE -ne 0) {
    Write-Error "Failed to build project: $dbContextProj"
    exit 1
}

# Update EF tools
dotnet tool update --global dotnet-ef 

Write-Host
