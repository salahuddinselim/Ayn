<div align="center">
  <img src="assets/brand/sabrware-logo.png" alt="SabrWare logo. SabrWare owns all rights to Ayn." width="150" />
  <br />
  <img src="docs/screenshots/ayn-logo.png" alt="Ayn logo" width="72" height="72" />
  <h1>Ayn (العين)</h1>
  <p><strong>A minimalist, local-first Windows 11 notch utility and AI assistant by SabrWare.</strong></p>
  <p>A small "eye" at the top of your screen: widgets, routines, private LAN phone transfer, and local AI chat/voice — with no Ayn server, no account, and no telemetry.</p>

  <p>
    <a href="https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.1.0.msi">
      <img src="https://img.shields.io/badge/Download_for_Windows-Ayn_v1.1.0_(.msi)-000000?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Ayn MSI" />
    </a>
    <a href="https://github.com/salahuddinselim/Ayn/releases">
      <img src="https://img.shields.io/badge/GitHub-Latest_Release-222222?style=for-the-badge&logo=github&logoColor=white" alt="GitHub Releases" />
    </a>
    <a href="https://github.com/salahuddinselim/Ayn/issues/new?template=bug_report.md">
      <img src="https://img.shields.io/badge/Report_a_Bug-Issues-B00020?style=for-the-badge&logo=github&logoColor=white" alt="Report a bug" />
    </a>
  </p>

  <p>
    <img src="https://img.shields.io/badge/.NET-8.0_WPF-111111?style=flat-square" alt=".NET 8 WPF" />
    <img src="https://img.shields.io/badge/Platform-Windows_10_%2F_11_(x64)-111111?style=flat-square" alt="Windows 10 and 11, x64" />
    <img src="https://img.shields.io/badge/Version-1.1.0.0-111111?style=flat-square" alt="Version 1.1.0.0" />
    <img src="https://img.shields.io/badge/License-Non--Commercial_Only-111111?style=flat-square" alt="Non-commercial use only" />
  </p>

  <p>
    <a href="#demo-video">Demo Video</a> ·
    <a href="#overview">Overview</a> ·
    <a href="#models-and-local-engines">Models &amp; Local Engines</a> ·
    <a href="#contributing">Contributing</a> ·
    <a href="#security-and-privacy">Security &amp; Privacy</a> ·
    <a href="#license">License</a>
  </p>
</div>

---

