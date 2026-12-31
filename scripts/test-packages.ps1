# Unzips the three release packages, creates the database and checks that the API and the worker start.
# Usage: scripts/test-packages.ps1 <folder with the zips>
# It uses the default LocalDB database unless ConnectionStrings__TavernBoard is set.
param([Parameter(Mandatory)][string]$Packages)

$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) "tavern-board-packages-$(New-Guid)"
foreach ($part in 'api', 'worker', 'database') {
    Expand-Archive (Join-Path $Packages "tavern-board-$part.zip") (Join-Path $work $part)
    if (-not (Test-Path "$work/$part/licenses/README.txt")) { throw "$part has no licenses" }
}

Push-Location "$work/database"
& ./migrate.exe
Pop-Location
if ($LASTEXITCODE) { throw 'The database tool failed' }

$programs = @()
try {
    foreach ($program in @('api', 'Api'), @('worker', 'Worker')) {
        $folder = Join-Path $work $program[0]
        $programs += Start-Process "$folder/TavernBoard.$($program[1]).exe" -WorkingDirectory $folder -PassThru -WindowStyle Hidden `
            -RedirectStandardOutput "$folder/out.log" -RedirectStandardError "$folder/error.log"
    }

    $started = $false
    foreach ($attempt in 1..60) {
        Start-Sleep 1
        if ($programs.HasExited -contains $true) { break }
        if ((Get-Content "$work/worker/out.log" -Raw) -notmatch 'all the dispatchers started') { continue }
        try { Invoke-RestMethod http://localhost:5000/api/health | Out-Null } catch { continue }
        $started = $true
        break
    }
    if (-not $started) { throw 'The API or the worker did not start' }

    # Reads a table, so it fails if the database is missing.
    Invoke-RestMethod http://localhost:5000/api/upcoming-games | Out-Null
    if ((Invoke-WebRequest http://localhost:5000/).Content -notmatch '<title>Tavern Board</title>') { throw 'No dashboard' }
    Write-Host 'The API, dashboard and worker start.'
}
catch {
    Get-Content "$work/*/out.log", "$work/*/error.log"
    throw
}
finally {
    $programs | Where-Object { -not $_.HasExited } | Stop-Process
}
