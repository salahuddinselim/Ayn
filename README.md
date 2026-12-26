<div align="center">
  <img src="assets/brand/sabrware-logo.png" alt="SabrWare logo. SabrWare owns all rights to Ayn." width="150" />
  <br />
  <img src="docs/screenshots/ayn-logo.png" alt="Ayn logo" width="72" height="72" />
  <h1>Ayn (العين)</h1>
  <p><strong>A minimalist, local-first Windows 11 notch utility and AI assistant by SabrWare.</strong></p>
  <p>A small "eye" at the top of your screen: widgets, routines, private LAN phone transfer, and local AI chat/voice — with no Ayn server, no account, and no telemetry.</p>

  <p>
    <a href="https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.1.4.msi">
      <img src="https://img.shields.io/badge/Download_for_Windows-Ayn_v1.1.4_(.msi)-000000?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Ayn MSI" />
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
    <img src="https://img.shields.io/badge/Version-1.1.4.0-111111?style=flat-square" alt="Version 1.1.4.0" />
    <img src="https://img.shields.io/badge/License-Non--Commercial_Only-111111?style=flat-square" alt="Non-commercial use only" />
  </p>

  <p>
    <a href="#demo-video">Demo Video</a> ·
    <a href="#overview">Overview</a> ·
    <a href="#models-and-local-engines">Models &amp; Local Engines</a> ·
    <a href="#contributing">Contributing</a> ·
    <a href="#security-and-privacy">Security &amp; Privacy</a> ·
    <a href="#license">License</a> ·
    <a href="#author">Author</a>
  </p>

  <p>
    <a href="https://github.com/salahuddinselim">
      <img src="https://img.shields.io/badge/GitHub-salahuddinselim-111111?style=flat-square&logo=github&logoColor=white" alt="GitHub: salahuddinselim" />
    </a>
    <a href="https://salah-uddin-selim.vercel.app/">
      <img src="https://img.shields.io/badge/Portfolio-salah--uddin--selim.vercel.app-111111?style=flat-square&logo=vercel&logoColor=white" alt="Portfolio: salah-uddin-selim.vercel.app" />
    </a>
  </p>
</div>

---

