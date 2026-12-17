# -initFile wins (relative to the scripts folder); else ef-scripts-init.ps1 in the repository root: four folders up
# with plain files, and in Sdk delivery MSKit_SlnFileDirectory's rule from the current folder.
function Resolve-MSKitEFInitFile([string]$initFile, [string]$scriptsDir = $PSScriptRoot, [string]$startDir = (Get-Location).Path) {
    if (-not [string]::IsNullOrWhiteSpace($initFile)) {
        if ([System.IO.Path]::IsPathRooted($initFile)) { return $initFile }
        return [System.IO.Path]::GetFullPath((Join-Path $scriptsDir $initFile))
    }
    if (-not (Test-Path (Join-Path $scriptsDir '../../../Sdk.props'))) {
        return [System.IO.Path]::GetFullPath((Join-Path $scriptsDir '../../../../ef-scripts-init.ps1'))
    }
    $root = $env:MSKit_SlnFileDirectory
    foreach ($marker in 'global.json', 'Directory.Build.props') {
        if (-not [string]::IsNullOrWhiteSpace($root)) { break }
        for ($dir = [System.IO.Path]::GetFullPath($startDir); $dir; $dir = [System.IO.Path]::GetDirectoryName($dir)) {
            if (Test-Path (Join-Path $dir $marker)) { $root = $dir; break }
        }
    }
    if ([string]::IsNullOrWhiteSpace($root)) { $root = $startDir }
    return [System.IO.Path]::GetFullPath((Join-Path $root 'ef-scripts-init.ps1'))
}
