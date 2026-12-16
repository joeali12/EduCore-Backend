param(
  [switch]$RestoreDb,
  [string]$TargetDir = (Join-Path (Get-Location) "EduCore-Backend")
)

$ErrorActionPreference = "Stop"
$RepoUrl = "https://github.com/joeali12/EduCore-Backend.git"
$RepoBranch = "version-1"

function Refresh-SessionPath {
  $machine = [Environment]::GetEnvironmentVariable("Path", "Machine")
  $user = [Environment]::GetEnvironmentVariable("Path", "User")
  $env:Path = "$machine;$user"
}

function Ensure-WingetPackage {
  param([string]$CommandName, [string]$PackageId, [string]$DisplayName)
  if (-not (Get-Command $CommandName -ErrorAction SilentlyContinue)) {
    Write-Host "==> Installing $DisplayName ($PackageId)..."
    winget install --id $PackageId -e --accept-package-agreements --accept-source-agreements --silent
    Refresh-SessionPath
  }
}

Write-Host "=========================================================="
Write-Host " EduCore | VOLTIQ — Windows All-in-One Installer"
Write-Host "=========================================================="

if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
  Write-Warning "winget is not available. Ensure Git, Docker Desktop, Python 3.12, and Ollama are installed manually."
} else {
  Write-Host "==> [1/4] Checking & installing prerequisites..."
  Ensure-WingetPackage -CommandName "git" -PackageId "Git.Git" -DisplayName "Git"
  Ensure-WingetPackage -CommandName "docker" -PackageId "Docker.DockerDesktop" -DisplayName "Docker Desktop"
  Ensure-WingetPackage -CommandName "python" -PackageId "Python.Python.3.12" -DisplayName "Python 3.12"
  Ensure-WingetPackage -CommandName "ollama" -PackageId "Ollama.Ollama" -DisplayName "Ollama"
}

Write-Host "==> [2/4] Ensuring Docker Desktop is running..."
docker info *> $null
if ($LASTEXITCODE -ne 0) {
  $ddExe = Join-Path $Env:ProgramFiles "Docker\Docker\Docker Desktop.exe"
  if (Test-Path $ddExe) {
    Start-Process -FilePath $ddExe
  }
  Write-Host "    Waiting for Docker daemon (up to 90s)..."
  $ready = $false
  for ($i = 0; $i -lt 45; $i++) {
    Start-Sleep -Seconds 2
    docker info *> $null
    if ($LASTEXITCODE -eq 0) { $ready = $true; break }
  }
  if (-not $ready) {
    throw "Docker daemon did not become ready. Open Docker Desktop once, finish setup, and re-run."
  }
}

if (Get-Command ollama -ErrorAction SilentlyContinue) {
  try {
    Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/tags" -TimeoutSec 2 *> $null
  } catch {
    Write-Host "==> Starting Ollama service..."
    Start-Process -FilePath "ollama" -ArgumentList "serve" -WindowStyle Hidden
    Start-Sleep -Seconds 3
  }
}

Write-Host "==> [3/4] Fetching EduCore-Backend ($RepoBranch)..."
if (Test-Path (Join-Path $TargetDir ".git")) {
  git -C $TargetDir fetch origin $RepoBranch
  git -C $TargetDir checkout $RepoBranch
  git -C $TargetDir pull --ff-only origin $RepoBranch
} else {
  git clone -b $RepoBranch $RepoUrl $TargetDir
}

Write-Host "==> [4/4] Launching full EduCore | VOLTIQ stack..."
Set-Location $TargetDir
if ($RestoreDb) {
  & ".\start-demo.ps1" -RestoreDb
} else {
  & ".\start-demo.ps1"
}
