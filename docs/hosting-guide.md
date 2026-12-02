# Hosting WorkTracker on a company server

This guide puts WorkTracker on a Windows server so people can use it inside the office and from the internet, over HTTPS.

How it runs:

- **WorkTracker** is one Windows service. It serves both the web app and the API, and it listens only on the server itself (`127.0.0.1:5080`).
- **Caddy** sits in front of it. It answers on ports 80 and 443, gets a free HTTPS certificate from Let's Encrypt and renews it automatically.
- **PostgreSQL 17** holds the data. A scheduled task backs it up every night.

```
Internet / office ──443──▶ Caddy (HTTPS) ──▶ 127.0.0.1:5080 WorkTracker service ──▶ PostgreSQL
```

## What you need before you start

| Item | Who | Notes |
| --- | --- | --- |
| Windows Server 2019 or later (or Windows 10/11 Pro), 4 GB RAM, 20 GB free disk | IT | Always on. Neither .NET nor Node.js is needed on it. |
| A domain name, for example `worktracker.yourcompany.com` | IT | A DNS **A record** must point at the office's public IP address. |
| Ports **80 and 443** forwarded from the office router/firewall to this server | IT | Caddy needs port 80 to get the certificate, and 443 for the site. Nothing else needs to be open. |
| PostgreSQL 17 installed on the server | IT | Download from postgresql.org. Remember the `postgres` password you set. |
| A mailbox for sending reminders, for example `worktracker@yourcompany.com` | Microsoft 365 admin | **SMTP AUTH** must be turned on for that mailbox (Microsoft 365 admin center → Users → the mailbox → Mail → Manage email apps → *Authenticated SMTP*). |
| A PC with the .NET 10 SDK and Node.js, to build the release | You | The PC this repository is on already has both. |

## 1. Build the release (on your PC)

```powershell
cd C:\Users\<you>\Desktop\PrintFleet.WorkTracker
powershell -ExecutionPolicy Bypass -File deploy\build-release.ps1
```

It runs the tests, builds the web app and the API, and writes `artifacts\WorkTracker-<version>.zip`. Copy that zip to the server and unzip it, for example to `C:\Install\WorkTracker-<version>`.

## 2. Create the database (on the server, once)

Open **SQL Shell (psql)** or pgAdmin as `postgres` and run, with a long password of your own:

```sql
CREATE USER worktracker WITH PASSWORD 'choose-a-long-password';
CREATE DATABASE worktracker OWNER worktracker;
```

### Moving the current data over

The current site runs on 192.168.3.135 with a database named `worktracker`. To bring everything across, take a copy on that PC:

```powershell
$env:PGPASSWORD = '<postgres password on 192.168.3.135>'
& 'C:\Program Files\PostgreSQL\17\bin\pg_dump.exe' -h localhost -U postgres -d worktracker -Fc -f worktracker-move.dump
```

Copy `worktracker-move.dump` to the server, then restore it into the new database:

```powershell
$env:PGPASSWORD = '<postgres password on the server>'
& 'C:\Program Files\PostgreSQL\17\bin\pg_restore.exe' -h localhost -U postgres -d worktracker --no-owner --role=worktracker worktracker-move.dump
```

Everyone keeps their account, password, plans and daily work. Do this right before you switch over, and tell people not to use the old site after the copy.

If you start with an **empty** database instead, fill in the `Bootstrap` section in step 3 so the first Admin is created.

## 3. Install the service (on the server)

Open **PowerShell as Administrator** in the unzipped folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The first run copies WorkTracker to `C:\WorkTracker`, registers the `WorkTracker` service, and creates `C:\WorkTracker\appsettings.Production.local.json` with a new random sign-in key. It then stops and asks you to fill in that file.

Open it in Notepad (as Administrator) and replace every `REPLACE_` value:

| Setting | Value |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | The `worktracker` database password from step 2. |
| `Cors:Origins` | `https://worktracker.yourcompany.com` |
| `Email:Username`, `Email:FromAddress` | The reminder mailbox address. |
| `Email:Password` | That mailbox's password. Set `Email:Enabled` to `false` if you want to start without email. |
| `Email:SiteUrl` | `https://worktracker.yourcompany.com` (links in emails point here). |
| `Bootstrap` | Only for an empty database: an Admin email and a temporary password (at least 8 characters). Leave blank when you restored data. |

Do not change `Jwt:Key`. It was generated for this server. If it changes, everyone is signed out once.

This file holds secrets. Only Administrators and the service can read it. Never email it or put it in git.

