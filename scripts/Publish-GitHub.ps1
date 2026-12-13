#Requires -Version 5.1
# Executar depois de: gh auth login --web
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)

$gh = Get-Command gh -ErrorAction SilentlyContinue
if (-not $gh) {
  Write-Error "GitHub CLI não encontrado. winget install GitHub.cli"
}
gh auth status | Out-Null

$remotes = git remote
if ($remotes -contains "origin") {
  git push -u origin main
  gh repo view --web
  exit 0
}

gh repo create DayClose --public --source=. --remote=origin --push `
  --description "DayClose: local time tracking with Azure DevOps and SharePoint (portfolio)"
Write-Host "Repo criado e enviado."
gh repo view --web