> **License note (important):** Ayn (العين) by SabrWare is licensed for **personal, educational, and other non-commercial use only**. It may **not** be used, distributed, hosted, or sold for commercial purposes without prior written permission from SabrWare (`sabrware@gmail.com`). See [License](#license) and [`LICENSE`](LICENSE).

## Demo Video

<a id="demo-video"></a>

A 23-second promo for **Ayn 1.1.2**, the Friday release. It shows the notch opening on Home, the countdown to Jumu'ah, setting your mosque's time, the Salat tracker and its streak, and the notes, to-do, clipboard and focus timer pages. The panels are captured from the 1.1.2 build, with made-up example data. 1.1.3 and 1.1.4 are small fix releases, so this is still the current video.

The preview below plays automatically on this page. Click it to open the full video with sound:

[![Ayn 1.1.2 promo, click for the full video with sound](docs/media/videos/new-v1.1.2/ayn-1.1.2-promo-preview.gif)](docs/media/videos/new-v1.1.2/ayn-1.1.2-promo.mp4)

Full video (MP4, 1920×1080, with sound): [`docs/media/videos/new-v1.1.2/ayn-1.1.2-promo.mp4`](docs/media/videos/new-v1.1.2/ayn-1.1.2-promo.mp4)

> **Why a GIF preview:** GitHub's README renderer removes the HTML `<video>` tag and only opens a linked `.mp4` on its file page, so the animated preview is what plays inline. The MP4 has the sound.

<details>
<summary>Earlier videos</summary>

- **v1.1.1 promo (21 s):** [preview](docs/media/videos/new-v1.1.1/ayn-1.1.1-promo-preview.gif) · [MP4 with sound](docs/media/videos/new-v1.1.1/ayn-1.1.1-promo.mp4). The four looks, the notch position and the clearer music player.
- **v1.0.9.0 launch video (52 s):** [preview](docs/media/videos/old-v1.0.9/ayn-brag-preview.gif) · [MP4 with sound](docs/media/videos/old-v1.0.9/ayn-brag.mp4). Made for 1.0.9; some of what it shows has changed since.

</details>

## Overview

<a id="overview"></a>

**Ayn** (Arabic *العين*, "the eye") is a small notch at the top of the Windows screen (left, centre or right). Hover or click it to open a panel with widgets, daily routines (water, breaks, meals, Salat prayer times), mail/calendar glances, system/power readouts, and a **local AI chat and voice assistant** that runs on your PC.

### Key features

| Area | What Ayn does |
|---|---|
| **Notch UI** | Monochrome WPF notch with four appearances (Pure Black, Ember Dark, Vivid and White), placed at the top-left, top-centre or top-right of the screen, hover/click to expand, alerts shown on the notch pill (tap to open the right page; a Windows notification only when the notch can't show it), Home grid (up to six widgets you arrange). |
| **Assistant** | Sticky left chat rail, local AI chat, push-to-talk voice (`Alt + V`) in English, deterministic voice commands (open pages, log water, start/skip break) that work without any model, grounded/read-only agent tools with notch approval for the command tool. |
| **Routines** | Break timer (presets 2/5/10/15 min; 1–120 min), water log (default 2500 ml target), lunch/dinner reminders, Salat times computed on-device (no web API) with a daily log and streak, and Jumu'ah on Fridays at your mosque's time if you set it. |
| **Productivity** | Clipboard history, Notes, To-Do, Clock/Weather, Shelf, Links, Units, Screen Time, System, Files, QR & Wi‑Fi sharing, AI Coding launcher. |
| **Phone transfer (Drop)** | LAN Drop (`Ayn.exe --drop-host`) for sending files from a phone on the same private network via QR + 4-digit PIN (runs only while active). |
| **Local-first memory** | User memory is stored locally (`%LOCALAPPDATA%\Ayn\memory\user-memory.json`) and is only saved when the user states/edits it. |
| **Install/deploy** | Per-user MSI, no admin rights required. On first run you read and accept the End User License Agreement inside the setup window; nothing starts until you accept. Silent deploy supported: `msiexec /i Ayn-Setup-v1.1.4.msi /qn /norestart DISABLEROLLBACK=1`. |

**Network use (only when used/enabled):** weather (Open-Meteo, wttr.in fallback), model/runtime downloads (with consent), Gmail/calendar sync, and Drop while running. No Ayn server, no account, no telemetry, no cloud AI.

### What's new in 1.1.4

- **Contact address updated.** The license, EULA, crash notice, settings link, weather user-agent, README and security report address now use `sabrware@gmail.com`. The old ModiStudio contact and registry name are gone.

Full notes: [`1.1.4.md`](1.1.4.md).

<details>
<summary>What was new in 1.1.3</summary>

- **Water card.** The -250 and +250 buttons on Home no longer overlap.
- **Salat tracker.** "Next day" no longer turns into a white box on dark themes when it is disabled.
- **Breaks & Meals, QR & Wi-Fi.** Button labels have proper space around them.
- **QR & Wi-Fi.** No saved network is picked when the page opens, so a network name is not on screen until you open the list.

Full notes: [`1.1.3.md`](1.1.3.md).

</details>

<details>
<summary>What was new in 1.1.2</summary>

- **Jumu'ah on Fridays.** Dhuhr is shown as Jumu'ah in the clock countdown, Salat tracker, Settings timetable, missed-prayer list, assistant replies and morning briefing. Your saved history and streaks are unchanged.
- **Your mosque's time.** Settings > Salat Times > Jumu'ah time sets the Friday time (24-hour, between Dhuhr and Asr). Leave it blank to use the calculated time.
- **Earlier Friday warning.** With prayer notifications on, the advance warning for Jumu'ah comes 30 minutes before instead of 10.
- **Prayer notifications off now means off.** The advance warnings and the Azan alert used to ignore the switch. If yours is off and you want alerts, turn it on in Settings > Salat Times.
- **Sunrise is no longer treated as a prayer.** It does not trigger a "time to pray" alert, and the assistant no longer gives it as the next Salat.

Full notes: [`1.1.2.md`](1.1.2.md).

</details>

<details>
<summary>What was new in 1.1.1</summary>


- **Notch position.** Settings > Notch > Position puts the notch at the top-left, top-centre or top-right of the screen. It opens fully on screen from any of the three.
- **Clearer music player.** Play/pause is a filled round button: two bars while playing, a triangle while paused, and the line under the title says "Paused" when it is.
- **White appearance.** The light appearance is now pure white with near-black text, and every text colour is checked for contrast against white. It was called Silver; a saved Silver setting opens as White.
- **Glass appearance removed.** The Glass theme and its Glass studio sliders are gone. If Glass was your theme, Ayn opens in White.
- **Text colours fixed on the light theme.** Opening Breaks & Meals or Salat Times used to lock the shared text colours, so switching to the light theme afterwards left white text on white. Text boxes on those pages now follow the theme too.
- **Agreement opens in the same window.** On first run, and on the one-time screen existing users see when the agreement changes, the End User License Agreement link opens the agreement as a page of the same window, with a Back button, instead of a pop-up. Back, Escape and Alt+Left return to the agreement; Escape no longer exits Ayn.
- **The agreement is shown again.** Startup treated the End User License Agreement as already accepted, so a new install skipped it and went straight to the tour. It now opens on the agreement, and existing users who never accepted it see a one-time "Before you continue" screen.
- **Nothing starts before you accept.** The notch, reminders (breaks, meals, Salat) and clipboard history start only after you accept. Declining leaves no settings or data behind, only Ayn's log files.
- **Resting layout explained.** "Resting layout" (Corners or Center) arranges the time and battery inside the notch; it was easy to mistake for the notch's position, which is now its own setting.

Full notes: [`1.1.1.md`](1.1.1.md). Earlier release: [`1.1.0.md`](1.1.0.md).

</details>

## Architecture (at a glance)

Ayn is a **.NET 8 WPF** app for **Windows 10 (build 19041+) and Windows 11, x64**. It runs as one WPF process with a few out-of-process helpers:

```text
Ayn.exe (WPF notch UI, widgets, settings)
 ├─ Ayn.Agent                 chat agent, tool registry, SQLite history, model install/import
 ├─ llama-server.exe          out-of-process llama.cpp, bound to 127.0.0.1 on a free port, tied to Ayn lifetime
 ├─ espeak-ng.exe             out-of-process phonemizer for the experimental voice components (GPL-3.0), short-lived per request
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
| **tiny-swara** voice model | Experimental text-to-speech voice (not yet fully tested) | Used locally; model/runtime assets managed by Ayn | Apache-2.0 |
| **espeak-ng** (`espeak-ng.exe`) | Out-of-process phonemizer for the experimental voice | Short-lived per request; shipped with GPL license/source-offer notices | GPL-3.0 (`LICENSE-GPL-3.0.txt`, `SOURCE-OFFER.txt`) |
| **Whisper.net / whisper.cpp runtime** | Local speech-to-text (push-to-talk / voice input) | Runs locally on PC | MIT (Whisper.net / whisper.cpp) |
| **Whisper tiny model** | Speech-to-text model (English and first listen) | Downloaded/used locally as configured by Ayn | Upstream model license (see upstream notice) |
| **Whisper large-v3-turbo (5-bit)** | Optional, experimental speech-to-text model (not yet fully tested) | Downloaded only with consent; size and SHA-256 pinned; runs locally | MIT (OpenAI Whisper weights, ggml conversion by whisper.cpp) |
| **KokoroSharp / Kokoro** | Local text-to-speech (used on AC power; System.Speech fallback on battery) | Runs locally on PC | Upstream licenses |
| **Local user memory** | Remembers only what user explicitly asks/edits | `%LOCALAPPDATA%\Ayn\memory\user-memory.json` | N/A (local user data) |
| **Ayn app data** | Settings, vault, caches, downloaded models | `%LOCALAPPDATA%\Ayn\` | N/A (local app data) |

> **Experimental components:** some optional voice components ship with Ayn (and are listed here for their licenses) but are not yet fully tested, so they are not listed as features.
>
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
- Keep the notch UI consistent with the existing monochrome design language.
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

**Report vulnerabilities responsibly:** email `sabrware@gmail.com` with a clear description, impact, and reproduction steps. Please do not open public issues for sensitive security reports.

## Install

1. Download the latest MSI: [Ayn-Setup-v1.1.4.msi](https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v1.1.4.msi).
2. Run it (per-user install, no admin required).
3. Launch Ayn from the Start Menu.
4. Accept the End User License Agreement. The **End User License Agreement** link opens the full text in the same window, and **Back** returns to the checkbox. Then follow the short welcome tour (you can replay it from Settings > About > Welcome tour).
5. Hover the notch at the top of the screen to open it. To move it, use Settings > Notch > Position (Left, Center or Right).

Silent install:

```powershell
msiexec /i Ayn-Setup-v1.1.4.msi /qn /norestart DISABLEROLLBACK=1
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
# Run from the repository root. Needs the WiX command-line tool (wix).
dotnet publish src\Ayn\Ayn.csproj -c Release -r win-x64 --self-contained -o AynSetup\app
powershell -ExecutionPolicy Bypass -File src\Ayn.Installer\generate-files.ps1
wix build src\Ayn.Installer\Product.wxs src\Ayn.Installer\Files.wxs -arch x64 -o releases\Ayn-Setup-v1.1.4.msi
```

Publish into an empty `AynSetup\app`, because everything in that folder goes into the MSI. `generate-files.ps1` writes `src\Ayn.Installer\Files.wxs` (do not hand-edit it); its two paths at the top are absolute, so change them to match your checkout.

### Where Ayn stores data

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\SabrWare\Ayn\` | The installed program. Updates replace it |
| `%LOCALAPPDATA%\Ayn\` | App data root (settings, Salat log, caches, notes, downloaded models) |
| `%LOCALAPPDATA%\Ayn\vault.dat` | DPAPI-protected credentials/tokens |
| `%LOCALAPPDATA%\Ayn\memory\user-memory.json` | Local user-memory items (explicitly saved/edited by user) |

### Command line

| Command | Purpose |
|---|---|
| `Ayn.exe` | Run the notch app |
| `Ayn.exe --drop-host` | Run Drop host helper (internal/managed use) |

</details>

## Author

<a id="author"></a>

Ayn is built by **Salah Uddin Selim** for SabrWare.

- GitHub: [github.com/salahuddinselim](https://github.com/salahuddinselim)
- Portfolio: [salah-uddin-selim.vercel.app](https://salah-uddin-selim.vercel.app/)

## License

<a id="license"></a>

**Ayn is not OSI open-source software.** It is distributed under SabrWare's **Non-Commercial Use Only** terms (EULA v2.1 / [`LICENSE`](LICENSE)).

- ✅ Personal, educational, and other non-commercial use (per license terms)
- ❌ Commercial use, commercial distribution, selling, paid hosting/SaaS, or bundling in a paid product/service **without prior written permission from SabrWare**
- 📩 Commercial permission: `sabrware@gmail.com`
- 🕰️ **Clause 6:** copies of Ayn published before this license (including earlier 1.0.x releases) remain available under the MIT License as published with that MIT notice.

### Third-party components (keep their own licenses)

- `llama.cpp` (`llama-server.exe`) — MIT
- `Qwen2.5` chat models — Apache-2.0 (upstream model terms); `tiny-swara` — Apache-2.0
- `espeak-ng` 1.52.0 — GPL-3.0 (separate program; see `LICENSE-GPL-3.0.txt` and `SOURCE-OFFER.txt`; source: https://github.com/espeak-ng/espeak-ng/tree/1.52.0)
- Whisper.net / whisper.cpp — MIT; Whisper tiny and large-v3-turbo models — MIT (OpenAI Whisper)
- KokoroSharp / Kokoro — upstream licenses
- Geist / Inter fonts — SIL OFL 1.1
- Fluent Emoji / Fluent UI System Icons — MIT
- NuGet packages (NAudio, MailKit, MimeKit, Ical.Net, QRCoder, Microsoft.Data.Sqlite, SQLitePCLRaw, ONNX Runtime, etc.) — their own licenses

See [`LICENSE`](LICENSE) and shipped license notices in `src/Ayn/Assets/espeak-ng/` and `src/Ayn/runtime/llama.cpp/` for details.

---

<div align="center">
  <sub>Copyright © 2026 SabrWare. Ayn (العين) is local-first by design.</sub>
</div>
