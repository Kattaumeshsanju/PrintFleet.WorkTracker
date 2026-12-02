<#
.SYNOPSIS
  Builds a WorkTracker release folder (and zip) to copy to the server.

.DESCRIPTION
  Run on a PC that has the .NET 10 SDK and Node.js. The result does not need either on the server:
  the API is published self-contained for Windows x64, and the built web app goes into its wwwroot,
  so one Windows service serves both.

  Output: <repo>\artifacts\WorkTracker-<version>\ and WorkTracker-<version>.zip

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy\build-release.ps1
#>
[CmdletBinding()]
param(
    [string]$Version = (Get-Date -Format "yyyy.MM.dd-HHmm")
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$out = Join-Path $repo "artifacts\WorkTracker-$Version"
$zip = "$out.zip"

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Run($exe, [string[]]$arguments, $where) {
    Push-Location $where
    try {
        & $exe @arguments
        if ($LASTEXITCODE -ne 0) { throw "$exe $($arguments -join ' ') failed with exit code $LASTEXITCODE" }
    } finally { Pop-Location }
}

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null

Step "Running backend tests"
Run "dotnet" @("test", "backend/PrintFleet.WorkTracker.Api.Tests", "--nologo") $repo

Step "Building the web app"
Run "npm" @("ci", "--no-audit", "--no-fund") (Join-Path $repo "frontend")
Run "npm" @("run", "build") (Join-Path $repo "frontend")

Step "Publishing the API (self-contained, win-x64)"
Run "dotnet" @("publish", "backend/PrintFleet.WorkTracker.Api", "-c", "Release", "-r", "win-x64", "--self-contained", "true", "-o", "$out\app", "--nologo") $repo

Step "Adding the web app to wwwroot"
$wwwroot = Join-Path $out "app\wwwroot"
New-Item -ItemType Directory -Force $wwwroot | Out-Null
Copy-Item -Recurse -Force (Join-Path $repo "frontend\dist\*") $wwwroot

# Never ship a local settings file from the build PC. The server keeps its own.
Get-ChildItem "$out\app" -Filter "appsettings.*.local.json" | Remove-Item -Force

Step "Adding install scripts and the settings template"
Copy-Item (Join-Path $PSScriptRoot "install.ps1") $out
Copy-Item (Join-Path $PSScriptRoot "backup-database.ps1") $out
Copy-Item (Join-Path $PSScriptRoot "Caddyfile") $out
Copy-Item (Join-Path $PSScriptRoot "appsettings.Production.local.example.json") $out
Copy-Item (Join-Path $repo "docs\hosting-guide.md") $out
Set-Content -Path (Join-Path $out "VERSION.txt") -Value "$Version`n$(git -C $repo rev-parse --short HEAD)" -Encoding ascii

Step "Zipping"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path "$out\*" -DestinationPath $zip

Write-Host "`nRelease ready:" -ForegroundColor Green
Write-Host "  $zip"
Write-Host "Copy it to the server, unzip, and run install.ps1 as Administrator (see hosting-guide.md)."
