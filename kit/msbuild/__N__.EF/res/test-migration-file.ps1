function Test-MigrationFile
{
    param (
        [string]$migrationName,
        [string]$dbContextProj
    )

    Write-Host "Check for empty migration..."
    $projectDir = Split-Path -Parent $dbContextProj
    # <timestamp>_<name>.cs of this name alone: *_Orders.cs is also the end of 20240101000000_Sync_Orders.cs. The newest is the one just added.
    $migrationFiles = @(Get-ChildItem -Path $projectDir -Recurse -Filter "*_$migrationName.cs" -File |
        Where-Object { $_.Name -match "^\d+_$([regex]::Escape($migrationName))\.cs$" } | Sort-Object Name -Descending)
    if ($migrationFiles.Count -eq 0)
    {
        $host.UI.WriteErrorLine("__CHECK:EF007__")
        exit 1
    }

    $migrationFilePath = $migrationFiles[0].FullName
    # An empty Up method: only whitespace between its braces.
    if ((Get-Content $migrationFilePath -Raw) -match 'protected override void Up\(MigrationBuilder migrationBuilder\)\s*{\s*}')
    {
        Write-Host "Empty migration detected. Removing migration files..."
        foreach ($path in $migrationFilePath, ($migrationFilePath -replace '\.cs$', '.Designer.cs'))
        {
            if (Test-Path $path)
            {
                Remove-Item $path -Force
                Write-Host "Removed: $path" -ForegroundColor DarkGray
            }
        }
        Write-Host "Empty migration files have been removed" -ForegroundColor Yellow
        exit 0
    }

    Write-Host "Migration created successfully: " -ForegroundColor Green -NoNewline
    Write-Host $migrationName -ForegroundColor Yellow
}
