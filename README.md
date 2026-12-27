# Failed Login Security Monitor

[![CI](https://github.com/DeniMiljevic/SecurityMonitor/actions/workflows/ci.yml/badge.svg)](https://github.com/DeniMiljevic/SecurityMonitor/actions/workflows/ci.yml)

A background service for **Windows and Linux** that detects failed login attempts on your own PC, tries to take a webcam photo, saves the evidence locally and sends a notification to your phone via Telegram.

On Windows it runs as a **Windows Service** from the moment the PC starts, keeps an index of incidents in a local **SQLite** database and offers a read-only **local API** with a browser **dashboard** (PC Guardian).

On a dual-boot PC it can also act as a **login gate**: the PC always starts Linux, and a successful login by a configured user restarts the PC into Windows.

Built with C# / .NET 10 as a learning project, using only documented operating system mechanisms: the Windows Security event log, Windows Services, named pipes and file permissions (ACLs), Linux PAM entries in the systemd journal, systemd, UEFI boot variables, the Windows `MediaCapture` camera API and the Telegram Bot API.

## What it does

When someone types a wrong password or PIN on the lock or login screen:

```
[20:59:24 INF] Relevant failed login detected: Pin, user (Unknown)
[20:59:24 WRN] Failed login threshold reached (1/1)
[20:59:24 INF] Attempting webcam capture
[20:59:25 INF] Photo captured (257 KB) from USB 2.0 Camera
[20:59:25 INF] Webcam capture succeeded
[20:59:25 INF] Evidence saved to C:\ProgramData\SecurityMonitor\Evidence\2026-11-24\20-59-23
[20:59:26 INF] Telegram notification sent
```

This is a wrong PIN on the lock screen of a real PC with a USB webcam. On Windows the monitoring service detects the attempt and a small agent in the signed-in user's session takes the photo for it. Before anyone has signed in there is no photo, only the evidence and the notification (see [Limitations](#limitations)).

A notification arrives on your phone, and each incident gets its own folder:

```
Evidence/
    2026-11-24/
        20-59-23/
            event.json
            photo.jpg      (only when a camera captured a photo)
```

`event.json` has common fields and a platform-specific block:

```json
{
  "timestamp": "2026-11-24T20:59:23.0427738+01:00",
  "authenticationMethod": "Pin",
  "userName": null,
  "sourceNetworkAddress": "127.0.0.1",
  "computerName": "TEST-PC",
  "attemptsInWindow": 1,
  "captureSucceeded": true,
  "captureFailureReason": null,
  "photoFile": "photo.jpg",
  "windows": {
    "eventId": 4625,
    "logonType": 2,
    "domain": null,
    "failureStatus": "0xC000006D",
    "failureSubStatus": "0xC0000380",
    "workstationName": null,
    "lockedSessionUser": "your-windows-user"
  }
}
```

Windows does not write the user name for a wrong PIN, so `userName` is `null`. `lockedSessionUser` is worked out by the service, not written by Windows: the user signed in in the locked session on the screen when the attempt was read, which is whose account the PIN was for. It is empty when no session on the screen is locked (for example at the sign-in screen after a restart) and for an attempt read only after the service started again. The sub-status `0xC0000380` is how a wrong PIN is told apart from a wrong password. On Linux the block is `"linux"` with `service` (for example `cinnamon-screensaver`) and `terminal`.

## How it works

```mermaid
flowchart LR
    A[Wrong password / PIN] --> B[Windows: Security event 4625<br/>Linux: PAM entry in journald]
    B --> C[FailedLoginWatcher]
    C --> D[Classifier<br/>physical attempt?]
    D --> E[FailedLoginPolicy<br/>capture now?]
    E --> F[WebcamCapture<br/>one JPEG]
    F --> G[FileEvidenceStorage<br/>event.json + photo.jpg]
    G --> H[TelegramNotifier]
```

1. **Detection.**
   - Windows: reads **Event ID 4625** ("An account failed to log on") entries in the Security log, starting after the last one it read. Its record number is kept in `monitor-state.json`, so the entries written while the service was not running are read when it starts again. If the Security log was cleared in the meantime, the whole log is read, with a warning.
   - Linux: follows the system journal (`journalctl --follow`, auth facility) and reads `pam_unix(...:auth): authentication failure` entries. If `journalctl` stops, it is started again after 5 s and goes on after the last entry it read (the journal cursor), so the entries written in between are read too, only later. The cursor is kept in `monitor-state.json` as well, so a restarted service goes on after the last entry it read. Successful logins are read from the start of the service only, so an old login never restarts the PC into Windows.
2. **Classification.** Only attempts made at the keyboard count:
   - Windows: Logon Type **2** (Interactive), **7** (Unlock) or **11** (CachedInteractive) from a local address. The Sub Status tells a wrong **PIN** (`0xC0000380`) from a wrong **password** (`0xC000006A`).
   - Linux: the login screen (`lightdm`) and the lock screen (`cinnamon-screensaver`) with no remote host.

   Network logons, services, scheduled tasks, Remote Desktop, `sudo` and `ssh` are ignored.
3. **Policy.** Configurable threshold, time window and cooldown decide when to capture. The default reacts to every relevant attempt.
4. **Capture.** One photo from the webcam: `MediaCapture` on Windows (taken by the agent in the user's session, because the service cannot reach the camera), `ffmpeg` (Video4Linux) on Linux. The camera is on only for that moment. Camera problems (no camera, camera busy, access denied, no response) are recorded as a failed capture and never crash the app. A failed login that happened while the service was not running gets no photo, because a photo taken when the service is back would show whoever is at the PC then; the incident says so.
5. **Evidence.** Saved as JSON, plus the photo when there is one. On Windows each incident also gets one row in a local SQLite database, which points to its evidence folder. The files are saved first, so a database problem never loses evidence: at the next start the service adds a row for every evidence folder that has none. Diagnostic logs are kept separately.
6. **Notification.** A Telegram message, with the photo when there is one. It names the user from the log entry and, on Windows, the user of the locked session, when they are known. A throttle prevents spam but never drops evidence.

The monitor also watches itself:

- **When a failed login cannot be processed** (the event log reports an error, or an entry cannot be read), a Telegram warning says so, with the error. A watcher that has stopped working fails on every attempt, so the warning comes at most once an hour. The status of the monitoring service shows the problem, with the time it started and the error, until a failed login is read again.
- **When the service was not running** while the PC was on (it crashed, was stopped or updated), it sends a Telegram message with that time when it starts again. It writes down every minute, and when it stops, that it is running; a gap that began before the PC started means the PC was off and is not reported.
- **A self-check** reads a built-in, made-up failed login with the same code as the real ones, at startup and every 10 minutes, so a reader that has stopped working is noticed without waiting for someone to type a wrong password. A check that passes clears the problem. When the check fails after it has passed, the reader broke while the program ran, so the program sends a Telegram warning and exits with an error, and the service manager starts it again. When it fails from the start, a restart would not help, so the program keeps running, shows the problem and warns once an hour.
- **When an update removes the .NET runtime** the program is running on, it would fail on the next attempt, because it can no longer load parts of .NET that it had not needed yet. Every minute the monitoring service, the API, the Linux service and the agent check that their runtime folder still exists. When it is gone, they write a critical log entry and exit with an error, and Windows (service recovery), systemd (`Restart=on-failure`) or Task Scheduler (the repetition) starts them again on the new runtime.

## Windows: service, agent, database and local API

```
                                        Session 0 (services)
 dashboard / curl          ┌───────────────────────────────┐        ┌────────────────────────────────────┐
 (your account) ──HTTP──▶  │ SecurityMonitorApi            │──pipe─▶│ SecurityMonitor                    │
 127.0.0.1:5788 + token    │ NT SERVICE\SecurityMonitorApi │        │ LocalSystem                        │
                           │ no access to data             │        │ Security log, evidence, SQLite     │
                           └───────────────────────────────┘        └────────────────────────────────────┘
                                                                                      ▲
                                                                     SecurityMonitor.Agent pipe
                                                                     "take a photo" ◀─▶ JPEG
                                                                     "what happened?" ◀─▶ summary
                                        User session (signed in)                      │
                                                                    ┌────────────────────────────────────┐
                                                                    │ SecurityMonitor.Agent.Windows      │
                                                                    │ your account, standard rights      │
                                                                    │ webcam, notifications, no window   │
                                                                    └────────────────────────────────────┘
```

- **`SecurityMonitor`** is the monitoring service. It runs as LocalSystem because only administrators can read the Security log, and it starts with Windows, so it also sees wrong PINs on the sign-in screen before anyone has signed in. Started without administrator rights (for example from Visual Studio that is not run as administrator), it stops at once with one message instead of starting half of its parts.
- **`SecurityMonitorApi`** is a separate, read-only HTTP API for the dashboard. It runs under its own virtual account `NT SERVICE\SecurityMonitorApi`, which has no administrator rights and cannot open the database, the evidence or `secrets.json`. If the API ever had a bug, the attacker would get that weak account, not SYSTEM.
- The API asks the monitoring service over the named pipe `\\.\pipe\SecurityMonitor.Monitor` (JSON-RPC with [StreamJsonRpc](https://github.com/microsoft/vs-streamjsonrpc)). The pipe's ACL lets only the API account connect, not even administrators. The monitoring service creates the pipe with `FirstPipeInstance`, so it refuses to share the name with a program that created it first.
- When the monitoring service cannot be reached, the API answers `503` for the incidents and `"monitor": null` in the status. It writes one warning to the Event Log when the service becomes unreachable and one message when it can be reached again; the failures in between are logged only at the Debug level, so a dashboard that asks every 10 seconds does not fill the Event Log.
- The API listens only on `127.0.0.1:5788` and checks three things on every request: the `Host` header must be `localhost` or `127.0.0.1` (blocks DNS rebinding from web pages), a `Bearer` token must match (constant-time comparison), and if the token file is missing every request is rejected.
- The monitoring service creates the token (32 random bytes) at `C:\ProgramData\SecurityMonitor\Api\api-token` and sets its permissions on every start: SYSTEM and Administrators full control, the API account and the users in `Api.DashboardUsers` read only. A new token: delete the file and restart both services.

The agent exists because a Windows Service runs in Session 0, which has no access to the camera:

- **`SecurityMonitor.Agent.Windows`** is a small program without a window. Task Scheduler starts it when a user signs in, with that user's normal rights. It takes the photos and shows a Windows notification about incidents after you come back (see below). It does not read the Security log and does not write evidence.
- The monitoring service creates the pipe `\\.\pipe\SecurityMonitor.Agent` (again with `FirstPipeInstance`). Its ACL lets only the users in `Agent.Users` connect. The agent connects and stays connected, so the service can ask it for a photo at any moment, also while the PC is locked. If the service restarts, the agent connects again within 5 seconds.
- When a photo is needed, the service asks only the agent in the session that is on the screen (the console session). Windows reports which session a pipe client comes from, so an agent cannot pretend to be another session.
- The service does not trust the answer: it waits at most 15 seconds and accepts only a JPEG (it must start with `FF D8`) of at most 5 MB. Otherwise the incident is saved with the reason, for example `No agent is running in session 1` or `The agent did not answer in time`.
- Both pipes limit the size of a message the monitoring service accepts: 64 KB from the API and about 7 MB from an agent (a 5 MB photo travels as base64). The limit is checked in the headers, before the message is read, so a program that pretends to be the agent cannot fill the service's memory: the service ends that connection instead.
- The agent's log is in `%LocalAppData%\SecurityMonitor\Agent\Logs\agent-<yyyyMMdd>.log` (kept for 14 days).

After you unlock the PC or sign in, the agent tells you what happened while you were away:

```
Failed sign-in attempts while you were away
2 incidents, the last at 19:15 (Pin). 1 photo saved.
```

- The agent asks over the same pipe, and the monitoring service answers with a summary only: the number of incidents and photos, and the time and method of the last one. No user names, photos or paths, because every account in `Agent.Users` may ask.
- It reports incidents, so attempts below the threshold are not counted.
- It asks from the last time it told you. That time moves on only after the service has answered, so when the service cannot be reached (for example during an update), the next unlock reports everything since then.
- The time is kept in `%LocalAppData%\SecurityMonitor\Agent\agent-state.json` (one timestamp, nothing else), so a restarted agent neither repeats nor skips an incident. On its very first start the agent begins from that moment.
- The agent also asks as soon as it connects. After a restart of the PC that is when you sign in, so wrong PINs typed on the sign-in screen are reported right away, not only after the next Win+L.
- Windows shows notifications of a program that is not installed as a package only if its AppUserModelId is registered (installation step 6). Without it nothing appears and there is no error.

| Endpoint | Returns |
|---|---|
| `GET /api/status` | API version and start time, and the monitoring service's version, start time, incident count and `problem` (`null` while failed logins can be read, otherwise the time it started and the error); `"monitor": null` when it cannot be reached |
| `GET /api/incidents?take=50` | The newest incidents first, `take` between 1 and 200 (400 otherwise, 503 when the monitoring service cannot be reached). Times are in UTC |

```powershell
$token = Get-Content C:\ProgramData\SecurityMonitor\Api\api-token
curl.exe -s http://127.0.0.1:5788/api/incidents?take=5 -H "Authorization: Bearer $token"
```

## Dashboard (PC Guardian)

A dashboard for the local API, in `ui/pc-guardian` (React, TypeScript, Vite, Tailwind CSS, TanStack Query). It shows whether the monitoring service is running and can read failed logins (a yellow warning with the time and the error when it cannot), how many incidents there are and the newest incidents in your local time (when the log entry names no user, the user of the locked session, marked as such), and it refreshes every 10 seconds and when you come back to the window. It runs two ways: as a **desktop app** built with [Tauri](https://tauri.app) (a small WebView window plus a native tray icon), or in a browser from the Vite development server. Both show the same dashboard and reach the API the same way, without ever exposing the token to the page.

### Desktop app

The desktop app (`ui/pc-guardian/src-tauri`, Rust) wraps the dashboard in a window and adds a tray icon whose dot shows the monitoring status at a glance.

```
window ──invoke("get_status")──▶ Rust (adds the token) ──▶ SecurityMonitorApi ──pipe──▶ SecurityMonitor
 (no token)                                                127.0.0.1:5788
tray dot ──every 10 s──▶ green while monitoring runs, yellow when failed logins cannot be read,
                         red when the API or the service cannot be reached
```

- **The window never sees the token.** The page calls Rust commands (`get_status`, `get_incidents`) instead of reaching the API itself; the Rust side reads the token file and adds the `Authorization` header. A [content security policy](https://developer.mozilla.org/docs/Web/HTTP/CSP) also limits the page to its own scripts and styles and the Tauri bridge.
- **Tray icon:** a left click (or *Open PC Guardian*) shows the window; closing the window hides it to the tray; only *Quit* exits. The dot turns red within 10 seconds when the API or the monitoring service stops, yellow when the service runs but cannot read failed logins (the tooltip says why), and green again when it is fixed.
- **Start with Windows:** the tray menu has a *Start with Windows* toggle. When it is on, Windows starts the app at login through a registry *Run* entry (which you can also see and turn off under Task Manager → Startup). It then starts hidden in the tray, so only the status dot appears, not a window. It is turned on the first time the app runs and stays off once you turn it off.

Building needs the [Rust toolchain](https://rustup.rs) (`stable-x86_64-pc-windows-msvc`) and the Visual Studio **Desktop development with C++** workload (the MSVC linker and the Windows SDK). WebView2 is part of Windows 10 and 11. Both services must be running and your Windows user must be in `Api.DashboardUsers`, so the app can read the token.

```powershell
cd ui\pc-guardian
npm ci
npm run tauri dev      # run the desktop app with live reload
npm run tauri build    # build the app and an installer into src-tauri\target\release\bundle
```

`npm run tauri build` writes an installer (`PC Guardian_<version>_x64-setup.exe` and an `.msi`) to `src-tauri\target\release\bundle`. Run it to install the app with a Start Menu entry and an uninstaller under *Add or remove programs*. The desktop app is only the dashboard; the monitoring service and agent are installed separately (see [Installation: Windows](#installation-windows)).

### Browser

The dashboard also runs in a browser from the Vite development server, which plays the part the Rust side plays in the desktop app.

```
browser ──/api/status──▶ Vite dev server (your account) ──+ token──▶ SecurityMonitorApi ──pipe──▶ SecurityMonitor
localhost:5173            reads the token file                       127.0.0.1:5788
```

The browser never sees the API token. The dev server reads the token file and adds the `Authorization` header when it forwards `/api/*` requests to the API, so no script on the page can read it, and the API needs no CORS. The dev server listens only on this PC.

Requirements: [Node.js](https://nodejs.org) 26 LTS, both services running, and your Windows user in `Api.DashboardUsers`, so the dev server can read the token. In Windows PowerShell, npm's scripts need `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned` once.

```powershell
cd ui\pc-guardian
npm ci
npm run dev
```

Then open http://localhost:5173. `PC_GUARDIAN_TOKEN_FILE` points the dev server and the desktop app to another token file.

| Script | What it does |
|---|---|
| `npm run tauri dev` | Desktop app with live reload |
| `npm run tauri build` | Desktop app and installer into `src-tauri/target/release/bundle/` |
| `npm run dev` | Browser development server with the API proxy, reloads on save |
| `npm test` | Vitest tests (jsdom, Testing Library) with a fake API |
| `npm run lint` | ESLint |
| `npm run format` / `npm run format:check` | Prettier: format the code / check that it is formatted |
| `npm run build` | Type check and production build into `dist/` |

## Dual-boot login gate (Linux)

```
Power on → GRUB → Linux login screen (monitor already running as a systemd service)
   ├── wrong password (any user)                 → evidence + Telegram
   ├── configured user (e.g. "your-linux-user")  → efibootmgr --bootnext <Windows> → reboot → Windows (once)
   └── any other user (e.g. "admin")             → stays in Linux
Windows shuts down or restarts                   → BootNext is used up → Linux again
```

- A successful login is read from the journal: `pam_unix(lightdm:session): session opened for user ...`. Greeter, `systemd-user`, `sudo` and `cron` sessions and system accounts (uid < 1000) are ignored. Unlocking the lock screen does not open a session, so it never switches.
- The switch uses the UEFI **BootNext** variable, so Windows is started directly by the firmware (not chained through GRUB).
- **Fail-safe:** if anything goes wrong (no Windows entry, `efibootmgr` fails, the reboot fails, the service stops during the delay), the pending switch is cleared and the PC stays in Linux.
- **DryRun** mode logs what would happen without touching the firmware.
- **Startup check:** when the service starts it checks that Linux is first in the UEFI boot order and that the Windows entry exists, and sends a Telegram warning if not (retried while the network comes up).
- **Windows-side check:** Windows updates can put Windows Boot Manager first in the UEFI boot order, and then Linux never starts to notice. With `DualBoot.Enabled` on Windows too, the Windows app reads the `BootOrder` and `Boot####` UEFI variables at startup (read-only, through the documented `GetFirmwareEnvironmentVariableEx` API) and sends a Telegram warning if Windows is the first active entry, with the `bcdedit` command to fix it. It never changes the boot order itself.
- Off by default. Nothing is registered and no second journal reader runs unless `DualBoot.Enabled` is `true`.

Status: verified end to end in a VirtualBox VM (Linux Mint 22.3 + Windows 11, UEFI). Not yet deployed on real hardware.

## Limitations

These are platform limits or known gaps, not hidden bugs:

- **Windows: a photo only while someone is signed in.** The photo comes from the agent, which runs in a user's session. On the lock screen of a signed-in user it works (verified with a USB webcam). Before the first sign-in after a restart, and after signing out, there is no agent, so there is no photo: the service still detects the attempt, saves the evidence and sends the Telegram message, and records `No agent is running in session N`. Windows does not allow a supported way around this session isolation, and the app does not try one.
- **Windows: if the agent crashes**, Task Scheduler starts it again within about a minute. An attempt in that gap has no photo.
- **A failed login read just before the service stops can be lost.** The service remembers its place as soon as it reads an entry, while the photo, the evidence and the message take a few more seconds. **The first start ever** begins from that moment, so older failed logins are not reported; on Linux the place is saved with the first auth entry read after that.
- **After a .NET runtime update** the programs notice within a minute that their runtime is gone and start again (see [How it works](#how-it-works)). An attempt in that minute may not be processed; the Telegram warning then says so.
- **The self-check reads, it does not watch.** It checks that the code that reads failed logins works, not that the Security log or the journal still delivers them. A passing self-check also clears a problem that the Security log or the journal reported, so such a problem shows in the status for at most 10 minutes; the Telegram warning about it still goes out.
- **Windows: the notification after unlocking** needs the registry step from the installation. If the monitoring service restarts while the PC is locked, the agent connects again and the notification arrives while the PC is locked; it waits in the notification centre (Win+N). *Do not disturb* hides it like any other notification.
- **Windows: wrong PINs have no user name** in the event log. **Biometric failures** usually do not create event 4625.
- **Windows: camera privacy settings apply** to the agent, like to any other app.
- **Linux: webcam capture** is implemented with `ffmpeg` and unit tested, but has not yet been verified with a real webcam.
- **Linux: other desktops.** Service names are those of Linux Mint Cinnamon (`lightdm`, `cinnamon-screensaver`). Another display manager or screen locker needs its name added.
- **The login gate is not a hard security boundary on its own.** Choosing Windows in the GRUB menu or the firmware boot menu, or booting from USB, skips Linux. Close these with a GRUB password (see [Hardening the boot](#hardening-the-boot-grub-password)), a firmware (BIOS) admin password, a disabled boot menu / USB boot, and BitLocker for the Windows data. Someone who can open the case can always reset the firmware.
- Evidence, the database and secrets are not encrypted at rest. Access is limited to administrators (Windows) and root (Linux), but anyone with those rights, or with the disk in another computer, can read them. BitLocker or LUKS covers the second case.

## Architecture

```
src/
  Core/
    SecurityMonitor.Core                    Models, interfaces, classifiers, policies, monitors.
                                            No OS-specific code, fully unit tested.
    SecurityMonitor.Contracts               What may be asked over the named pipes: Monitor/ (the API
                                            asks the monitoring service) and Agent/ (the monitoring
                                            service asks the agent for a photo, the agent
                                            asks for a summary of incidents). No dependencies.
  Hosts/
    SecurityMonitor.Host.Windows            Windows Service (Generic Host, Serilog, boot order check,
                                            API token, named pipe servers, agent registry).
    SecurityMonitor.Agent.Windows           Agent in the user's session: connects to the monitoring
                                            service, takes a photo when asked and shows a
                                            notification about incidents after unlocking.
    SecurityMonitor.Host.Linux              Linux systemd service (Generic Host, Serilog, dual boot).
    SecurityMonitor.Api                     Read-only local API (ASP.NET Core minimal APIs), its own
                                            Windows Service, named pipe client.
  Infrastructure/
    SecurityMonitor.Infrastructure.Common   Shared DI and workers (failed logins, runtime watchdog,
                                            self-check), processing health, file evidence storage,
                                            Telegram notifier, UEFI boot entry decoding and
                                            boot order check.
    SecurityMonitor.Infrastructure.Data     SQLite incident index (EF Core, migrations and missing rows applied at start),
                                            incident queries.
    SecurityMonitor.Infrastructure.Windows  Event log watcher, MediaCapture webcam, UEFI variable
                                            reader (P/Invoke), file and pipe permissions (ACLs),
                                            Windows accounts and sessions.
    SecurityMonitor.Infrastructure.Linux    Journal follower and parser, EFI BootNext switcher.
tests/
  SecurityMonitor.Tests                   xUnit tests with fake camera, ffmpeg, storage, notifier,
                                          boot switcher, command runner, UEFI variables and an
                                          in-memory SQLite database. Also run on Linux.
  SecurityMonitor.Tests.Windows           Windows host composition (every DI registration can be
                                          created), both named pipes end to end, the agent
                                          registry and asking an agent for a photo.
  SecurityMonitor.Tests.Api               The real API in memory (WebApplicationFactory) with a
                                          fake monitoring service.
  SecurityMonitor.Tests.Agent.Windows     The agent's DI registrations, its notification logic
                                          with a fake service, clock and notifier, and its
                                          state file.
deploy/linux/
  securitymonitor.service                 systemd unit.
  update.sh                               Pull, test, publish and restart the service.
deploy/windows/
  update.ps1                              Pull, test, publish and restart the chosen programs.
ui/pc-guardian/                           Dashboard: React, TypeScript, Vite, Tailwind CSS,
                                          TanStack Query; Vitest tests next to the components.
.github/workflows/
  ci.yml                                  GitHub Actions: build and test on Linux and Windows,
                                          check and test the dashboard.
```

The folders follow the direction of the dependencies: `Hosts` use `Infrastructure`, and both use `Core`, which uses nothing else in the solution. The API knows `Contracts` and, only for its runtime watchdog, `Infrastructure.Common`; the dashboard knows only the API. The decision logic is tested without real failed logins, a webcam, the event log, the journal, firmware or a network connection. For example, the boot switcher tests check that DryRun never calls `efibootmgr --bootnext` and that a failed reboot clears BootNext again.

`SecurityMonitor.Linux.slnf` is a solution filter with only the projects that build on Linux.

`Directory.Build.props` holds the settings every project shares (nullable reference types and implicit usings), and `Directory.Packages.props` holds the one version of each NuGet package (Central Package Management): the project files name their packages without a version, so two projects cannot end up with different versions of the same package. To update a package, change its version there.

The build warns about functions that are too complex to read and test in one go: above a cyclomatic complexity of 10 for C# (rule CA1502, enabled in `.editorconfig`, threshold in `CodeMetricsConfig.txt`) and the dashboard (ESLint `complexity`), and above a cognitive complexity of 10 for the desktop app (clippy `cognitive_complexity`, threshold in `clippy.toml`; CI turns this warning into an error). Every function is below these limits; a new one that is not gets a warning, and the usual fix is to move a part of it into a helper.

## Configuration

`appsettings.json` (next to the program) holds the defaults that are the same for everyone:

```json
"SecurityMonitor": {
  "FailedAttemptsBeforeCapture": 1,
  "AttemptWindowMinutes": 5,
  "CaptureCooldownMinutes": 0,
  "EvidenceDirectory": "/var/lib/securitymonitor/evidence",
  "StateFile": "/var/lib/securitymonitor/monitor-state.json"
},
"Telegram": {
  "Enabled": true,
  "NotificationCooldownMinutes": 0
},
"LinuxWebcam": {
  "Device": "/dev/video0",
  "WarmupSeconds": 1,
  "TimeoutSeconds": 10
},
"DualBoot": {
  "Enabled": false,
  "DryRun": true,
  "SwitchToWindowsUsers": [],
  "WindowsBootEntry": "Windows Boot Manager",
  "RebootDelaySeconds": 5
}
```

| Setting | Meaning |
|---|---|
| `FailedAttemptsBeforeCapture` | Relevant failed attempts needed to trigger a capture |
| `AttemptWindowMinutes` | How long an attempt counts toward the threshold |
| `CaptureCooldownMinutes` | Minimum time between two captures, `0` = every time |
| `EvidenceDirectory` | Where incidents are saved (environment variables are expanded) |
| `StateFile` | Where the service keeps its place in the Security log or the journal and the last time it was running |
| `Telegram.Enabled` | Phone notifications on or off |
| `Telegram.NotificationCooldownMinutes` | Minimum time between two messages, `0` = every time |
| `LinuxWebcam.Device` | Linux only: camera device, usually `/dev/video0` |
| `LinuxWebcam.WarmupSeconds` | Wait before the photo, so the camera can adjust to the light |
| `LinuxWebcam.TimeoutSeconds` | Give up if the camera does not answer in time |
| `DualBoot.Enabled` | Linux: turn the login gate on. Windows: check at startup that Windows has not put itself first in the UEFI boot order (needs administrator rights) |
| `DualBoot.DryRun` | Only log what would happen, never change the boot order |
| `DualBoot.SwitchToWindowsUsers` | Linux users whose login restarts the PC into Windows |
| `DualBoot.WindowsBootEntry` | Name of the Windows UEFI entry, as shown by `efibootmgr` |
| `DualBoot.RebootDelaySeconds` | Pause between setting BootNext and rebooting |

Windows only, in the monitoring service's `appsettings.json`:

```json
"Api": {
  "TokenFile": "%ProgramData%\\SecurityMonitor\\Api\\api-token",
  "ServiceAccount": "NT SERVICE\\SecurityMonitorApi",
  "DashboardUsers": []
},
"Agent": {
  "Users": []
},
"ConnectionStrings": {
  "SecurityMonitor": "Data Source=%ProgramData%\\SecurityMonitor\\securitymonitor.db"
}
```

| Setting | Meaning |
|---|---|
| `Api.TokenFile` | Where the monitoring service creates the API token (the API reads the same path from its own `appsettings.json`) |
| `Api.ServiceAccount` | The account that may read the token and connect to the named pipe |
| `Api.DashboardUsers` | Windows users who may read the token, for example to use a dashboard. Empty in the repository; set it in `secrets.json` |
| `Agent.Users` | Windows users whose agent may connect to the monitoring service. Empty in the repository, so no agent can connect until you set it in `secrets.json` |
| `ConnectionStrings.SecurityMonitor` | The SQLite incident database |

The API (`C:\Program Files\SecurityMonitorApi\appsettings.json`) listens on `http://127.0.0.1:5788` (`Kestrel`) and accepts only the hosts in `AllowedHosts` (`localhost;127.0.0.1`).

**Personal settings and secrets are never kept in the repository.**

| | Windows | Linux |
|---|---|---|
| Secrets (bot token, chat id) | `C:\ProgramData\SecurityMonitor\secrets.json` (administrators only, edit with Notepad run as administrator) | `/etc/securitymonitor/secrets.json` (root, `chmod 600`) |
| Personal settings | n/a | `/etc/securitymonitor/settings.json` (root) |

```json
{ "Telegram": { "BotToken": "your-bot-token", "ChatId": "your-telegram-chat-id" } }
```

The Windows `secrets.json` also holds the machine's own settings, for example the boot order check on a dual-boot PC, the users who may use the dashboard and the users whose agent may take photos:

```json
{
  "Telegram": { "BotToken": "your-bot-token", "ChatId": "your-telegram-chat-id" },
  "DualBoot": { "Enabled": true },
  "Api": { "DashboardUsers": [ "your-windows-user" ] },
  "Agent": { "Users": [ "your-windows-user" ] }
}
```

Example Linux `settings.json`:

```json
{ "DualBoot": { "Enabled": true, "DryRun": false, "SwitchToWindowsUsers": ["your-linux-user"] } }
```

## Installation: Windows

Requirements: Windows 10 (2004) or 11, .NET 10 runtime, administrator rights, optionally a Telegram account.

1. **Check that failed logons are audited.** Lock the PC, type a wrong PIN, unlock, open Event Viewer → Windows Logs → Security and filter for Event ID **4625**. If nothing appears, enable *Audit Logon → Failure* in Local Security Policy.
2. **Telegram (optional).** Create a bot with **@BotFather** (`/newbot`), send it a message, get your chat id from **@userinfobot**, and put both in `secrets.json`.
3. **Publish the three programs.** In Visual Studio (as administrator), Publish → Folder, Release, framework-dependent, win-x64:
   - `SecurityMonitor.Host.Windows` → `C:\Program Files\SecurityMonitor`
   - `SecurityMonitor.Api` → `C:\Program Files\SecurityMonitorApi`
   - `SecurityMonitor.Agent.Windows` → `C:\Program Files\SecurityMonitorAgent`

   Each goes into its own folder, because each has its own `appsettings.json`. Only administrators can change files in `C:\Program Files`, so a normal user cannot replace the agent.
4. **Create the services** in PowerShell run as administrator. `--%` passes the rest of the line to `sc.exe` unchanged; without it PowerShell 5.1 breaks the quotes around the path. The space after each `=` is required, and the quoted path prevents the *unquoted service path* weakness.
   ```powershell
   sc.exe --% create SecurityMonitor binPath= "\"C:\Program Files\SecurityMonitor\SecurityMonitor.Host.Windows.exe\"" start= auto DisplayName= "SecurityMonitor"

   New-EventLog -LogName Application -Source SecurityMonitor.Api
   sc.exe --% create SecurityMonitorApi binPath= "\"C:\Program Files\SecurityMonitorApi\SecurityMonitor.Api.exe\"" obj= "NT SERVICE\SecurityMonitorApi" start= auto depend= SecurityMonitor DisplayName= "SecurityMonitor API"

   sc.exe failure SecurityMonitor reset= 86400 actions= restart/5000/restart/5000/restart/60000
   sc.exe failureflag SecurityMonitor 1
   sc.exe failure SecurityMonitorApi reset= 86400 actions= restart/5000/restart/5000/restart/60000
   sc.exe failureflag SecurityMonitorApi 1

   sc.exe start SecurityMonitor
   sc.exe start SecurityMonitorApi
   sc.exe qc SecurityMonitorApi
   sc.exe qfailure SecurityMonitor
   ```
   `qc` should show the path in quotes, `SERVICE_START_NAME : NT SERVICE\SecurityMonitorApi` and `DEPENDENCIES : SecurityMonitor`. The monitoring service runs as LocalSystem. The API waits for it (`depend=`), because it reads the token once when it starts. The API's warnings and errors go to Event Viewer → Windows Logs → Application, source `SecurityMonitor.Api`.

   The `failure` lines are the service recovery: when a service stops because of an error, Windows starts it again after 5 seconds, a second time after 5 seconds and from then on after a minute; the count starts again after a day (`reset=` in seconds). `failureflag 1` also counts a service that exits with an error code, not only one that crashes. Stopping a service yourself (`Stop-Service`) is not a failure, so it stays stopped. `qfailure` should show the three `RESTART` actions.
5. **Dashboard users (optional).** Add `"Api": { "DashboardUsers": [ "your-windows-user" ] }` to `secrets.json` (the name `whoami` shows) and restart `SecurityMonitor`. That user can then read the token without administrator rights.
6. **Agent (for the photo).** Add `"Agent": { "Users": [ "your-windows-user" ] }` to `secrets.json` and restart `SecurityMonitor`. Then create the sign-in task in PowerShell run as administrator:
   ```powershell
   $action = New-ScheduledTaskAction -Execute "C:\Program Files\SecurityMonitorAgent\SecurityMonitor.Agent.Windows.exe"
   $trigger = New-ScheduledTaskTrigger -AtLogOn
   $principal = New-ScheduledTaskPrincipal -GroupId "S-1-5-32-545" -RunLevel Limited
   $settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
   Register-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent" -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description "Takes a webcam photo for the SecurityMonitor service after a failed sign-in."

   $task = Get-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent"
   $task.Triggers[0].Repetition = (New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 1)).Repetition
   Set-ScheduledTask -InputObject $task

   New-Item -Path "HKLM:\SOFTWARE\Classes\AppUserModelId\SecurityMonitor.Agent" -Force | Out-Null
   New-ItemProperty -Path "HKLM:\SOFTWARE\Classes\AppUserModelId\SecurityMonitor.Agent" -Name DisplayName -Value "Security Monitor" -PropertyType ExpandString -Force | Out-Null

   Start-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent"
   ```
   - `S-1-5-32-545` is the built-in *Users* group, so the task starts for whoever signs in, in their own session. `Limited` means without administrator rights. Who may actually connect is decided by `Agent.Users`, not by the task.
   - `ExecutionTimeLimit 0` turns off the default 3-day limit, after which Task Scheduler would stop the agent. `IgnoreNew` prevents a second copy.
   - The repetition (every minute) is what brings the agent back if it crashes or is killed: *restart on failure* only covers a failed start. Because of `IgnoreNew`, a repetition while the agent is running does nothing.
   - The two registry lines register the agent's AppUserModelId `SecurityMonitor.Agent`. The agent is not a packaged app, and this is how Windows knows in whose name it shows the notification. Without them the notification silently does not appear.
7. **Dual boot (optional).** Add `"DualBoot": { "Enabled": true }` to `secrets.json`. The log then shows `Boot configuration OK` at startup, or a warning if Windows is first in the UEFI boot order.
8. **Check.** Read the log from PowerShell run as administrator (see the note below):
   ```powershell
   Get-Content C:\ProgramData\SecurityMonitor\Logs\diagnostics-<yyyyMMdd>.log -Tail 20
   ```
   If the folder also has `diagnostics-<yyyyMMdd>_001.log`, read that one: when the service starts while the log is still open (for example right after a restart), it continues in a new file for the rest of the day.

   It should contain `Watching the Security log`, `API token is ready`, `Monitor pipe SecurityMonitor.Monitor is open for NT SERVICE\SecurityMonitorApi`, `Agent pipe SecurityMonitor.Agent is open for ...`, `Agent connected from session N` and `Incident database is up to date`. Then lock the PC (Win+L), type a wrong PIN, and the Telegram message arrives with the photo. The agent's own log (normal PowerShell) should show `Connected to the monitoring service` and `Watching for session unlocks`, and after you unlock, a notification about the wrong PIN appears:
   ```powershell
   Get-Content "$env:LOCALAPPDATA\SecurityMonitor\Agent\Logs\agent-<yyyyMMdd>.log" -Tail 20
   ```

**Updating:** run the update script in PowerShell as administrator, from the repository root, on `main` with nothing uncommitted:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\windows\update.ps1
```

It pulls the latest code, runs the tests and publishes into a temporary folder while everything is still running. Only if that all succeeds it stops the programs, copies the new files and starts them again, so the monitoring is off for a few seconds. After stopping a program it waits until its process has really exited, because a closing process still holds its files. If copying fails, the programs are started again anyway. Every run also sets the service recovery from step 4, so an older installation gets it with the next update. At the end it checks that all three programs run and shows the last lines of the newest log.

Updating from a version without notifications: run the two registry lines from step 6 once.

All three programs are updated by default, because a change in `SecurityMonitor.Contracts` needs both sides of a pipe. To update only some, name them:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\windows\update.ps1 -Only Host
```

`-Only Host` still restarts the API, because it depends on the monitoring service. The agent keeps running and connects again by itself. `-ExecutionPolicy Bypass` allows only this one run of the script and changes no setting.

<details>
<summary>Updating by hand</summary>

Stop the API first, because Windows does not stop a service that another running service depends on (error 1051). Disable the agent's task while publishing, otherwise the repetition starts the agent again within a minute and its files are in use. While the agent is still running, `Disable-ScheduledTask` shows the task as `Running`; it is disabled all the same.

```powershell
Stop-Service SecurityMonitorApi
Stop-Service SecurityMonitor
Disable-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent"
Stop-Process -Name SecurityMonitor.Agent.Windows
# publish the projects again
Enable-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent"
Start-Service SecurityMonitor
Start-Service SecurityMonitorApi
Start-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent"
```

When only the service is updated, the agent can keep running: it connects again by itself.

</details>

**Reading the data folder:** do not open `C:\ProgramData\SecurityMonitor` in Explorer. Explorer runs without administrator rights, and its *Continue* button permanently gives your account full access to the folder. The service takes that away again at the next start, but until then any program you run could read the evidence. Use PowerShell run as administrator instead.

**Removing:**

```powershell
Unregister-ScheduledTask -TaskPath "\SecurityMonitor\" -TaskName "SecurityMonitor Agent" -Confirm:$false
Stop-Process -Name SecurityMonitor.Agent.Windows
Remove-Item -Path "HKLM:\SOFTWARE\Classes\AppUserModelId\SecurityMonitor.Agent" -Recurse
sc.exe stop SecurityMonitorApi
sc.exe stop SecurityMonitor
sc.exe delete SecurityMonitorApi
sc.exe delete SecurityMonitor
```

Then delete the three folders in `C:\Program Files` and, if you no longer need the evidence, `C:\ProgramData\SecurityMonitor`. The agent's log and state file are in each user's `%LocalAppData%\SecurityMonitor\Agent`. Both services are normal, visible services in `services.msc`, and the agent is a normal task in Task Scheduler under `SecurityMonitor`.

**Moving from the earlier sign-in task:** earlier versions ran the whole monitor at sign-in through a task called `SecurityMonitor` in the root of Task Scheduler. Delete it, otherwise two monitors run side by side. As long as it exists, it also blocks the `\SecurityMonitor\` folder for the agent's task (`Register-ScheduledTask` fails with `0x80070003`):

```powershell
Unregister-ScheduledTask -TaskPath "\" -TaskName "SecurityMonitor" -Confirm:$false
```

## Installation: Linux

Tested on Linux Mint 22.3 Cinnamon. Requirements: .NET 10 SDK (`sudo apt install dotnet-sdk-10.0`), `ffmpeg` for the webcam (`sudo apt install ffmpeg`), root rights, `efibootmgr` for the login gate.

```bash
git clone https://github.com/DeniMiljevic/SecurityMonitor.git
cd SecurityMonitor
dotnet test SecurityMonitor.Linux.slnf

# secrets (only root can read them)
sudo mkdir -p /etc/securitymonitor
sudo nano /etc/securitymonitor/secrets.json
sudo chmod 600 /etc/securitymonitor/secrets.json

# publish and install
dotnet publish src/Hosts/SecurityMonitor.Host.Linux -c Release -o ./publish
sudo mkdir -p /opt/securitymonitor /var/lib/securitymonitor /var/log/securitymonitor
sudo cp -r ./publish/. /opt/securitymonitor/

# systemd service (starts before the login screen)
sudo cp deploy/linux/securitymonitor.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now securitymonitor
journalctl -u securitymonitor -f
```

**Updating:** run the update script. It pulls the latest code, runs the tests, publishes, and restarts the service only if the tests pass. It stops the service before copying, because overwriting the files of a running .NET program can crash it.

```bash
./deploy/linux/update.sh
```

When updating from a version before `UMask=0077`, make the existing evidence and logs root-only once: `sudo chmod -R go-rwx /var/lib/securitymonitor /var/log/securitymonitor`.

**Logs:** the service sends each message to the journal with its real priority, so warnings and errors are highlighted and can be filtered:

```bash
journalctl -u securitymonitor -f                                  # follow everything
journalctl -u securitymonitor -p warning --since "7 days ago"     # only problems
```

**Login gate:** create `/etc/securitymonitor/settings.json` (above), start with `"DryRun": true`, log out and back in as the configured user and check the log for `DryRun: would set BootNext to ...`. Make sure GRUB stays first in the UEFI boot order (`efibootmgr` → `BootOrder`) and keep a second Linux user that does not switch, for maintenance.

The service is a normal, visible systemd unit: `systemctl status securitymonitor`, `sudo systemctl disable --now securitymonitor` removes it from startup.

## Hardening the boot: GRUB password

Without a GRUB password, anyone at the keyboard can open the GRUB menu (Esc while it is hidden) and:

- pick **Windows Boot Manager** and skip Linux and the login gate,
- press **e** on the Linux entry and boot with `init=/bin/bash`, which gives a root shell without any password,
- press **c** for the GRUB console, or start **recovery mode**.

The setup below keeps the normal Linux start password-free and locks everything else behind a GRUB superuser. The GRUB user has nothing to do with the Linux users. Verified in the VM.

```
Linux Mint (default)      → starts without a password (--unrestricted), but e / c need the GRUB password
Advanced options/recovery → GRUB password
Windows Boot Manager      → GRUB password (the owner's fallback way into Windows)
UEFI Firmware Settings    → GRUB password
```

The login gate itself is not affected: `BootNext` starts Windows directly from the firmware and never goes through GRUB.

1. **Back up** (to your home folder, not to `/etc/grub.d/`, because `update-grub` runs every executable file in that folder):
   ```bash
   sudo cp /etc/default/grub ~/grub.default.bak
   sudo cp /etc/grub.d/10_linux ~/10_linux.bak
   ```
2. **Create the password hash.** GRUB always uses the **US keyboard layout**, so use a long password of lowercase letters and digits only (no `z`/`y`, no special characters), otherwise it may not match what you type at boot. Keep it in a password manager and do not share the hash.
   ```bash
   grub-mkpasswd-pbkdf2
   ```
3. **Define the GRUB superuser** in `/etc/grub.d/01_password` (then `sudo chmod 700 /etc/grub.d/01_password`):
   ```sh
   #!/bin/sh
   cat <<'EOF'
   set superusers="grubadmin"
   password_pbkdf2 grubadmin grub.pbkdf2.sha512.10000.<your hash>
   EOF
   ```
4. **Let the normal Linux entry start without a password** by adding `--unrestricted` to its class line, and **make Linux the fixed default** (with `GRUB_DEFAULT=saved`, a remembered Windows entry would stop every boot at the password prompt):
   ```bash
   sudo sed -i 's/^CLASS="--class gnu-linux --class gnu --class os"$/CLASS="--class gnu-linux --class gnu --class os --unrestricted"/' /etc/grub.d/10_linux
   sudo sed -i 's/^GRUB_DEFAULT=saved$/GRUB_DEFAULT=0/' /etc/default/grub
   grep -n '^CLASS=' /etc/grub.d/10_linux
   grep -n '^GRUB_DEFAULT' /etc/default/grub
   ```
5. **Apply and check:**
   ```bash
   sudo update-grub
   sudo grep -n -E 'superusers|menuentry |submenu ' /boot/grub/grub.cfg | cut -c1-110
   ```
   Only the main Linux entry should have `--unrestricted`.
6. **Test after a restart:** the PC starts Linux without a prompt; in the menu, **e**, **c**, *Advanced options*, *UEFI Firmware Settings* and *Windows Boot Manager* ask for the GRUB user and password, a wrong one returns to the menu, and the right one works. GRUB forgets the login at the next restart.

Notes:

- `/etc/grub.d/10_linux` belongs to the GRUB package. If an update asks whether to keep the modified file, keep it, and check the `CLASS=` line again after larger updates.
- GRUB cannot protect the **firmware boot menu** (F12) or booting from USB. Lock those with a firmware (BIOS) admin password.

## Privacy and safety

- The app **never reads, stores or intercepts passwords or PINs**. Neither Windows nor PAM writes them to the logs, and the evidence format has no field for them.
- It does not replace or hook any login screen, does not modify the PAM stack and does not bypass any operating system protection.
- Photos, logs, the bot token and the chat id stay on the local disk. None of them are committed to git.
- Only administrators can read them. On Windows the app sets the permissions of `C:\ProgramData\SecurityMonitor` (and of the evidence folder, if it is elsewhere) on every start: only SYSTEM and Administrators, nothing inherited from `C:\ProgramData`, so the bot token and photos are not readable by other users. `secrets.json` and the API token get their own permissions that do not depend on the folder, so a permission added to the folder never reaches them. On Linux the systemd unit sets `UMask=0077`, so everything the service creates is readable only by root.
- The Windows agent runs with the signed-in user's normal rights, only takes a photo when the monitoring service asks, and only the users in `Agent.Users` can connect it. For the notification it gets only a summary (counts, and the time and method of the last incident). It has no window, but it is not hidden: it is a normal task in Task Scheduler and a normal process in Task Manager. Camera privacy settings apply to it like to any other app.
- The local API only reads. It cannot change settings, delete evidence or stop monitoring, it is reachable only from this PC, and it runs under an account that cannot open the data itself. Anyone who can read the API token (administrators and the users in `Api.DashboardUsers`) can list the incidents through it.
- It is meant for monitoring **your own** computer.

## Running the tests

Visual Studio: **Test → Run All Tests** (465 tests). On Linux: `dotnet test SecurityMonitor.Linux.slnf` (only the projects that build on Linux). The dashboard: `npm test` in `ui/pc-guardian` (20 tests). The desktop app: `cargo test` in `ui/pc-guardian/src-tauri` (17 tests).

They cover the Windows and Linux classifiers, the 4625 event parser and the journal and `efibootmgr` parsers (with real captured output; the Windows entries, a wrong PIN and a network logon, also go through the classifier), the UEFI boot entry and boot order decoding, the capture policy, the notification throttle, the dual-boot policy, monitor and worker, the boot switcher (DryRun, missing Windows entry, failed `--bootnext`, failed reboot), the boot order checks on both systems (including an inactive Linux entry that the firmware skips), the failed-login monitor (a camera, storage or notifier failure does not crash it, and a service that stops in the middle passes the stop on instead of turning it into an error), the hosting worker (it starts and stops the watcher and keeps running when handling a login fails; a failed login that cannot be processed sends a Telegram warning, at most one an hour, and a warning that cannot be sent does not stop it; a shutdown is not logged as an error), the monitoring service's state (kept across restarts, one value saved without losing the other, a broken file is a warning, no temporary file left), the heartbeat (a gap while the PC ran is reported, a PC that was off or a first start is not, a message that cannot be sent does not stop it, a stop writes its time), no photo for a failed login from before the start (still saved and notified), the user of the locked session (named in the incident, not read for an attempt from before the start, a session that cannot be read does not stop the incident; only a locked session with a user counts), where the Security log is read from (after the saved record, after the newest one on the first start, the whole log after it was cleared) and where the journal is read from (a saved cursor, a cursor that journalctl refuses), the runtime watchdog (it exits with an error when the runtime folder is gone and stops without exiting), the self-check (the built-in entries are read correctly on both systems; a failure from the start warns once an hour and stays, a failure after a pass warns and exits; a pass clears the problem), remembering whether failed logins can be read (the time of the first failure is kept, a read clears it) and passing it on in the status over the pipe and the API, the evidence files (a folder per local date and time, a second folder within the same second, the photo next to `event.json`, and only the known fields, so no credentials can slip in), the Telegram notifier (without the network: the photo or the message, the user and the locked session only when they are known, Telegram's answer to a rejected request, and the token never in an error or the log), the syslog priority on the Linux log entries, the console colours named in the settings, the Linux login watchers (real journal entries, an entry that cannot be read is reported, a warning when not running as root), following the journal (each line handed on, the program started again when it stops or cannot be started, stopping) and running commands (output, exit code, a missing program, cancelling), both with `dotnet` as a real program, the incident database (a database failure still keeps the evidence, times stay in UTC, the model matches the latest migration, the user of the locked session is kept, one row per evidence folder, an empty database gets its tables at startup, before any service registered earlier starts, and one that cannot be opened does not stop the service), adding evidence folders without a row at startup (both forms of `event.json`, the user of the locked session filled in for an older row, a folder that already has a row is not added again, a file that is not an incident is skipped, a database that cannot be opened does not stop the service), the DI registrations of the Windows host, the Linux host, the agent and the API's runtime watchdog (every hosted service can actually be created, so settings that a constructor refuses fail in the tests), the permissions of the data directory and the restricted files (only SYSTEM and Administrators, nothing inherited, readers can only read), which directories and files get them at startup (the data directory and the evidence once each, `secrets.json` only when it exists, a failure is a warning), the API token (created once, 32 random bytes, readable by the API account and the dashboard users, an unknown account is left out), the local API (token, foreign host, missing token file, `take` limits, monitoring service unreachable, logged once until it is back, its client over a real named pipe and its timeout when nothing answers), the answers of the monitoring service on both pipes (status, incidents, the summary for the agent), the named pipe (a real pipe end to end, its permissions, refusing a pipe name that someone else took first and not reporting it as open), the agent (connecting and connecting again, a clear message when its account is not allowed, registering and replacing agents per session, a real agent pipe end to end including disconnects, and every way asking for a photo can fail: no session on the screen, no agent, no answer in time, an error, an invalid photo; on the agent's side the photo, a camera error and a camera that claims success without a photo), the Windows camera without a camera (the photo, no camera, access denied in the privacy settings, another error, cancelling, two captures taking turns), the message size limit on both pipes (refused in the headers, before the message arrives; the largest allowed photo still gets through), the agent's notification (the summary since a given time, asked over the pipe; the time moves on only after the service answered and is kept across restarts; no connection or an error does not crash the agent; the text in local time; told after an unlock and after connecting; the toast text escaped so that < and & cannot break it), the dashboard (the API client, including an answer of the wrong shape, the status cards, the warning when failed logins cannot be read and the incident table, including times in the local time zone, the user of the locked session when the log names nobody and the user from the log first, an unreachable API and an empty list) and the desktop app (reading the token file, the API calls against a fake server, the tray dot and its colour for each status, and the flag of a launch at login).

Code coverage: in Visual Studio **Test → Analyze Code Coverage for All Tests**, or from the command line with coverlet and [ReportGenerator](https://reportgenerator.io) (install it once with `dotnet tool install -g dotnet-reportgenerator-globaltool`):

```powershell
dotnet test SecurityMonitor.slnx --collect:"XPlat Code Coverage" --results-directory .\TestResults
reportgenerator -reports:".\TestResults\**\coverage.cobertura.xml" -targetdir:".\TestResults\CoverageReport" -reporttypes:"Html;TextSummary" -assemblyfilters:"-*.Tests*" -filefilters:"-*.g.cs"
```

`TestResults\CoverageReport\index.html` shows every class and which lines the tests reach. The test projects and generated code are left out of the numbers. So is code that only talks to the operating system and cannot run in a test, such as the camera, the firmware variables, the toast, the unlock events, the Security log watcher and the `Program` files: it is marked `[ExcludeFromCodeCoverage]` with a comment that says how it is checked instead, while the logic around it is moved out and tested. `TestResults` is ignored by git.

Every push and pull request to `main` is built and tested by GitHub Actions in four jobs: Ubuntu (the Linux solution filter), Windows (the whole solution, including the Windows host, and the code coverage of the production code, which must not fall below a minimum; the coverage table is in the run's summary), the dashboard (`npm ci`, formatting, lint, build and tests) and the desktop app (rustfmt, clippy and tests). The badge at the top shows the result of the latest run.