> **License note (important):** Ayn (العين) by SabrWare is licensed for **personal, educational, and other non-commercial use only**. It may **not** be used, distributed, hosted, or sold for commercial purposes without prior written permission from SabrWare (`contact@modistudio.online`). See [License](#license) and [`LICENSE`](LICENSE).

## Demo Video

<a id="demo-video"></a>

A 52-second launch video for **Ayn (العين) v1.0.9.0** (made with the [`/brag`](https://latent-spaces.github.io/brag/) workflow). It highlights the local-first notch UI, Bangla/Banglish/local AI features, privacy-first architecture, and builder credits (Claude + OpenCode).

The preview below plays automatically right here on this page (no clicking or folder browsing needed). Click it to open the full video with sound:

[![Ayn v1.0.9.0 launch video preview — click for full video with sound](docs/media/ayn-brag-preview.gif)](docs/media/ayn-brag.mp4)

Full video file: [`docs/media/ayn-brag.mp4`](docs/media/ayn-brag.mp4)

> **Why the video did not play in the README before:** GitHub's README renderer strips the HTML `<video>` tag, and a plain link to an `.mp4` only opens the file page. The animated preview above is the part GitHub renders inline on its own.

## Overview

<a id="overview"></a>

**Ayn** (Arabic *العين*, "the eye") is a small notch at the top centre of the Windows screen. Hover or click it to open a panel with widgets, daily routines (water, breaks, meals, Salat prayer times), mail/calendar glances, system/power readouts, and a **local AI chat and voice assistant** that runs on your PC.

### Key features

| Area | What Ayn does |
|---|---|
| **Notch UI** | Monochrome/glass WPF notch (`#000000` / `#FFFFFF` / Glass theme options), hover/click to expand, alerts shown on the notch pill (tap to open the right page; a Windows notification only when the notch can't show it), Home grid (up to six widgets you arrange). |
| **Assistant** | Sticky left chat rail, local AI chat, push-to-talk voice (`Alt + V`) in English and Bangla (on Auto, a Bangla or Banglish request gets a Bengali reply read by the Bangla voice), deterministic voice commands (open pages, log water, start/skip break) that work without any model, grounded/read-only agent tools with notch approval for the command tool. |
| **Routines** | Break timer (presets 2/5/10/15 min; 1–120 min), water log (default 2500 ml target), lunch/dinner reminders, Salat times computed on-device (no web API). |
| **Productivity** | Clipboard history, Notes, To-Do, Clock/Weather, Shelf, Links, Units, Screen Time, System, Files, QR & Wi‑Fi sharing, AI Coding launcher. |
| **Phone transfer (Drop)** | LAN Drop (`Ayn.exe --drop-host`) for sending files from a phone on the same private network via QR + 4-digit PIN (runs only while active). |
| **Local-first memory** | User memory is stored locally (`%LOCALAPPDATA%\Ayn\memory\user-memory.json`) and is only saved when the user states/edits it. |
| **Install/deploy** | Per-user MSI, no admin rights required. Silent deploy supported: `msiexec /i Ayn-Setup-v1.1.0.msi /qn /norestart DISABLEROLLBACK=1`. |

**Network use (only when used/enabled):** weather (Open-Meteo, wttr.in fallback), model/runtime downloads (with consent), Gmail/calendar sync, and Drop while running. No Ayn server, no account, no telemetry, no cloud AI.

### What's new in 1.1.0

- **Notifications stay on the notch.** Break, voice and reminder alerts no longer open the whole widget panel; they show on the notch pill.
- **Bangla voice.** Banglish requests get Bengali replies spoken by the Bangla voice instead of the English one; temperatures are read as words; Ayn tells you once if the Bangla voice isn't downloaded.
- **Setup tour.** The AI model, Gmail and Calendar steps scroll, so their download buttons (including the Bangla voice) are reachable; the Gmail "Test & Connect" button is shown in full.
- **System widget.** On PCs without a battery the power card shows just "AC power".
- **Security hardening.** Twelve audit findings fixed: stricter agent sandbox, a per-launch key for the local AI server, a hardened Drop host, encrypted calendar caches, safer backups and more.
- **Behaviour changes.** Calendar links must be `https://` or `webcal://`; backups leave out clipboard text unless you turn it on; received programs and scripts are shown in Explorer instead of run.

Full notes: [`1.1.0.md`](1.1.0.md).

## Architecture (at a glance)

Ayn is a **.NET 8 WPF** app for **Windows 10 (build 19041+) and Windows 11, x64**. It runs as one WPF process with a few out-of-process helpers:

```text
Ayn.exe (WPF notch UI, widgets, settings)
 ├─ Ayn.Agent                 chat agent, tool registry, SQLite history, model install/import
 ├─ llama-server.exe          out-of-process llama.cpp, bound to 127.0.0.1 on a free port, tied to Ayn lifetime
 ├─ espeak-ng.exe             out-of-process phonemizer for Bangla voice (GPL-3.0), short-lived per request
 ├─ Ayn.exe --drop-host       out-of-process phone-transfer helper (LAN HTTP server, QR + PIN)
 └─ Whisper.net / Kokoro      in-process speech-to-text / text-to-speech (with System.Speech fallback)
```

Child programs are started through `AynProcessWrapper` / validated start-info: `.exe` only, existing file under an allowed root (full-path resolved, no symlink/junction), no shell, args passed as separate values (no NUL/line breaks), secret-like env vars removed, captured output capped, and run-to-completion children killed with their process tree at timeout.

## Models and Local Engines

<a id="models-and-local-engines"></a>

Ayn's local runtime integration and orchestration are separate from upstream models/engines. Upstream components keep their own licenses.

| Component | Role in Ayn | Local/storage path / note | Upstream license |
|---|---|---|---|
| **llama.cpp** (`llama-server.exe`) | Local LLM inference server started by Ayn for chat/agent runtime | Bound to `127.0.0.1` on a free port; tied to Ayn's lifetime; bundled/runtime-managed by Ayn | MIT (`LICENSE-llama.cpp.txt`) |
| **Qwen2.5 chat models** (GGUF, user-downloaded/imported) | Local chat model options | Downloaded/imported with consent; stored under Ayn app data (see storage paths below) | Apache-2.0 (per upstream model terms) |
| **tiny-swara** Bangla voice model | Bangla TTS voice model used with local TTS pipeline | Used locally; model/runtime assets managed by Ayn | Apache-2.0 |
| **espeak-ng** (`espeak-ng.exe`) | Out-of-process phonemizer for Bangla voice | Short-lived per request; shipped with GPL license/source-offer notices | GPL-3.0 (`LICENSE-GPL-3.0.txt`, `SOURCE-OFFER.txt`) |
| **Whisper.net / whisper.cpp runtime** | Local speech-to-text (push-to-talk / voice input) | Runs locally on PC | MIT (Whisper.net / whisper.cpp) |
| **Whisper tiny model** | Speech-to-text model | Downloaded/used locally as configured by Ayn | Upstream model license (see upstream notice) |
| **KokoroSharp / Kokoro** | Local text-to-speech (used on AC power; System.Speech fallback on battery) | Runs locally on PC | Upstream licenses |
| **Local user memory** | Remembers only what user explicitly asks/edits | `%LOCALAPPDATA%\Ayn\memory\user-memory.json` | N/A (local user data) |
| **Ayn app data** | Settings, vault, caches, model/runtime data | `%LOCALAPPDATA%\SabrWare\Ayn\` | N/A (local app data) |

> **Accuracy note:** Ayn orchestrates these local components; it does not claim ownership of upstream model/engine licenses. Gemma 3 model options (if used/downloaded) are subject to Gemma terms of use.

## Contributing

<a id="contributing"></a>

Contributions are welcome for non-commercial improvements. Please read [`CONTRIBUTING.md`](CONTRIBUTING.md) and [`SECURITY.md`](SECURITY.md) before opening a change.

### Build & test

```powershell
# Build
dotnet build Ayn.sln -c Release

# Test (all test projects)
dotnet test Ayn.sln -c Release
```

Expected verification standard for code changes: build succeeds and tests pass with **0 failures**.

### Code/UI/privacy standards

- Keep execution **local-first**; do not add telemetry or cloud dependencies without explicit user-facing need and clear disclosure.
- Do not leak secrets/tokens/passwords into logs, settings, or git.
- Preserve process-safety guards (`AynProcessWrapper` / validated start info) for child processes.
- Add/update tests for behavior changes (especially parser/routing/state/security-sensitive logic).
- Keep the notch UI consistent with the existing monochrome/glass design language.
- **Do not run `git commit` or `git push`** unless explicitly requested.

## Security and Privacy

<a id="security-and-privacy"></a>

Ayn is designed to be local-first. See [`SECURITY.md`](SECURITY.md) for vulnerability reporting.

| Area | Rule / behavior |
|---|---|
| **Local-first processing** | No Ayn server, no account, no telemetry, no cloud AI. AI chat/voice runs locally (with optional model/runtime downloads by consent). |
| **Secrets at rest** | Credentials/tokens are DPAPI-encrypted (`CurrentUser`) in `%LOCALAPPDATA%\Ayn\vault.dat` (not written to settings/logs). |
| **Child process safety** | `AynProcessWrapper`/validated start info: allowed `.exe` roots, no shell, no NUL/line-break args, secret-like env vars removed, output capped, timeout kill tree. |
| **Local AI runtime** | `llama-server.exe` binds to `127.0.0.1` on a free port, needs a random API key created at each launch (only Ayn can call it), and is tied to Ayn's lifetime. |
| **Agent tools** | Sandboxed PowerShell allows only read-only commands with exact parameters. After a tool reads outside data (mail, calendar, notes), tools that change something are refused for the rest of that turn. |
| **Calendar feeds** | Feed addresses must be `https://` (or `webcal://`); cached events are DPAPI-encrypted; downloads are capped at 8 MB. |
| **Backups** | Clipboard text history is left out unless you turn it on (backups are not encrypted). A backup whose shelf points at network shares or device paths is refused. |
| **Drop (LAN transfer)** | Runs only while active; private-network checks, 4-digit PIN, the session locks to the first phone that connects, stalled connections are dropped, 16 GB per session and a 1 GB free-space reserve, received files are marked as from another device (Mark-of-the-Web) and programs are shown in Explorer instead of run. Transfers use plain HTTP on your LAN: use Drop only on Wi-Fi you trust. Host runs as `Ayn.exe --drop-host`. |
| **User memory** | Stored locally at `%LOCALAPPDATA%\Ayn\memory\user-memory.json`; saved only when user explicitly asks/edits; sensitive-data filtering applies. |
| **Voice/commands** | Voice audio is processed locally (Whisper/System.Speech paths as configured). Deterministic commands do not require a model. |

**Report vulnerabilities responsibly:** email `contact@modistudio.online` with a clear description, impact, and reproduction steps. Please do not open public issues for sensitive security reports.

## Install

1. Download the latest MSI: [Ayn-Setup-v1.1.0.msi](https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.1.0.msi).
2. Run it (per-user install, no admin required).
3. Launch Ayn from the Start Menu.

Silent install:

```powershell
msiexec /i Ayn-Setup-v1.1.0.msi /qn /norestart DISABLEROLLBACK=1
```

## Build / Installer / Storage / CLI

<details>
<summary><strong>Developer &amp; operator details</strong></summary>

### Build and test

```powershell
dotnet build Ayn.sln -c Release
dotnet test Ayn.sln -c Release
```

### Rebuild the installer

```powershell
powershell -ExecutionPolicy Bypass -File build-release-installer.ps1
```

The script stages the app, generates `AynSetup/Files.wxs` (do not hand-edit generated entries), builds the MSI, and smoke-checks it.

### Where Ayn stores data

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\SabrWare\Ayn\` | App data root (settings, cache, runtime/model data managed by Ayn) |
| `%LOCALAPPDATA%\Ayn\vault.dat` | DPAPI-protected credentials/tokens |
| `%LOCALAPPDATA%\Ayn\memory\user-memory.json` | Local user-memory items (explicitly saved/edited by user) |

### Command line

| Command | Purpose |
|---|---|
| `Ayn.exe` | Run the notch app |
| `Ayn.exe --drop-host` | Run Drop host helper (internal/managed use) |

</details>

## License

<a id="license"></a>

**Ayn is not OSI open-source software.** It is distributed under SabrWare's **Non-Commercial Use Only** terms (EULA v2.1 / [`LICENSE`](LICENSE)).

- ✅ Personal, educational, and other non-commercial use (per license terms)
- ❌ Commercial use, commercial distribution, selling, paid hosting/SaaS, or bundling in a paid product/service **without prior written permission from SabrWare**
- 📩 Commercial permission: `contact@modistudio.online`
- 🕰️ **Clause 6:** copies of Ayn published before this license (including earlier 1.0.x releases) remain available under the MIT License as published with that MIT notice.

### Third-party components (keep their own licenses)

- `llama.cpp` (`llama-server.exe`) — MIT
- `Qwen2.5` chat models — Apache-2.0 (upstream model terms); `tiny-swara` — Apache-2.0
- `espeak-ng` 1.52.0 — GPL-3.0 (separate program; see `LICENSE-GPL-3.0.txt` and `SOURCE-OFFER.txt`; source: https://github.com/espeak-ng/espeak-ng/tree/1.52.0)
- Whisper.net / whisper.cpp — MIT; Whisper tiny model — upstream license
- KokoroSharp / Kokoro — upstream licenses
- Geist / Inter fonts — SIL OFL 1.1
- Fluent Emoji / Fluent UI System Icons — MIT
- NuGet packages (NAudio, MailKit, MimeKit, Ical.Net, QRCoder, Microsoft.Data.Sqlite, SQLitePCLRaw, ONNX Runtime, etc.) — their own licenses

See [`LICENSE`](LICENSE) and shipped license notices in `src/Ayn/Assets/espeak-ng/` and `src/Ayn/runtime/llama.cpp/` for details.

---

<div align="center">
  <sub>Copyright © 2026 SabrWare. Ayn (العين) is local-first by design.</sub>
</div>
