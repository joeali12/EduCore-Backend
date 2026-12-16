param(
  [switch]$RestoreDb
)

$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RootDir

Write-Host "==> [1/4] Checking for conflicting containers from other folders (volumes are preserved)..."
foreach ($cname in @("educore-postgres", "educore-s3mock", "educore-api", "educore-worker", "educore-web")) {
  docker container inspect $cname *> $null
  if ($LASTEXITCODE -eq 0) {
    $ownerDir = (docker inspect -f '{{ index .Config.Labels "com.docker.compose.project.working_dir" }}' $cname 2>$null).Trim()
    if ($ownerDir -and $ownerDir -ne $RootDir) {
      Write-Host "    Removing container '$cname' from another compose folder ($ownerDir)..."
      docker rm -f $cname | Out-Null
    }
  }
}

Write-Host "==> Starting PostgreSQL & S3 storage..."
docker compose up -d postgres s3mock createbucket

Write-Host "==> Waiting for educore-postgres healthcheck..."
for ($i = 0; $i -lt 30; $i++) {
  docker exec educore-postgres pg_isready -U postgres -d educore *> $null
  if ($LASTEXITCODE -eq 0) { break }
  Start-Sleep -Seconds 1
}

$hasTables = (docker exec educore-postgres psql -U postgres -d educore -tAc "SELECT to_regclass('identity.users') IS NOT NULL;" 2>$null).Trim()

if ($hasTables -ne "t" -or $RestoreDb) {
  if ($hasTables -ne "t") {
    Write-Host "==> [2/4] Fresh database detected: running EF Core migrations..."
    docker compose --profile setup run --rm migrate
  }

  $snapshotPath = Join-Path $RootDir "db/demo-snapshot.sql"
  if (Test-Path $snapshotPath) {
    Write-Host "==> Restoring exact demo database snapshot (db/demo-snapshot.sql)..."
    Get-Content $snapshotPath -Raw | docker exec -i educore-postgres psql -U postgres -d educore -v ON_ERROR_STOP=1 | Out-Null
  }

  Write-Host "==> Applying PostgreSQL roles & RLS policies..."
  Get-Content (Join-Path $RootDir "db/roles.sql") -Raw | docker exec -i educore-postgres psql -U educore_migrator -d educore -v ON_ERROR_STOP=1 | Out-Null
  Get-Content (Join-Path $RootDir "db/rls.sql") -Raw | docker exec -i educore-postgres psql -U educore_migrator -d educore -v ON_ERROR_STOP=1 | Out-Null
} else {
  Write-Host "==> [2/4] Existing database detected (pass -RestoreDb to reset to demo snapshot)."
}

Write-Host "==> [3/4] Building & starting API, Worker, and Web containers..."
docker compose up --build -d api worker web

Write-Host "==> [4/4] Checking Volt IQ local AI engine..."
if (Get-Command ollama -ErrorAction SilentlyContinue) {
  try {
    Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/tags" -TimeoutSec 2 *> $null
  } catch {
    Write-Host "==> Starting Ollama service..."
    Start-Process -FilePath "ollama" -ArgumentList "serve" -WindowStyle Hidden
    Start-Sleep -Seconds 3
  }
  $models = ollama list 2>$null
  if ($models -notmatch "gemma3:4b") {
    Write-Host "==> Pulling gemma3:4b model for Volt IQ..."
    ollama pull gemma3:4b
  }
} else {
  Write-Warning "Ollama not found. Install Ollama (https://ollama.com) and run 'ollama pull gemma3:4b' for Volt IQ."
}

$aiDir = Join-Path $RootDir "educore-ai-service"
$venvPy = Join-Path $aiDir ".venv\Scripts\python.exe"
if (-not (Test-Path $venvPy)) {
  if (Get-Command python -ErrorAction SilentlyContinue) {
    Write-Host "==> Creating Python virtualenv in educore-ai-service\.venv..."
    python -m venv (Join-Path $aiDir ".venv")
    & $venvPy -m pip install --upgrade pip | Out-Null
    & $venvPy -m pip install -e $aiDir
  }
}

if (Test-Path $venvPy) {
  Write-Host "==> Starting Volt IQ S2S server in new window (port 8000)..."
  $env:INTERNAL_API_KEY = "educore_ai_local_only"
  $env:AI_PROVIDER = "ollama"
  $env:OLLAMA_BASE_URL = "http://127.0.0.1:11434"
  $env:OLLAMA_CHAT_MODEL = "gemma3:4b"
  $env:OLLAMA_KEEP_ALIVE = "60m"
  Start-Process -FilePath $venvPy -ArgumentList "-m uvicorn educore.main:app --host 0.0.0.0 --port 8000" -WorkingDirectory $aiDir
}

Write-Host ""
Write-Host "=========================================================="
Write-Host " EduCore | VOLTIQ Demo is ready!"
Write-Host " Web UI : http://localhost:5173"
Write-Host " API    : http://localhost:8082"
Write-Host " VoltIQ : http://localhost:8000"
Write-Host "=========================================================="
