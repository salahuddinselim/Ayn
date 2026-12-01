<div align="center">
  <img src="docs/screenshots/ayn-logo.png" alt="Ayn logo" width="72" height="72" />
  <h1>Ayn (العين)</h1>
  <p><strong>A minimalist, local-first Windows 11 desktop notch utility and AI workspace by SabrWare.</strong></p>

  <p>
    <a href="releases/Ayn-Setup-v2.1.1.msi">
      <img src="https://img.shields.io/badge/Download_for_Windows-Ayn_v2.1.1_(.msi)-000000?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Ayn MSI" />
    </a>
    <a href="https://github.com/salahuddinselim/Ayn/releases/latest">
      <img src="https://img.shields.io/badge/GitHub-Latest_Release-222222?style=for-the-badge&logo=github&logoColor=white" alt="GitHub Releases" />
    </a>
  </p>

  <p>
    <img src="https://img.shields.io/badge/.NET-8.0_WPF-111111?style=flat-square" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Platform-Windows_10_%2F_11_(x64)-111111?style=flat-square" alt="Windows 10 and 11, x64" />
    <img src="https://img.shields.io/badge/Privacy-Local_DPAPI_%26_On--Device_AI-111111?style=flat-square" alt="Local privacy" />
  </p>
</div>

---

## Download and install

* **Installer (recommended):** [**Download `Ayn-Setup-v2.1.1.msi`**](https://github.com/salahuddinselim/Ayn/releases/download/v2.1.1/Ayn-Setup-v2.1.1.msi) (Windows 10 or 11, 64-bit)
* **All releases and changelogs:** [GitHub Releases](https://github.com/salahuddinselim/Ayn/releases)

1. Download `Ayn-Setup-v2.1.1.msi` from the link above.
2. Double-click the file. Ayn installs for your Windows user into `%LOCALAPPDATA%\SabrWare\Ayn` (no administrator rights needed), with a Start Menu entry and an optional desktop shortcut.
3. The first launch opens the setup wizard. You can finish it, or press **Skip** and configure everything later in **Settings**.

> The installer is about 150 MB and is distributed as a GitHub Release asset (the repository itself does not store the binary). If the download link above does not work, get it from the [Releases page](https://github.com/salahuddinselim/Ayn/releases).

---

## Features

* **Notch HUD and Edge Light:** sits at the top centre of the screen with frosted acrylic glass, dark and light themes, and an Edge Light that pulses with status.
* **Now Playing controls:** shows the current track, artist and source app from Windows media sessions. Previous, play/pause and next go to the active session, and fall back to the hardware media keys when a session doesn't accept the command.
* **Clock, Weather and Salat times:** a digital clock with world clocks, a focus and break timer, hourly and 5-day forecasts with an offline cache, and prayer times with a next-prayer countdown.
* **Screen time:** tracks PC on-time from boot to shutdown each day and over the week, leaving out sleep periods.
* **Gmail and Google Calendar without OAuth:** connects with a Google App Password (IMAP) and a private `.ics` calendar link, both encrypted on the PC with Windows DPAPI.
* **Local AI and voice:** runs a local model sized to your GPU and RAM, with a notch microphone button and an `Alt + V` push-to-talk shortcut.
* **AI coding telemetry:** tracks token use and reset windows for Claude Code, Codex and OpenCode, with opt-in `Allow` / `Deny` prompts in the notch.
* **QR and Wi-Fi share, To-Do list:** makes QR codes for text or saved Wi-Fi networks, and keeps a To-Do list that clears completed items after 7 days.

Everything is stored on your PC. Nothing is uploaded, and there is no account to sign in to.

---

## Repository layout

```text
Ayn/
├── README.md                    Project overview and download link
├── Ayn.sln                      Solution: builds and tests from this folder
├── releases/
│   └── Ayn-Setup-v2.1.1.msi     Release installer
├── src/
│   ├── Ayn/                     WPF application (UI, services, tools)
│   ├── Ayn.Agent/               Local agent: tool calling, memory, voice
│   ├── Ayn.Routine/             Break, water and prayer routine logic
│   ├── Ayn.Tests/               Unit tests for the application
│   └── Ayn.Installer/           WiX installer source (Product.wxs, generate-files.ps1)
├── tests/                       Agent and routine test projects
├── AynSetup/                    Installer payload and Install.cmd helper
├── docs/
│   ├── screenshots/             Images used in this README
│   ├── QA_AUDIT_REPORT.md       QA audit results and evidence index
│   └── qa-evidence/             Raw QA logs and captures
└── assets/                      Brand assets
```

---

## Build and test

Run these from the repository root (PowerShell, with the .NET 8 SDK):

```powershell
dotnet build Ayn.sln -c Release
dotnet test  Ayn.sln -c Release
```

To rebuild the installer:

```powershell
dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64 --self-contained true -o C:\Users\User\AynBuild\app
robocopy C:\Users\User\AynBuild\app AynSetup\app /MIR
powershell -ExecutionPolicy Bypass -File src\Ayn.Installer\generate-files.ps1
wix build src\Ayn.Installer\Product.wxs src\Ayn.Installer\Files.wxs -arch x64 -o releases\Ayn-Setup-v2.1.1.msi
```

Copy the rebuilt file to `releases/` only after it passes the tests and a clean reinstall.

---

## Quality

Version 2.1.1 was checked end to end on 2026-12-01: unit tests, a clean MSI reinstall with binary hash checks, a 60-second startup run, and the built-in onboarding and settings QA suites. The full results and the remaining open items are in [docs/QA_AUDIT_REPORT.md](docs/QA_AUDIT_REPORT.md).

---

## License

Ayn is published by SabrWare. See [LICENSE](LICENSE).
