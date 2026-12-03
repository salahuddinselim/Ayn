<div align="center">
  <img src="assets/brand/sabrware-logo.png" alt="SabrWare logo. SabrWare owns all rights to Ayn." width="150" />
  <br />
  <img src="docs/screenshots/ayn-logo.png" alt="Ayn logo" width="72" height="72" />
  <h1>Ayn (العين)</h1>
  <p><strong>A minimalist, local-first Windows 11 notch utility and AI assistant by SabrWare.</strong></p>

  <p>
    <a href="https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.0.9.msi">
      <img src="https://img.shields.io/badge/Download_for_Windows-Ayn_v1.0.9_(.msi)-000000?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Ayn MSI" />
    </a>
    <a href="https://github.com/salahuddinselim/Ayn/releases">
      <img src="https://img.shields.io/badge/GitHub-Latest_Release-222222?style=for-the-badge&logo=github&logoColor=white" alt="GitHub Releases" />
    </a>
  </p>

  <p>
    <img src="https://img.shields.io/badge/.NET-8.0_WPF-111111?style=flat-square" alt=".NET 8 WPF" />
    <img src="https://img.shields.io/badge/Platform-Windows_10_%2F_11_(x64)-111111?style=flat-square" alt="Windows 10 and 11, x64" />
    <img src="https://img.shields.io/badge/License-Non--Commercial_Only-111111?style=flat-square" alt="Non-commercial use only" />
    <img src="https://img.shields.io/badge/Version-1.0.9.0-111111?style=flat-square" alt="Version 1.0.9.0" />
  </p>
</div>

---

**Ayn** (Arabic *العين*, "the eye") is a small notch at the top centre of the Windows screen. Hover or click it to open a panel with widgets, daily routines (water, breaks, meals, Salat prayer times), mail and calendar glances, system and power readouts, and a **local AI chat and voice assistant** that runs on your PC.

There is no Ayn server, no account, no telemetry, and no cloud AI. The only outbound network features are optional: weather, model and runtime downloads (with consent), Gmail and calendar sync, and the phone-transfer feature while it is running.

---

> **License and commercial use restriction.** Ayn (العين) by SabrWare is licensed for **personal, educational and other non-commercial use only**. It **may not be used, distributed, hosted, or sold for commercial purposes**. This includes commercial use, commercial distribution, commercial SaaS or hosting, and bundling Ayn in a product or service that is sold. Any commercial use requires **prior written permission from SabrWare** (contact@modistudio.online). The full terms are in [`LICENSE`](LICENSE) and in the app's Terms and Conditions. Third-party components keep their own licences, listed below.

## Watch the video

