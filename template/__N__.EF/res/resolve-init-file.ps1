# The repository root of the EF scripts: __P__SlnFileDirectory when the build exported it, else the folder of the nearest
# global.json (else Directory.Build.props) above the start folder, else the start folder.
function Resolve-__C__EFRoot([string]$startDir = (Get-Location).Path) {
    $root = $env:__P__SlnFileDirectory
    foreach ($marker in 'global.json', 'Directory.Build.props') {
        if (-not [string]::IsNullOrWhiteSpace($root)) { break }
        for ($dir = [System.IO.Path]::GetFullPath($startDir); $dir; $dir = [System.IO.Path]::GetDirectoryName($dir)) {
            if (Test-Path (Join-Path $dir $marker)) { $root = $dir; break }
        }
    }
    if ([string]::IsNullOrWhiteSpace($root)) { $root = $startDir }
    return [System.IO.Path]::GetFullPath($root)
}
