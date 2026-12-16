$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$parentRoot = Split-Path -Parent $projectRoot
$runtime = Join-Path $parentRoot "work\nodejs\node-v24.22.1-win-x64"
$npmCommand = Join-Path $runtime "npm.cmd"
$workRoot = Join-Path $parentRoot "work"
$cachePath = Join-Path $workRoot "npm-cache"
$tempPath = Join-Path $workRoot "npm-temp"

New-Item -ItemType Directory -Path $cachePath, $tempPath -Force | Out-Null
$env:TEMP = $tempPath
$env:TMP = $tempPath
$env:npm_config_cache = $cachePath

if (Test-Path -LiteralPath $npmCommand) {
    $env:Path = "$runtime;$env:Path"
} elseif (Get-Command npm -ErrorAction SilentlyContinue) {
    $npmCommand = (Get-Command npm).Source
} else {
    throw "Node/npm was not found. Install Node.js 20.19+ and npm, then run this script again."
}

Push-Location $projectRoot
try {
    if (-not (Test-Path -LiteralPath (Join-Path $projectRoot "node_modules"))) {
        & $npmCommand install
        if ($LASTEXITCODE -ne 0) { throw "npm install failed with exit code $LASTEXITCODE" }
    }
    & $npmCommand run dev -- --host 0.0.0.0
    if ($LASTEXITCODE -ne 0) { throw "Vite stopped with exit code $LASTEXITCODE" }
} finally {
    Pop-Location
}