A 23-second overview of Ayn, made with the [`/brag`](https://latent-spaces.github.io/brag/) skill. Click the poster to play it.

[![Ayn overview video](docs/media/ayn-brag.jpg)](docs/media/ayn-brag.mp4)

Video file: [`docs/media/ayn-brag.mp4`](docs/media/ayn-brag.mp4). Copyright SabrWare.

---

## Contents

- [Watch the video](#watch-the-video)
- [Architecture](#architecture)
- [Features](#features)
- [Security and privacy model](#security-and-privacy-model)
- [Install](#install)
- [Build and test](#build-and-test)
- [Rebuild the installer](#rebuild-the-installer)
- [Where Ayn stores data](#where-ayn-stores-data)
- [Command line](#command-line)
- [Repository layout](#repository-layout)
- [Known limits](#known-limits)
- [Third-party components and licences](#third-party-components-and-licences)
- [License](#license)

---

## Architecture

Ayn is a **.NET 8 WPF** app for **Windows 10 (build 19041+) and Windows 11, x64**. It installs as a **per-user MSI** and needs no administrator rights. The app is one process with several parts. Four of them run as separate programs:

```text
Ayn.exe (WPF, notch UI, widgets, settings)
 ├─ Ayn.Agent                 chat agent, tool registry, SQLite history, model install and import
 ├─ llama-server.exe          out-of-process llama.cpp, bound to 127.0.0.1 on a free port, tied to Ayn's lifetime
 ├─ espeak-ng.exe             out-of-process phonemizer for Bangla voice (GPL-3.0), short-lived per request
 ├─ Ayn.exe --drop-host       out-of-process phone-transfer helper (LAN HTTP server, QR + PIN)
 └─ Whisper.net / Kokoro      in-process speech-to-text and text-to-speech, with System.Speech as fallback
```

| Part | Location | Notes |
|---|---|---|
| Notch UI, Home, tools | `src/Ayn` (`WindowsBuddy.*`) | WPF, edge light, themes (`Vivid`, `Silver`, `PureBlack`, `Glass`, `EmberDark`) |
| Chat agent and runtime | `src/Ayn.Agent` | `InferenceRuntimeManager` starts `llama-server` with `--host 127.0.0.1`; `AynProcessWrapper` validates the start |
| Process wrapper | `src/Ayn.Agent/Processes/AynProcessWrapper.cs` | Single place for starting child programs (see below) |
| Routine logic | `src/Ayn.Routine` | Pure breaks, water, meals and prayer-alert logic, unit tested |
| Drop (phone transfer) | `src/Ayn/WindowsBuddy.Tools.Drop` | Host runs as `Ayn.exe --drop-host`; config on stdin, events on stdout as JSON lines |
| Installer | `src/Ayn.Installer` | WiX v4 source; `Files.wxs` is generated from the publish output |

**Child programs.** Every child Ayn starts goes through `AynProcessWrapper` (run-to-completion programs such as espeak-ng) or through its validation step (`PrepareStartInfo`, used for the long-running llama-server). The checks are:

- The executable must be a `.exe` that exists, lies under an allowed root folder after full path resolution, and is not a symbolic link or junction.
- Arguments are passed as separate values, never through a shell, and must not contain NUL or line breaks.
- Secret-looking environment variables (names containing `TOKEN`, `SECRET`, `PASSWORD`, `API_KEY`, `CREDENTIAL` and similar) are removed from the child's environment.
- Captured output is capped (1 MiB by default), and excess output is read and dropped.
- A run-to-completion child is killed with its process tree at its timeout.

---

## Features

- **Notch and Home:** hover or click to expand. The Home grid holds up to six widgets, and you choose which appear and where. Notifications are tappable and open the page they belong to.
- **Dock and tools:** Clipboard history, Notes, To-Do, Focus timer, Breaks, Water, Clock and Weather, Salat, Mail, Calendar, Shelf and Drop, Links, Units, Screen Time, System, Files, QR and Wi-Fi sharing, and an AI Coding launcher.
- **Now Playing:** the current track from the Windows media session (SMTC), with previous, play/pause and next. Some sources do not accept Previous or Next.
- **Breaks, water and meals:** a break timer (presets 2, 5, 10 and 15 minutes; any length from 1 to 120 minutes), a water log (default target 2500 ml, glasses of 250 ml, 60 days of history), and lunch and dinner reminders. A routine watchdog (`Ayn.Routine`) produces prioritised alerts.
- **Salat times:** computed on the device from solar position, with no web API. Six times a day, the calculation methods Karachi (Hanafi, default), Karachi (Shafiʿi), MWL, ISNA, Umm al-Qura and Egyptian, and a per-day Pending, Completed or Missed log with a streak.
- **Power and system:** a power cell that counts electricity used **only while on AC**. This is an estimate (average watts × time on AC), not a meter reading. Default 120 W. The price per kWh is set by you.
- **Weather:** Open-Meteo, with wttr.in as fallback.
- **Mail and calendar, without OAuth:** Gmail through an App Password (IMAP and SMTP), and Google Calendar through the secret iCal address. Both have offline caches.
- **Local AI chat and voice:** a bundled llama.cpp CPU runtime and GGUF models you download or import. Push-to-talk is `Alt + V`. Whisper tiny handles speech-to-text, and Kokoro handles text-to-speech on AC power, with System.Speech on battery.
- **Deterministic voice commands:** open pages, log water, start or skip a break. These work without any model.
- **Grounded agent tools:** only registered tools can be called, and the one command tool is read-only, allow-listed and needs notch approval.
- **Doc Converter:** uses an installed LibreOffice to convert between common document formats.
- **Drop:** send files from a phone on the same private network. A QR code opens a one-time link, and a 4-digit PIN is required.

---

## Security and privacy model

Each rule below is enforced in code. The test column names the test that checks it.

| Area | Rule | Where it is enforced | Test |
|---|---|---|---|
| Secrets at rest | Credentials and tokens are DPAPI-encrypted (`DataProtectionScope.CurrentUser`) in `%LOCALAPPDATA%\Ayn\vault.dat`. They are never written to settings or logs. | `CredentialVaultService`, `SecretStore`, `ProtectedFile` | `GmailConnectTests`, `ComposioVaultTests` |
| Secrets in child programs | Secret-looking environment variables are removed before any child starts. | `AynProcessWrapper.RemoveSecretEnvironment` | `ChildDoesNotInheritSecretEnvironmentVariables`, `RecognisesSecretLikeVariableNames` |
| Child program start | Only `.exe` files under an allowed root, with no links and no traversal, can start. Arguments are validated. | `AynProcessWrapper.ValidateExecutable`, `ValidateArguments` | `AynProcessWrapperTests` |
| Child output and time | Output is capped; a child past its timeout is killed with its tree. | `AynProcessWrapper.Run` | `OutputIsBoundedAndMarkedTruncated`, `TimeoutKillsTheProcess` |
| Inference server | `llama-server` listens on `127.0.0.1` only, on a free port. The client refuses any other host. | `InferenceRuntimeManager`, `LlamaCppInferenceProvider` | `InferenceServerIsOnlyEverBoundToLoopback` |
| Phone transfer (Drop) | The host accepts only private or loopback addresses. The URL carries a 128-bit random token, compared in constant time. The PIN allows five wrong tries, after which the session ends. A wrong PIN gets `403 Wrong PIN`. Uploads are capped at 4 GB. | `DropHostSession` | `DropRingQa` (live 20-transfer run) |
| Drop file names | Names are reduced to their final segment, invalid and reserved names are rejected, and existing files are never overwritten. | `DropHostSession` file naming | QA run |
| LAN sharing | The QR share binds only to the selected private LAN address, never `0.0.0.0`, with a one-time token and a 5-minute deadline. | `QrWifiTool` | manual |
| Model files | Only GGUF files are accepted (header check). Downloads come only from allow-listed hosts and must match a pinned size and SHA-256. A mismatch moves the file to quarantine. | `ModelImporter`, `ModelInstaller`, `ModelFiles` | `AiModelCatalogTests` |
| Runtime archives | Every entry must stay inside its destination folder (zip-slip protection). A failed checksum quarantines the archive. | `ZipSafety.ExtractSafely`, `RuntimePackageInstaller` | `ZipArchiveCannotWriteOutsideItsFolder` |
| Agent safety | Tools are registered and schema-checked. Clipboard content is masked for the model. Model context is sanitised. | `AynToolRegistry`, `SensitiveDataGate` | `ZeroOAuthIntegrationTests` |

**Privacy:** everything is stored on the PC. The optional network calls are the ones listed under [Features](#features). Mail and calendar polling can be turned off in the privacy settings. Diagnostics and crash files stay local, and logs remove quoted user text.

**Git hygiene:** `.gitignore` excludes build output, the installer payload, `releases/`, `vault.dat` and `AppData/`, secrets (`.env`, `*.key`, `*.pfx`, `*.snk`, `secrets.json`), dumps and backups, the bundled llama.cpp binaries (`src/Ayn/runtime/llama.cpp/*`, with licence files kept), and downloaded GPU runtime packages. No model weights are stored in the repository.

---

## Install

**Requirements:** Windows 10 (x64, build 19041+) or Windows 11 (x64). The MSI is **self-contained** and includes the .NET 8 runtime. Optional extras: LibreOffice (Doc Converter), a Gmail App Password (mail), a secret iCal address (calendar), a GGUF model (local AI), and for GPU runtimes an NVIDIA driver of at least **527.41** (CUDA 12.4) or a Vulkan-capable GPU.

- **Installer:** [`Ayn-Setup-v1.0.9.msi`](https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.0.9.msi) (GitHub Release asset, about 166 MB). Double-click it, or install silently:

  ```powershell
  msiexec /i "Ayn-Setup-v1.0.9.msi" DISABLEROLLBACK=1 /qn /norestart
  ```

- The MSI installs **for the current user** into `%LOCALAPPDATA%\SabrWare\Ayn`, with a Start Menu entry under `SabrWare\Ayn`. It uses a stable `UpgradeCode` (`8C7A1E42-6D93-4F1B-9A87-2E5C4B1D0F63`) and `MajorUpgrade`.
- First launch opens the setup wizard. You can skip it and configure everything later in Settings.
- **Uninstall** from Windows Settings → Apps, or with `msiexec /x <ProductCode> /qn`. User data in `%LOCALAPPDATA%\Ayn` is not removed.
- The CPU llama.cpp runtime ships with the app. GPU runtimes (CUDA, Vulkan) download only with your consent.

---

## Build and test

Windows, **.NET 8 SDK** (8.0.4xx), PowerShell. Run from the repository root. WPF and WinForms require Windows.

```powershell
# one time on a fresh checkout: fetch the pinned llama.cpp CPU runtime (SHA-256 verified)
powershell -ExecutionPolicy Bypass -File tools\fetch-llama-runtime.ps1

dotnet restore Ayn.sln
dotnet build   Ayn.sln -c Release
dotnet test    Ayn.sln -c Release
```

- The build needs `src\Ayn\runtime\llama.cpp` to exist. Run the fetch script first.
- The test projects are `src/Ayn.Tests`, `src/Ayn.UiTests`, `tests/Ayn.Agent.Tests` and `tests/Ayn.Routine.Tests` (xUnit).
- `Ayn.UiTests` drives the **installed** `Ayn.exe`, so install the app before running it.
- Verified for version 1.0.9.0 (Release, .NET SDK 8.0.428): **645 passed, 0 failed**. `Ayn.Routine.Tests` 10, `Ayn.Tests` 481, `Ayn.Agent.Tests` 151, `Ayn.UiTests` 3. Counts change as tests are added.
- The Release build does not run Win2D's device creation, so the edge-light outline logs warnings in `bin` output. The published build is the one to test for the edge light.

**Output locations:** the app is `src/Ayn/bin/<Config>/net8.0-windows10.0.19041.0/`. A self-contained publish is `dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64 --self-contained true -o <dir>`.

---

## Rebuild the installer

Requires the .NET 8 SDK, Windows, the **WiX Toolset v4** CLI (`wix`), and PowerShell.

```powershell
# 1. build and test first
dotnet test Ayn.sln -c Release

# 2. self-contained publish
dotnet publish src\Ayn\Ayn.csproj -c Release -r win-x64 --self-contained true -o C:\AynBuild\app

# 3. stage the payload (AynSetup\app is git-ignored)
robocopy C:\AynBuild\app AynSetup\app /MIR

# 4. regenerate Files.wxs from the payload
powershell -ExecutionPolicy Bypass -File src\Ayn.Installer\generate-files.ps1

# 5. build the MSI (keep only the final MSI in releases\)
wix build src\Ayn.Installer\Product.wxs src\Ayn.Installer\Files.wxs -arch x64 -pdbtype none -o releases\Ayn-Setup-v1.0.9.msi
```

`generate-files.ps1` reads the payload folder that `robocopy` produced and writes `Files.wxs`. The MSI is a build artifact. It is published as a GitHub Release asset and is not stored in git.

---

## Where Ayn stores data

| Location | Contents |
|---|---|
| `%LOCALAPPDATA%\SabrWare\Ayn` | The installed application |
| `%LOCALAPPDATA%\Ayn` | Data: `models\` (GGUF and Whisper files), `vault.dat` (DPAPI), `mail-cache.json`, `calendar-cache.json`, `notes.md`, settings, and the SQLite chat and session stores |
| `%LOCALAPPDATA%\Ayn\logs` | Local logs and crash reports. They are never uploaded. |

`AYN_DATA_DIR` moves the data folder, which is how the QA runs keep their data separate. The legacy `WINDOWSBUDDY_DATA_DIR` variable and the old `WindowsBuddy` folder are still read.

---

## Command line

`Ayn.exe [command] [options]` (`src/Ayn/WindowsBuddy/Program.cs`):

```text
capsule / buddy     Launch the notch (default)
taskbar / studio    Open the Taskbar Studio window
apply [themePath]   Apply a theme
reset               Restore the previous desktop configuration
status              Show live hardware telemetry and the active theme
verify [themePath]  Validate a theme without applying it
install             Install Ayn to %LocalAppData%\Ayn
```

QA verbs used for the release checks include `drop-ring-qa`, `tab-switch-qa` and `win2d-probe`. Run them against the installed build.

---

## Repository layout

```text
Ayn/
├── README.md                 This file
├── LICENSE                   Ayn License: Non-Commercial Use Only, Copyright (c) 2026 SabrWare
├── Ayn.sln                   Solution: builds and tests from the repository root
├── 1.0.9.md                  Version 1.0.9 verification notes
├── .gitignore                Secrets, build output, releases, runtime binaries
├── assets/                   Brand assets
├── docs/                     Release and QA reports, screenshots, archived Ollama-era docs
├── tools/                    fetch-llama-runtime.ps1 (pinned llama.cpp b12927, SHA-256 checked)
├── src/
│   ├── Ayn/                  WPF app and WindowsBuddy.* (notch, Home, tools, services, Drop, extras)
│   ├── Ayn.Agent/            Chat agent, inference runtime, Processes/AynProcessWrapper, model install, SQLite
│   ├── Ayn.Routine/          Breaks, water, meals and prayer routine logic (pure)
│   ├── Ayn.Installer/        WiX v4 source (Product.wxs, Files.wxs, generate-files.ps1)
│   ├── Ayn.Tests/            xUnit tests for the app
│   └── Ayn.UiTests/          UI tests that drive the installed app (FlaUI)
└── tests/
    ├── Ayn.Agent.Tests/      xUnit tests for Ayn.Agent
    └── Ayn.Routine.Tests/    xUnit tests for Ayn.Routine
```

---

## Known limits

- **SMS:** there is no SMS or Phone Link integration. Ayn cannot show or reply to text messages.
- **Electricity cost:** an estimate, not a meter reading. It counts only time on AC, and it does not include battery draw.
- **Chat and voice:** need a downloaded GGUF model. Without one, the offline tools still work. Local models can be wrong, so check important facts.
- **Salat:** the sun-position model is simplified. Check the times against your local mosque. High-latitude edge cases fall back to a rule. This is not a religious ruling.
- **Weather:** needs a network connection.
- **Mail and calendar:** the Gmail App Password and secret iCal paths are the shipped paths. Offline caches are used when the network is unavailable.
- **Doc Converter:** needs LibreOffice installed.
- **Platform:** Windows only, x64, .NET 8, WPF.
- **Docs:** the files under `docs/` are dated snapshots. The code is the source of truth. `docs/archive-ollama-era/` describes a removed design.

---

## Third-party components and licences

Ayn's own code is licensed for non-commercial use only (see [`LICENSE`](LICENSE)). It uses the components below, and each keeps its own licence. These notices must stay with any copy of Ayn.

| Component | Use | Licence and source |
|---|---|---|
| .NET 8, WPF | Application framework | MIT · <https://dotnet.microsoft.com/> |
| llama.cpp (`b12927`) | Local inference server, bundled CPU build; CUDA and Vulkan packages downloaded with consent | MIT · <https://github.com/ggml-org/llama.cpp>. Licence files in `src/Ayn/runtime/llama.cpp/` |
| espeak-ng (`1.52.0`) | Bangla phonemizer, run as a separate program | **GPL-3.0** · licence `src/Ayn/Assets/espeak-ng/LICENSE-GPL-3.0.txt`; source offer `SOURCE-OFFER.txt`; upstream <https://github.com/espeak-ng/espeak-ng> |
| tiny-swara (Bangla voice model) | Bangla reply voice, downloaded with consent | **Apache-2.0** · <https://huggingface.co/Xeven7/tiny-swara> |
| Whisper.net, whisper.cpp, Whisper tiny | Speech-to-text | MIT · <https://github.com/sandrohanea/whisper.net> |
| KokoroSharp, Kokoro (82M ONNX) | Text-to-speech | Upstream licences · <https://github.com/Lyrcaxis/KokoroSharp> |
| ONNX Runtime | Speech inference | MIT · <https://onnxruntime.ai/> |
| NAudio, MailKit, MimeKit, Ical.Net, QRCoder | Audio, mail, calendar, QR codes | Upstream licences (see each NuGet package) |
| Microsoft.Data.Sqlite, SQLitePCLRaw | Local SQLite stores | Upstream licences |
| Qwen2.5 and Gemma 3 GGUF models | Optional chat models, downloaded by you | Model licences apply (Apache-2.0 for Qwen2.5; Gemma terms for Gemma 3) · <https://huggingface.co/> |
| Geist, Inter | Fonts | SIL Open Font License · licence files in `src/Ayn/Ayn.Licenses.*` |
| Fluent Emoji, Fluent System Icons | Emoji and icons | MIT · licence files in `src/Ayn/Ayn.Licenses.*` |
| LibreOffice | Doc Converter, external, not bundled | MPL-2.0 · <https://www.libreoffice.org/> |
| Open-Meteo, wttr.in | Weather | Service terms apply |
| xUnit, FlaUI | Tests | Upstream licences |

**Salat conventions** follow the published methods (for example PrayTimes.org and the Muslim World League, ISNA, Karachi, Umm al-Qura and Egyptian conventions). Ayn does not use a prayer-time library.

---

## License

Ayn is published by SabrWare under the **Ayn License: Non-Commercial Use Only**. See [`LICENSE`](LICENSE). Copyright (c) 2026 SabrWare.

<p align="center">
  <img src="assets/brand/sabrware-logo.png" alt="SabrWare logo" width="150" />
</p>

**Ownership.** SabrWare owns all rights to Ayn (العين), including its source code, binaries, documentation, design, name and logo. The SabrWare logo above is SabrWare's trademark and may not be used to imply endorsement of, or affiliation with, any other product without written permission. The logo file is in [`assets/brand/sabrware-logo.png`](assets/brand/sabrware-logo.png). The same logo appears in the app's Settings screen. Contact: contact@modistudio.online.

- **Permitted:** personal, educational and other non-commercial use, and sharing unmodified copies with this notice.
- **Prohibited without prior written permission from SabrWare:** commercial use, commercial distribution, selling Ayn, commercial hosting or SaaS, and bundling Ayn in a product or service that is sold.
- **Earlier versions:** copies published before this license, including earlier 1.0.x releases, remain under the MIT License as published.
- **Third-party components** keep their own licences, as listed above. espeak-ng is GPL-3.0; its licence and source offer are in `src/Ayn/Assets/espeak-ng/`.
- The software is provided without warranty.

Ayn was developed with AI coding assistants under the direction of its maintainer, who reviewed, built, tested and installed every change before release. AI output is not a substitute for security review and manual testing.
