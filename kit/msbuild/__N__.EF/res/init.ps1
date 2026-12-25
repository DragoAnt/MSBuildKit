<#
.SYNOPSIS
    Dot-sourced by the EF scripts (__P__EFScriptsDir). Finds the repository folder __LOCAL_FOLDER__/.init/ (the nearest
    one above the current folder) and sources every *.ps1 in it, else ef-scripts-init.ps1 at the repository root, or
    -initFile alone; checks $dbContextProj and $dbContext; builds the DbContext project; updates dotnet-ef in the
    repository's tool manifest at the matching major. An error names the file and exits 1.
#>

param (
    [string]$initFile = ''
)

. "$PSScriptRoot/resolve-init-file.ps1"
$efStartDir = (Get-Location).Path
$efRepositoryRoot = $null
$efOldInitFolders = @('.toolkit/.init', ('.' + 'm' + 'skit/.init'))
for ($dir = [System.IO.Path]::GetFullPath($efStartDir); -not [string]::IsNullOrEmpty($dir); $dir = Split-Path $dir -Parent)
{
    if (Test-Path (Join-Path $dir '__LOCAL_FOLDER__/.init'))
    {
        $efRepositoryRoot = $dir
        break
    }
    $oldInitDir = @($efOldInitFolders | ForEach-Object { Join-Path $dir $_ } | Where-Object { Test-Path $_ })[0]
    if ($null -ne $oldInitDir)
    {
        $host.UI.WriteErrorLine("__CHECK:EF008__")
        exit 1
    }
}
$searchRoot = if ($null -ne $efRepositoryRoot) { $efRepositoryRoot } else { Resolve-__C__EFRoot $efStartDir }

if (-not [string]::IsNullOrWhiteSpace($initFile))
{
    if (-not [System.IO.Path]::IsPathRooted($initFile)) { $initFile = Join-Path $efStartDir $initFile }
    $initFile = [System.IO.Path]::GetFullPath($initFile)
    if (-not (Test-Path $initFile -PathType Leaf))
    {
        $host.UI.WriteErrorLine("__CHECK:EF009__")
        exit 1
    }
    $initFiles = @($initFile)
}
elseif ($null -ne $efRepositoryRoot)
{
    $initFiles = @(Get-ChildItem -Path (Join-Path $efRepositoryRoot '__LOCAL_FOLDER__/.init') -Filter '*.ps1' -File | Sort-Object Name | ForEach-Object { $_.FullName })
}
else
{
    $initFiles = @(@(Join-Path $searchRoot 'ef-scripts-init.ps1') | Where-Object { Test-Path $_ -PathType Leaf })
}
if ($initFiles.Count -eq 0)
{
    $host.UI.WriteErrorLine("__CHECK:EF001__")
    exit 1
}

# The scripts' own state: an init script may set any variable, the repository root stays the one found above.
$efScriptRoot = $searchRoot
foreach ($file in $initFiles)
{
    try
    {
        . $file
        Write-Host "Loaded: $file" -ForegroundColor Green
    }
    catch
    {
        $host.UI.WriteErrorLine("__CHECK:EF002__")
        exit 1
    }
}
$searchRoot = $efScriptRoot

$missing = @('dbContextProj', 'dbContext' | Where-Object { -not (Get-Variable -Name $_ -ValueOnly -ErrorAction SilentlyContinue) })
if ($missing.Count -gt 0)
{
    $host.UI.WriteErrorLine("__CHECK:EF003__")
    exit 1
}

dotnet build $dbContextProj --no-restore
if ($LASTEXITCODE -ne 0)
{
    $host.UI.WriteErrorLine("__CHECK:EF004__")
    exit 1
}

# The dotnet-ef major: $efToolMajorVersion of an init script, else the first netN.0 TargetFramework of a
# Directory.Build.props above $searchRoot, else the sdk.version major of the nearest global.json.
$globalJsonDir = $null
$globalJsonMajor = $null
for ($dir = $searchRoot; -not [string]::IsNullOrEmpty($dir); $dir = Split-Path $dir -Parent)
{
    $props = Join-Path $dir 'Directory.Build.props'
    if ($null -eq $efToolMajorVersion -and (Test-Path $props))
    {
        [xml]$xml = Get-Content $props
        $targetFramework = $xml.Project.PropertyGroup | Where-Object { $_.TargetFramework } | Select-Object -ExpandProperty TargetFramework -First 1
        if ($targetFramework -match 'net(\d+)\.') { $efToolMajorVersion = $Matches[1] }
    }
    $globalJson = Join-Path $dir 'global.json'
    if ($null -eq $globalJsonDir -and (Test-Path $globalJson))
    {
        $globalJsonDir = $dir
        $sdkVersion = (Get-Content $globalJson -Raw | ConvertFrom-Json).sdk.version
        if (-not [string]::IsNullOrWhiteSpace($sdkVersion)) { $globalJsonMajor = ($sdkVersion -split '\.')[0] }
    }
}
if ($null -eq $efToolMajorVersion) { $efToolMajorVersion = $globalJsonMajor }
if (-not $efToolMajorVersion)
{
    $host.UI.WriteErrorLine("__CHECK:EF010__")
    exit 1
}

$toolRoot = if ($null -ne $efRepositoryRoot) { $efRepositoryRoot } elseif ($null -ne $globalJsonDir) { $globalJsonDir } else { $searchRoot }
if (-not (Test-Path (Join-Path $toolRoot '.config/dotnet-tools.json')))
{
    Write-Host "Creating the dotnet tool manifest in $toolRoot"
    Push-Location $toolRoot
    try { dotnet new tool-manifest } finally { Pop-Location }
}

Write-Host "Updating dotnet-ef to $efToolMajorVersion.*"
Push-Location $toolRoot
try { dotnet tool update dotnet-ef --version "$efToolMajorVersion.*" } finally { Pop-Location }
if ($LASTEXITCODE -ne 0)
{
    $host.UI.WriteErrorLine("__CHECK:EF011__")
    exit 1
}
Write-Host
