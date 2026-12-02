<#
.SYNOPSIS
  Installs or updates WorkTracker as a Windows service. Run as Administrator from the unzipped release folder.

.DESCRIPTION
  First run:  copies the app to -InstallDir, creates appsettings.Production.local.json from the template
              (with a new random sign-in key), and stops so you can fill in the database and mail values.
  Next runs:  backs up the database (when pg_dump is found), stops the service, replaces the app files,
              keeps appsettings.Production.local.json, starts the service, and checks /api/health.

  The service runs in Production mode, starts with Windows, and restarts itself if it stops unexpectedly.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\install.ps1
  powershell -ExecutionPolicy Bypass -File .\install.ps1 -InstallDir D:\WorkTracker -BackupDir D:\WorkTrackerBackups
#>
[CmdletBinding()]
param(
    [string]$InstallDir = "C:\WorkTracker",
    [string]$BackupDir = "C:\WorkTrackerBackups",
    [string]$ServiceName = "WorkTracker",
    [int]$Port = 5080
)

$ErrorActionPreference = "Stop"
$source = Join-Path $PSScriptRoot "app"
$exe = Join-Path $InstallDir "PrintFleet.WorkTracker.Api.exe"
$settings = Join-Path $InstallDir "appsettings.Production.local.json"

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw "Run this script in PowerShell opened as Administrator." }
if (-not (Test-Path (Join-Path $source "PrintFleet.WorkTracker.Api.exe"))) { throw "Run install.ps1 from the unzipped release folder (it must contain the 'app' folder)." }

$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
$firstInstall = -not (Test-Path $settings)

if ($service) {
    if (Test-Path (Join-Path $PSScriptRoot "backup-database.ps1")) {
        Step "Backing up the database before the update"
        try {
            & (Join-Path $PSScriptRoot "backup-database.ps1") -SettingsPath $settings -BackupDir $BackupDir
        } catch {
            Write-Warning "Backup failed: $($_.Exception.Message)"
            $answer = Read-Host "Continue the update without a backup? Type YES to continue"
            if ($answer -ne "YES") { throw "Update stopped. Nothing was changed." }
        }
    }

    Step "Stopping the $ServiceName service"
    if ($service.Status -ne "Stopped") { Stop-Service -Name $ServiceName -Force; $service.WaitForStatus("Stopped", "00:01:00") }
}

Step "Copying the app to $InstallDir"
New-Item -ItemType Directory -Force $InstallDir | Out-Null
# Remove old app files but keep local settings and anything under logs.
Get-ChildItem $InstallDir -Force | Where-Object { $_.Name -notlike "appsettings.*.local.json" -and $_.Name -ne "logs" } | Remove-Item -Recurse -Force
Copy-Item -Recurse -Force (Join-Path $source "*") $InstallDir

if ($firstInstall) {
    Step "Creating appsettings.Production.local.json"
    $bytes = New-Object byte[] 36
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $key = [Convert]::ToBase64String($bytes)
    $template = Get-Content (Join-Path $PSScriptRoot "appsettings.Production.local.example.json") -Raw
    $template = $template.Replace("REPLACE_WITH_48_RANDOM_CHARACTERS", $key).Replace("127.0.0.1:5080", "127.0.0.1:$Port")
    [IO.File]::WriteAllText($settings, $template)

    # Only Administrators and the service account can read the secrets file.
    icacls $settings /inheritance:r /grant:r "Administrators:F" "SYSTEM:F" | Out-Null
}

if (-not $service) {
    Step "Registering the $ServiceName Windows service"
    New-Service -Name $ServiceName -BinaryPathName "`"$exe`"" -DisplayName "WorkTracker" -Description "WorkTracker engineering work ledger (web app and API)." -StartupType Automatic | Out-Null
    # Restart after 10 seconds if it stops unexpectedly; reset the failure count after a day.
    sc.exe failure $ServiceName reset= 86400 actions= restart/10000/restart/10000/restart/60000 | Out-Null
    # Production mode for this service only.
    $key = "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName"
    New-ItemProperty -Path $key -Name Environment -PropertyType MultiString -Value @("ASPNETCORE_ENVIRONMENT=Production") -Force | Out-Null
}

$parsed = Get-Content $settings -Raw | ConvertFrom-Json
if (-not $parsed.Email.Enabled) { $parsed.PSObject.Properties.Remove("Email") }  # mailbox values are not needed when email is off
$pending = ($parsed | ConvertTo-Json -Depth 10) -match "REPLACE_"
if ($pending) {
    Write-Host ""
    Write-Warning "appsettings.Production.local.json still has REPLACE_ values."
    Write-Host "Open $settings in Notepad (as Administrator), fill in the database password, domain and mailbox,"
    Write-Host "then run this script again to start WorkTracker. The sign-in key is already generated."
    return
}

Step "Starting the $ServiceName service"
Start-Service -Name $ServiceName

Step "Checking http://127.0.0.1:$Port/api/health"
$ok = $false
for ($i = 0; $i -lt 30 -and -not $ok; $i++) {
    Start-Sleep -Seconds 2
    try {
        $response = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/api/health" -TimeoutSec 5
        $ok = $response.status -eq "ok"
    } catch { }
}

if ($ok) {
    Write-Host "`nWorkTracker is running." -ForegroundColor Green
    Write-Host "Local check: http://127.0.0.1:$Port"
    Write-Host "Version: $(Get-Content (Join-Path $PSScriptRoot 'VERSION.txt') -ErrorAction SilentlyContinue | Select-Object -First 1)"
} else {
    Write-Warning "WorkTracker did not answer in 60 seconds."
    Write-Host "Look in Event Viewer > Windows Logs > Application, source 'WorkTracker', for the reason."
    exit 1
}
