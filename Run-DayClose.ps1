#Requires -Version 5.1
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$py = $null
foreach ($c in @(
    "$PSScriptRoot\.venv\Scripts\python.exe",
    "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe",
    "$env:LOCALAPPDATA\Programs\Python\Python311\python.exe"
  )) {
  if (Test-Path $c) { $py = $c; break }
}
if (-not $py) {
  $pyCmd = Get-Command python -ErrorAction SilentlyContinue
  if ($pyCmd -and $pyCmd.Source -notmatch 'WindowsApps') { $py = $pyCmd.Source }
}
if (-not $py) {
  Write-Error "Python 3.10+ não encontrado. Instale de python.org ou: winget install Python.Python.3.12"
}
if (-not (Test-Path ".venv\Scripts\python.exe")) {
  & $py -m venv .venv
  .\.venv\Scripts\pip install -r requirements.txt
}
$py = ".\.venv\Scripts\python.exe"

$env:PYTHONPATH = $PSScriptRoot
Write-Host "DayClose → http://127.0.0.1:8765"
& $py -m app.main