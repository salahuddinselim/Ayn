# Ayn clean reinstall — 2026-11-29

## 1. Pre-uninstall state
- Installed via MSI `{ABE1A55B-C283-491D-A0E2-90D89F1DAF40}`, version 2.1.1.0, folder `%LOCALAPPDATA%\SabrWare\Ayn`.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Ayn` = `"C:\Users\User\AppData\Local\SabrWare\Ayn\Ayn.dll" capsule`
  - **Root cause of the autostart defect:** the entry launches the managed `Ayn.dll`, not the executable `Ayn.exe`. Windows cannot start a DLL at logon, so autostart fails.
- No running `Ayn.exe` process, no scheduled tasks.

## 2. Backup
- User data backed up before any removal: `C:\Users\User\AynBackup-20261129-155526` (87 files, includes `%LOCALAPPDATA%\Ayn`).

## 3. Uninstall
- `msiexec /x {ABE1A55B-...} /qn` → exit code 0.
- Removed stale `Run\Ayn` and `StartupApproved\Run\Ayn`, Start Menu folder, desktop shortcut, `%LOCALAPPDATA%\AynJit`.
- Verified: install folder absent, no Run value, no Uninstall registry entry, no process.

## 4. Build and reinstall
- `dotnet test` on `tests/Ayn.Agent.Tests`: 15/15 passed. `tests/Ayn.Routine.Tests`: 9/9 passed.
- `dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64` → `C:\Users\User\AynBuild\app` (contains `Ayn.exe` and `Ayn.dll`).
- WiX 5 build → `C:\Users\User\AynBuild\Ayn-Setup.msi` (67 MB).
- `msiexec /i ... /qn` → exit code 0. Installed `Ayn.exe` version 2.1.1.0.

## 5. Launch test (simulated autostart)
- Started `Ayn.exe capsule` with working directory `C:\Windows\System32`.
- After 12 s: process alive, executable path `C:\Users\User\AppData\Local\SabrWare\Ayn\Ayn.exe`.
- `engine.log`: notch rendered 2.2 s after process start; `Startup: interactive (first idle)` logged.

## 6. Not yet verified
- The `Run` value written by the fixed `GetExecutablePath()`. Autostart is off by default, and the Settings window did not open for UI Automation, so the toggle could not be flipped from the test harness.
- Reboot-level autostart.
- Scheduled-task backup and "Verify Startup Entry" (not implemented).
- Built-in E2E runners (not re-run in this pass).