Run the script again:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

It starts the service and checks `http://127.0.0.1:5080/api/health`. You should see **WorkTracker is running**. Open `http://127.0.0.1:5080` in a browser on the server to try it.

If you used `Bootstrap`, sign in with that account, change its password, then clear `AdminPassword` in the settings file.

## 4. Turn on HTTPS with Caddy (on the server, once)

1. Download Caddy for Windows (amd64) from caddyserver.com and save `caddy.exe` to `C:\Caddy`.
2. Copy `Caddyfile` from the release folder to `C:\Caddy\Caddyfile` and replace `worktracker.example.com` with your domain.
3. Allow ports 80 and 443 through Windows Firewall:

   ```powershell
   New-NetFirewallRule -DisplayName "Caddy HTTP/HTTPS" -Direction Inbound -Protocol TCP -LocalPort 80,443 -Action Allow
   ```

4. Register Caddy as a service that starts with Windows:

   ```powershell
   sc.exe create Caddy start= auto binPath= "C:\Caddy\caddy.exe run --config C:\Caddy\Caddyfile"
   sc.exe failure Caddy reset= 86400 actions= restart/10000/restart/10000/restart/60000
   Start-Service Caddy
   ```

5. Open `https://worktracker.yourcompany.com` from a phone on mobile data (not the office Wi-Fi). The padlock should show. The first visit can take a few seconds while the certificate is issued.

If the certificate does not arrive, the usual reason is that port 80 does not reach the server or the DNS record is wrong.

## 5. Nightly backups (on the server, once)

```powershell
powershell -ExecutionPolicy Bypass -File .\backup-database.ps1 -Register
```

This backs up the database every night at 01:30 into `C:\WorkTrackerBackups` and keeps 14 days. Copy that folder to another machine or a network share now and then, so a disk failure does not take the backups too.

To restore a backup:

```powershell
Stop-Service WorkTracker
$env:PGPASSWORD = '<worktracker database password>'
& 'C:\Program Files\PostgreSQL\17\bin\pg_restore.exe' -h localhost -U worktracker -d worktracker --clean --if-exists C:\WorkTrackerBackups\worktracker-<date>.dump
Start-Service WorkTracker
```

## 6. Check email

Sign in as an Admin, open **Settings → Email reminders**, and click **Send test reminder to myself**. If it fails, the message on screen says why. The two common causes:

- *Authentication unsuccessful*: SMTP AUTH is off for the mailbox, or the password is wrong.
- Nothing arrives: look in the mailbox's Sent Items and in your junk folder.

Then switch on the departments that should get the 5 PM reminder.

## 7. Sign in with Microsoft (optional)

In Microsoft Entra, open the WorkTracker app registration → **Authentication** → Single-page application, and add `https://worktracker.yourcompany.com/login` as a redirect URI. In the settings file set `MicrosoftLogin:Enabled` to `true` with the `TenantId` and `ClientId`, then restart the service (`Restart-Service WorkTracker`).

## Updating to a new version

1. Build a new release on your PC (step 1) and unzip it on the server.
2. Run `install.ps1` as Administrator from the new folder.

The script backs up the database first, stops the service, replaces the program files, keeps your settings file, starts the service, and checks it. Database changes are applied automatically when the service starts.

To go back to the previous version: run `install.ps1` from the previous release folder, and if the new version changed the database, restore the backup the update made (see step 5) before starting it.

## Security already built in

- Sign-in key is unique to this server and never stored in git. The site refuses to start with a missing, short or development key.
- After 5 wrong passwords, that email is locked for 15 minutes. Sign-in and invitation pages allow 20 requests per minute from one address.
- Deactivating someone or changing their role signs them out within 30 seconds.
- WorkTracker only listens on the server itself. Only Caddy is reachable from outside, and only over HTTPS.

## When something is wrong

| Symptom | Where to look |
| --- | --- |
| Site does not open at all | `Get-Service WorkTracker, Caddy`. Both should be *Running*. |
| WorkTracker service stops or will not start | Event Viewer → Windows Logs → Application, source **WorkTracker**. A missing or wrong setting is named there. |
| `http://127.0.0.1:5080/api/health` says `database unavailable` | PostgreSQL service is stopped, or the database password in the settings file is wrong. |
| Certificate or HTTPS errors | Event Viewer for the Caddy service, or run `C:\Caddy\caddy.exe run --config C:\Caddy\Caddyfile` in a window to see its messages. |
| "Too many wrong passwords" | Wait 15 minutes, or an Admin resets the password. |
