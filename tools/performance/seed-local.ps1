param(
    [switch]$ApplyLocalSyntheticData
)

$ErrorActionPreference = 'Stop'

if (-not $ApplyLocalSyntheticData) {
    Write-Error 'Refusing to run without -ApplyLocalSyntheticData.'
    exit 2
}

$dockerCommand = Get-Command docker -ErrorAction SilentlyContinue
if ($dockerCommand) {
    $dockerExe = $dockerCommand.Source
} else {
    $dockerCandidates = @(
        (Join-Path $env:ProgramFiles 'Docker\Docker\resources\bin\docker.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Docker\Docker\resources\bin\docker.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\DockerDesktop\resources\bin\docker.exe')
    )
    $dockerExe = $dockerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $dockerExe) {
    Write-Error 'Docker CLI is not installed or could not be found. Install Docker Desktop, start it, then rerun this command.'
    exit 3
}

$container = 'educore-postgres'
$image = & $dockerExe inspect --format '{{.Config.Image}}' $container 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Error "Could not inspect '$container'. Start Docker Desktop and the backend's local PostgreSQL container, then retry."
    exit 3
}
if ($image.Trim() -ne 'postgres:17-alpine') {
    Write-Error "Refusing to seed: expected local container '$container' running postgres:17-alpine."
    exit 3
}

$dbCheck = & $dockerExe exec $container psql -U postgres -d educore -Atc `
    "select current_database() || ':' || coalesce(inet_server_addr()::text,'local-socket') || ':' || current_user" 2>$null
if ($LASTEXITCODE -ne 0 -or $dbCheck.Trim() -ne 'educore:local-socket:postgres') {
    Write-Error "Refusing to seed an unexpected target. Expected educore:local-socket:postgres; got '$($dbCheck.Trim())'."
    exit 4
}

Write-Host 'This adds 50,000 synthetic students and related records to the disposable local Docker database.'
Write-Host 'The SQL refuses a second run. It does not call external providers or touch the separate edu_core database.'
$confirmation = Read-Host 'Type SEED LOCAL EDUCORE to continue'
if ($confirmation -cne 'SEED LOCAL EDUCORE') {
    Write-Host 'Cancelled.'
    exit 5
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$sqlPath = Join-Path $repoRoot 'tools\performance\seed-local.sql'
$sql = Get-Content -LiteralPath $sqlPath -Raw -Encoding UTF8
$sql | & $dockerExe exec -i $container psql -v ON_ERROR_STOP=1 -U postgres -d educore
if ($LASTEXITCODE -ne 0) {
    Write-Error "Synthetic data seed failed with psql exit code $LASTEXITCODE. The SQL runs in a transaction."
    exit $LASTEXITCODE
}
