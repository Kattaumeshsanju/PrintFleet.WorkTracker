<#
.SYNOPSIS
  Backs up the WorkTracker PostgreSQL database with pg_dump and keeps the last -KeepDays days.

.DESCRIPTION
  Reads the connection string from appsettings.Production.local.json, so no password is typed here.
  Schedule it daily with -Register (runs at 01:30 as SYSTEM).

.EXAMPLE
  .\backup-database.ps1
  .\backup-database.ps1 -Register
#>
[CmdletBinding()]
param(
    [string]$SettingsPath = "C:\WorkTracker\appsettings.Production.local.json",
    [string]$BackupDir = "C:\WorkTrackerBackups",
    [int]$KeepDays = 14,
    [switch]$Register
)

$ErrorActionPreference = "Stop"

if ($Register) {
    $script = Join-Path "C:\WorkTracker" "backup-database.ps1"
    Copy-Item -Force $PSCommandPath $script
    $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$script`" -SettingsPath `"$SettingsPath`" -BackupDir `"$BackupDir`" -KeepDays $KeepDays"
    $trigger = New-ScheduledTaskTrigger -Daily -At 1:30am
    Register-ScheduledTask -TaskName "WorkTracker database backup" -Action $action -Trigger $trigger -User "SYSTEM" -RunLevel Highest -Force | Out-Null
    Write-Host "Daily backup scheduled at 01:30 into $BackupDir (keeps $KeepDays days)."
    return
}

if (-not (Test-Path $SettingsPath)) { throw "Settings file not found: $SettingsPath" }
$connection = (Get-Content $SettingsPath -Raw | ConvertFrom-Json).ConnectionStrings.DefaultConnection
$parts = @{}
foreach ($pair in $connection.Split(";", [StringSplitOptions]::RemoveEmptyEntries)) {
    $name, $value = $pair.Split("=", 2)
    $parts[$name.Trim().ToLowerInvariant()] = $value.Trim()
}

$pgDump = Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\pg_dump.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [int]($_.FullName -replace '.*PostgreSQL\\(\d+).*', '$1') } -Descending | Select-Object -First 1
if (-not $pgDump) { throw "pg_dump.exe was not found under C:\Program Files\PostgreSQL." }

New-Item -ItemType Directory -Force $BackupDir | Out-Null
$file = Join-Path $BackupDir ("worktracker-{0}.dump" -f (Get-Date -Format "yyyyMMdd-HHmmss"))

$port = if ($parts["port"]) { $parts["port"] } else { "5432" }
$env:PGPASSWORD = $parts["password"]
try {
    & $pgDump.FullName -h $parts["host"] -p $port -U $parts["username"] -d $parts["database"] -Fc -f $file
    if ($LASTEXITCODE -ne 0) { throw "pg_dump failed with exit code $LASTEXITCODE" }
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

Get-ChildItem $BackupDir -Filter "worktracker-*.dump" | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeepDays) } | Remove-Item -Force
Write-Host "Backup written: $file"
