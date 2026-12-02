<div align="center">
  <img src="docs/screenshots/ayn-logo.png" alt="Ayn logo" width="72" height="72" />
  <h1>Ayn (العين)</h1>
  <p><strong>A minimalist, local-first Windows 11 desktop notch utility and AI workspace by SabrWare.</strong></p>

  <p>
    <a href="https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v2.1.1.msi">
      <img src="https://img.shields.io/badge/Download_for_Windows-Ayn_v2.1.1_(.msi)-000000?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Ayn MSI" />
    </a>
    <a href="https://github.com/salahuddinselim/Ayn/releases">
      <img src="https://img.shields.io/badge/GitHub-Latest_Release-222222?style=for-the-badge&logo=github&logoColor=white" alt="GitHub Releases" />
    </a>
  </p>

  <p>
    <img src="https://img.shields.io/badge/.NET-8.0_WPF-111111?style=flat-square" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Platform-Windows_10_%2F_11_(x64)-111111?style=flat-square" alt="Windows 10 and 11, x64" />
    <img src="https://img.shields.io/badge/License-MIT-111111?style=flat-square" alt="MIT license" />
    <img src="https://img.shields.io/badge/Privacy-Local_DPAPI_%26_On--Device_AI-111111?style=flat-square" alt="Local privacy" />
    <img src="https://img.shields.io/badge/Version-2.1.1.0-111111?style=flat-square" alt="Version 2.1.1.0" />
  </p>
</div>

---

**Ayn** (Arabic *العين*, "the eye") is a small always-available notch at the top centre of your Windows screen. Hover or click it to open a panel with a Home grid of widgets, daily routines (water, breaks, meals, Salat prayer times), mail and calendar glances, system and power readouts, and a **fully local AI chat and voice assistant** powered by a bundled [llama.cpp](https://github.com/ggml-org/llama.cpp) runtime and on-device GGUF models.

Everything is stored on your PC. There is no Ayn server, no account to sign in to, no telemetry, and no cloud AI — weather, model downloads, Gmail, and calendar fetching are the only network features, and each is optional.

---

## Contents

- [What Ayn is](#what-ayn-is)
- [Screenshots](#screenshots)
- [Features](#features)
- [Download and install](#download-and-install)
- [Requirements](#requirements)
- [Local AI chat and voice](#local-ai-chat-and-voice-llamacpp)
  - [Model runtime (llama.cpp)](#model-runtime-llamacpp)
  - [Chat models (GGUF)](#chat-models-gguf)
  - [Voice](#voice)
  - [Grounded tools and safety](#grounded-tools-and-safety)
- [Mail, calendar, and privacy-safe integrations](#mail-calendar-and-privacy-safe-integrations)
- [Salat times](#salat-times)
- [Breaks, water, meals, and the routine watchdog](#breaks-water-meals-and-the-routine-watchdog)
- [System, power, and widgets](#system-power-and-widgets)
- [Privacy and security](#privacy-and-security)
- [Where Ayn stores data](#where-ayn-stores-data)
- [Command line](#command-line)
- [Repository layout](#repository-layout)
- [Build and test](#build-and-test)
- [Rebuild the installer](#rebuild-the-installer)
- [Documentation in this repository](#documentation-in-this-repository)
- [Known limits](#known-limits)
- [Releases and versioning](#releases-and-versioning)
- [Contributing](#contributing)
- [References and third-party components](#references-and-third-party-components)
- [License](#license)

---

## What Ayn is

Ayn targets **Windows 10 (build 19041+) and Windows 11, 64-bit**, is written in **C# on .NET 8 WPF** ([Windows Presentation Foundation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)), and ships as a **per-user MSI** that needs no administrator rights. Version in this tree: **2.1.1.0** (`Ayn.csproj`, `Product.wxs`).

The product name is **Ayn** (العين). The internal window/namespace family is `WindowsBuddy.*`; the app data folder is `%LOCALAPPDATA%\Ayn`. The publisher is **SabrWare**. Source repository: <https://github.com/salahuddinselim/Ayn>.

Design goals, in order:

1. **Safe** — stay inside what you asked; read-only, allow-listed, approval-gated tooling; encrypted secrets; no hidden network calls.
2. **Honest** — show what is measured vs. estimated (e.g. electricity is an estimate, not a meter reading); known limits are listed below.
3. **Local-first** — your notes, chat, mail cache, calendar cache, vault, and models live on your PC; nothing is uploaded to an Ayn server.
4. **Helpful** — minimal chrome, fast to summon, out of the way.

---

## Screenshots

| | |
|---|---|
| ![Notch with Salat times](docs/screenshots/notch-salat.png) | ![Salat settings](docs/screenshots/settings-salat.png) |
| ![Clock tab](docs/screenshots/clock-tab-current.png) | ![Notch settings](docs/screenshots/settings-notch.png) |
| ![QR / Wi-Fi sharing](docs/screenshots/notch-qr-wifi.png) | ![Onboarding](docs/screenshots/onboarding-welcome.png) |

More screenshots (themes, onboarding steps, panels) live under [`docs/screenshots/`](docs/screenshots).

---

## Features

### Notch and Home

- Sits at the top centre of the screen; hover/click to expand. **Top-centre** or other placements, hover sensitivity, and collapsed-pill content are configurable.
- Expanded panel holds a **Home grid of up to six widgets**; in edit mode you choose which widgets appear, in which slot, and can leave slots empty.
- **Dock** of tool pages with canonical ids (`src/Ayn/WindowsBuddy.Tools/ToolRegistry.cs`), capacity 15, plus **five themes**: `Vivid`, `Silver`, `PureBlack`, `Glass`, `EmberDark` (`ThemeIdRules`), minimalist monochrome styling, optional liquid-glass rendering, embedded **Geist** and **Inter** fonts, and **Fluent Emoji** / **Fluent System Icons** (licenses shipped in `src/Ayn/Ayn.Licenses.*`).
- **Tap a notification to open it:** clicking a notch notification opens the page it belongs to (water → Timer, break → Breaks, salat → Salat, mail → Mail, calendar → Calendar, …), with alert chimes.
- **Onboarding wizard** on first launch (7 skippable steps: welcome, look, Gmail, Google Calendar, AI model, …); press **Skip** and set everything up later in **Settings**.

### Widgets and tools

Canonical tool ids and default dock order (`ToolRegistry`):

`home`, `system`, `clipboard`, `notes`, `timer`, `todo`, `shelf`, `drop`, `weather`, `clock`, `breaks`, `salat`, `qr`, `mail`, `gcal`, `docs`, `units`, `links`, `screentime`, `calendar`, `files`, `aicoding`

- **Now Playing:** current track from the active Windows media session (SMTC); previous / play-pause / next (some sources do not accept Previous/Next).
- **Water** (hydration): daily target (default 2500 ml), 250 ml glass logging, 60-day history (`HydrationService`).
- **Clock and Weather:** world clocks, sunrise/sunset, 7-day forecast, hourly; **Open-Meteo** primary source, **wttr.in** fallback; city geocoding via Open-Meteo; shared location with Salat; Windows weather-location hook.
- **Focus timer** (`timer`): countdown with presets; **break timer** separate under `breaks`.
- **Clipboard** history; **Notes**; **To-Do** list (also exposed to the agent as `todo_manage`); **Shelf** / **Drop** file staging; **Screen Time** from boot to shutdown; **Links**; **Units** conversion; **System**; **Files**; **Doc Converter**; **QR** codes and **Wi-Fi sharing**; **Google Calendar** (`gcal`); **Mail**; **Salat**; **AI Coding** launcher; **Home**.
- **Doc Converter** (`docs`): inputs `.doc .docx .xls .xlsx .ppt .pptx .rtf .odt .txt .csv .html .htm`; outputs `pdf docx xlsx pptx rtf txt html odt csv`; **requires [LibreOffice](https://www.libreoffice.org/)** (`soffice.exe`, auto-detected under `Program Files`); conversion runs locally.
- **QR / Wi-Fi sharing:** QR codes for text/URLs and Wi-Fi network sharing ([QRCoder](https://github.com/codebude/QRCoder)).

### Breaks, water, meals

- **Break timer:** work/break cycle; break presets **2 / 5 / 10 / 15 min** in the UI; `BreakScheduler` allows any break length 1–120 min (default 5), work session default 25 min, reminder life 15 s, one reminder per work session, idle time not counted; reminders appear in the notch; break only runs after you start it.
- **Water:** daily target (default 2500 ml, min one glass = 250 ml), glass logging, per-day history.
- **Meals:** lunch and dinner times with reminders.
- **Routine watchdog** (`Ayn.Routine` + `RoutineWatchdogService`, wired by `RoutineWatchdogHost`): pure, testable logic producing prioritized `RoutineAlert`s; `RoutinePriority` `Info=10`, `Water=30`, `Meal=30`, `YouTube=35`, `Break=40`, `StandUp=45`, `Salat=50` (higher wins; `AynNudgeService` maps to notch `AynNudgePriority`); kinds `YouTubeWarning`/`YouTubeBreakPrompt`/`YouTubePersistent`, `StandUp`/`StandUpCountdown`, `Water`, `PrayerHeadsUp`, `PrayerAzan`, `Food`, `GymPrep`, `GymGo`; `RoutineSchedule` items anchored to a prayer or fixed time (`Breakfast 8:30`, `Lunch` = Zuhr+25, `Gym/Walk` = Asr+20 Prep 30 + `GymPrep`, `Dinner` = Isha+15; app-level `Lunch`/`Dinner` `AynExtrasConfig`); `RoutineWatchdogConfig` (`SittingGoalMinutes` 75→stand-up, `BreakCreditMinutes` 10, `BreakLengthMinutes` 10, `WaterIntervalMinutes` 50, `FastingMode`, `PrayerHeadsUpMinutes` 10, `AutoPauseMediaOnAzan`, `YouTube*` thresholds, `IdleThresholdMinutes` 3, sanitize clamps); `PrayerAzan` reminder + `RoutinePriority.Salat` + `AlertChime.Salat`; `PrayerMoment`; `IsYouTubeActive` (foreground browser + title); **routine status exposed to the agent as `routine_status`**; `RoutineWatchdogServiceTests`.
- **Salat** prayer times with per-day **Pending / Completed / Missed** log and **streak** count, reminders, and a prayer watchdog; see below.

### Salat times

Computed **on-device, no API**, from astronomy (`src/Ayn/Extras/AynSalatService.cs`): Julian day, solar mean longitude/anomaly, equation of time, declination, obliquity; solar noon `12 − longitude/15 − EoT`; hour-angle solution; sunrise/sunset at **−0.833°** altitude; Maghrib adjusted by latitude; **Asr** shadow **1 (Shafiʿi)** or **2 (Hanafi)**; daylight-fallback when no sunset solution; Windows/IANA time-zone resolution. Six entries per day: **Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha**.

**Calculation methods** (`MethodOptions`; angles are solar depression for Fajr/Isha in degrees; Isha `-1` = +1.5 h after Maghrib):

| Key | Label | Fajr | Isha | Notes |
|---|---|---|---|---|
| `KarachiHanafi` *(default)* | Karachi (Hanafi) | 18° | 18° | Hanafi Asr shadow 2; University of Islamic Sciences, Karachi convention |
| `Karachi` | Karachi (Shafi'i) | 18° | 17° | Shafiʿi Asr shadow 1 |
| `MWL` | Muslim World League | 18° | 17° | [Muslim World League](https://www.mwl.org) convention |
| `ISNA` | ISNA (North America) | 15° | 15° | [Islamic Society of North America](https://www.isna.net) convention |
| `Umm al-Qura` | Umm al-Qura | 18.5° | +1.5 h after Maghrib | [Umm al-Qura University, Makkah](https://www.ummulqura.org.sa) convention |
| `Egyptian` | Egyptian | 19.5° | 17.5° | Egyptian General Authority of Survey convention |

Location (latitude/longitude, city search via Open-Meteo geocoding, time zone) is user-set; location is shared with Weather. Per-day completion log and streak are stored locally (`SalatLogService`, `docs/screenshots/settings-salat.png`).

**References for prayer-time conventions:** [PrayTimes.org](https://praytimes.org) (calculation methods, angles, Asr madhabs, high-latitude rules); Jean Meeus, *Astronomical Algorithms* (solar position, equation of time); the MWL / ISNA / Karachi / Umm al-Qura / Egyptian conventions cited above. Ayn implements a simplified sun-position model and lists no external prayer-time library dependency; verify against your local mosque for exact times.

### System, power, and screentime

- **System tab:** CPU, RAM, disk; network speed; volume; power cell; **Now Playing**; live hardware telemetry (`SystemMonitorService`, exposed on the CLI as `Ayn.exe status`). *Telemetry here means local hardware readouts — nothing leaves the PC.*
- **Power cell:** AC vs. battery on the left; on the right **electricity used today and this month** and **cost** once you set a unit price in Settings. Usage counted **only while on AC power** (including charging laptops). (`WindowsBuddy.Services/PowerUsage.cs`)
- **Electricity is an estimate:** `average watts × time on AC`; average watts default **120 W** (clamp 10–2000 W), **price per kWh** default 0; **not a meter reading**; cost uses your entered unit price; no smart-meter integration. Battery discharge/charge itself is not added.
- **Screen time** from boot to shutdown; **power usage** reports (`PowerUsageReportTests`, `PowerUsageTests`).
- **SMS:** no SMS or Phone Link integration; cannot show or reply to text messages.

---

## Download and install

**Requirements:** Windows 10 (x64, build 19041+) or Windows 11 (x64). The MSI is **self-contained** (.NET 8 runtime inside; no separate .NET install needed). Optional extras: **LibreOffice** for Doc Converter; a **Gmail App Password** for mail; a **secret iCal link** for calendar; a downloaded **GGUF model** for local AI; for optional GPU AI runtimes, a compatible NVIDIA driver (CUDA 12.4 needs driver ≥ **527.41**) or Vulkan-capable GPU.

1. **Installer (recommended):** [**Download `Ayn-Setup-v2.1.1.msi`**](https://github.com/salahuddinselim/Ayn/releases/download/v2.1.1/Ayn-Setup-v2.1.1.msi) · [all releases](https://github.com/salahuddinselim/Ayn/releases) · [latest](https://github.com/salahuddinselim/Ayn/releases/latest)
2. Double-click. Ayn installs **for your Windows user** into `%LOCALAPPDATA%\SabrWare\Ayn` (**no administrator rights needed**), with a **Start Menu** entry (`SabrWare\Ayn`) and an optional **desktop shortcut**; per-user WiX `Scope="perUser"`, `MajorUpgrade` with stable `UpgradeCode` `8C7A1E42-6D93-4F1B-9A87-2E5C4B1D0F63`, `AllowSameVersionUpgrades`.
3. First launch opens the **setup wizard**. Finish it, or press **Skip** and set everything up later in **Settings**.
4. **Uninstall** from Windows Settings → Apps, or `msiexec /x <ProductCode> /qn`. User data in `%LOCALAPPDATA%\Ayn` is not removed automatically.

> The installer is about **158 MiB (~166 MB)** and is a **GitHub Release asset**; the repository does **not** store the binary. Local `releases/` output and `AynSetup/app/` payload are git-ignored. See `2.1.1.md` and `docs/FINAL-REPORT-2.1.1.md` for install/uninstall verification notes.

A portable `Ayn.exe install` CLI verb also installs to `%LocalAppData%\Ayn` (`Program.cs`).

---

## Requirements

| | |
|---|---|
| OS | Windows 10 (x64, build 19041+) or Windows 11 (x64) |
| Runtime | .NET 8 (`net8.0-windows10.0.19041.0`); self-contained in MSI; **.NET 8 SDK 8.0.4xx** to build |
| Build tools | Visual Studio 2022 17.8+ or `dotnet` CLI; **PowerShell**; **WiX Toolset v4** CLI (`wix`) for installer rebuild |
| AI (optional) | bundled llama.cpp CPU runtime (in repo/app); any GGUF chat model; ~8 GB RAM minimum for small models; optional CUDA 12.4 / Vulkan GPU runtime |
| Mail (optional) | Gmail + **App Password** (16 chars, 2-Step Verification on); IMAP/SMTP `imap.gmail.com:993` / `smtp.gmail.com:587` |
| Calendar (optional) | private **secret iCal `.ics`** address |
| Converter (optional) | **LibreOffice** installed |
| Network (optional) | internet only for weather, model/runtime downloads, Gmail/calendar sync; **core app and offline tools work without network** |

---

## Local AI chat and voice (llama.cpp)

Ayn runs its **own local model runtime**. No cloud AI, no API keys, no account.

### Model runtime (llama.cpp)

- **Runtime:** [llama.cpp](https://github.com/ggml-org/llama.cpp) server `llama-server.exe`, pinned release **`b12927`** (`RuntimePackages.Release`, `tools/fetch-llama-runtime.ps1`).
- **Bundled CPU build** shipped inside the app folder `runtime\llama.cpp` (`src/Ayn/runtime/llama.cpp`; `Ayn.csproj` copies it; **git-ignored except `LICENSE*`**, ~64 MB). Nothing else to install.
- **Fetch on a new machine / refresh:** `powershell -ExecutionPolicy Bypass -File tools\fetch-llama-runtime.ps1` — downloads `llama-b12927-bin-win-cpu-x64.zip` from `https://github.com/ggml-org/llama.cpp/releases/download/b12927/...` and **verifies pinned SHA-256** `b69818710c098cb5bc8ea523916e9ea655d7247c1bd16a37853af6f81d5e018d`, discarding on mismatch; then rebuild.
- **Optional GPU backends** (`Ayn.Agent.Inference.RuntimeBackend`: `Cpu`, `Cuda`, `Vulkan`; `BackendSelector`, `GpuDetection`, `RuntimePackageInstaller`, `ModelConsent`, in-app **AI Models** settings, `docs/screenshots/onboarding-ai-model.png`): **CPU ships with Ayn; CUDA and Vulkan are downloaded only with consent**, from the same llama.cpp `b12927` release, each archive pinned by URL + size + SHA-256:
  - CUDA 12.4 server `llama-b12927-bin-win-cuda-12.4-x64.zip` + `cudart-llama-bin-win-cuda-12.4-x64.zip`; minimum NVIDIA driver **527.41**;
  - Vulkan `llama-b12927-bin-win-vulkan-x64.zip`.
  CPU is always the fallback; model load and memory are checked; runtime runs as a separate process (`KillOnCloseJob` ties it to app lifetime).
- **Process isolation & safety:** Ayn starts `llama-server` on **`127.0.0.1`, a free ephemeral port**, never reachable from the network; separate process; on crash Ayn keeps running and **Retry** restarts it; if something is missing the chat names the specific step (runtime files, model, free memory, retry); `runtime-packages/`, `*.staging-*`, `*.zip` ignored. Model install checks allow-listed download hosts only (`huggingface.co`, `hf.co`, `github.com`, `githubusercontent.com`), expected **size + SHA-256**, path rules (`ModelPathRules`), safe extraction (`ModelInstaller`, `ModelImporter`), explicit consent.
- **Provider abstraction:** `IInferenceProvider`; `LlamaCppInferenceProvider`; `RuntimeInferenceProvider`; `Ayn.Agent.AynAgentService` (streaming `StreamChatAsync`, tool-call rounds `MaxToolRounds=4`, plan mode, goal, `[interrupted]` recovery); `ChatController`; `ChatStore` + `AynSessionStore` in **local SQLite** (`Microsoft.Data.Sqlite`); history compaction; local chat history not masked (it's your data); context passed to the model is sanitized (`SensitiveDataGate`).

### Chat models (GGUF)

Models are **[GGUF](https://github.com/ggml-org/ggml/blob/master/docs/gguf.md)** files kept in `%LOCALAPPDATA%\Ayn\models`. Download from **AI Models** in Settings; only files from Ayn's models folder are loaded; you can also **import** your own GGUF (`ModelImporter`) or add one from allow-listed hosts. **Nothing is trained or uploaded.**

Built-in catalog (`AiModelCatalog`, `SpeechCatalog`; size + SHA-256 from upstream **Hugging Face** metadata; download accepted only when both match; `Recommend()` picks by RAM; `IsDownloaded` checks size; `VerifyInstalledAsync` checksums):

| Model | File | Size | Tier | Upstream (license at source) |
|---|---|---|---|---|
| **Qwen2.5 1.5B Instruct** *(recommended)* `Q4_K_M` | `qwen2.5-1.5b-instruct-q4_k_m.gguf` | ~1.12 GB (1,117,320,736 B) | CPU, 8–16 GB RAM | [Qwen/Qwen2.5-1.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF) · [Qwen](https://huggingface.co/Qwen) |
| **Qwen2.5 0.5B Instruct** *(smallest)* `Q4_K_M` | `qwen2.5-0.5b-instruct-q4_k_m.gguf` | ~491 MB (491,400,032 B) | CPU, 8 GB RAM | [Qwen/Qwen2.5-0.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) |
| **Gemma 3 1B Instruct** *(lightest)* `Q4_K_M` | `gemma-3-1b-it-Q4_K_M.gguf` | ~806 MB (806,058,272 B) | CPU, 8 GB RAM | [unsloth/gemma-3-1b-it-GGUF](https://huggingface.co/unsloth/gemma-3-1b-it-GGUF) · [Google Gemma](https://huggingface.co/google) |
| **Qwen2.5 3B Instruct** *(more capable)* `Q4_K_M` | `qwen2.5-3b-instruct-q4_k_m.gguf` | ~2.10 GB (2,104,932,768 B) | CPU, 16 GB RAM; ~3 GB free; slower on CPU | [Qwen/Qwen2.5-3B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-3B-Instruct-GGUF) |
| **Whisper tiny** *(speech→text)* | `ggml-tiny.bin` | ~74 MB, multilingual | speech, not chat | [ggerganov/whisper.cpp](https://huggingface.co/ggerganov/whisper.cpp) · [whisper.cpp](https://github.com/ggml-org/whisper.cpp) |

Hardware recommendation (`AiModelCatalog.Recommend`): < 8 GB RAM → Qwen2.5 0.5B; 8–16 GB → Qwen2.5 1.5B; ≥ 16 GB → Qwen2.5 3B. Model authors' own licenses apply; check the upstream repo. No model weights are committed to this repository.

### Voice

- **Push-to-talk:** `Alt + V`, or the notch microphone. **Spoken replies are on for voice, not for typed chat**; on battery Ayn uses the system voice.
- **Speech→text:** [Whisper.net](https://github.com/sandrohanea/whisper.net) 1.9.0 + `Whisper.net.Runtime` → [whisper.cpp](https://github.com/ggml-org/whisper.cpp); **Whisper tiny** `ggml-tiny.bin` (~74 MB, multilingual); `SpeechPipeline`; `SystemSpeechFallback`. Windows `System.Speech` recognition is the fallback (`SystemSpeechFallback`, `SpeechPipeline`); `NAudio` for audio capture/playback.
- **Text→speech:** [KokoroSharp.CPU](https://github.com/Lyrcaxis/KokoroSharp) 0.8.4 → [Kokoro](https://github.com/hexgrad/kokoro) **82M ONNX** model, voice `af_heart`, `SpeakFast`, lazily loaded; **ONNX Runtime**; on AC power Kokoro, **on battery `System.Speech` fallback** (`KokoroCpuVoice`, `IAynVoice`); `VoiceEnabled`.
- **Deterministic commands run before the model** (`VoiceCommandParser`, pure, unit-tested; work **without any model**):
  - `open|show|go to|take me to [the|my] salat|prayer(s)|mail|email|calendar|break(s)|water|hydration|system|power|home` → open page (`salat`, `mail`, `calendar`, `breaks`, `system`, `home`)
  - `drank|drink|log|add|had a glass [of water]` / `log water` → log **250 ml**; `… N ml|milliliters|millilitres` → log N ml
  - `start [a] break [for N min|mins|minutes]` → start break (default **5**, clamp 1–120)
  - `skip [the|my] break` → skip break
  Voice pipeline (`VoiceAssistant`, `VoiceController`, `VoiceCommandRunner`, `VoiceLog`) plus **grounded LLM tools** when a model is loaded; morning briefing etc. **Voice commands that only open tabs / log water / breaks work without a model.**
- **Voice tools** also `todo`, `notes`, `salat`, `weather`, `screentime`, `mail`, `calendar`, `morning briefing`, etc.; spoken aliases include `namaz`/`salah`. Exact behavior in `AssistantTools` / `AynAgentHost`.

### Grounded tools and safety

When a local model is loaded, the agent may call **only registered tools** with JSON schemas (`AynToolRegistry`, `ToolCallParser`, `SandboxCommandValidator`, `SafeProcessRunner`, `SensitiveDataGate`, `SecretStore`); max tool rounds; `finish`. **No hidden system access; no secrets in context; clipboard content is masked** (`clipboard_search` returns metadata only, `[masked clipboard content]`); tool results are sanitized. Registered tools (`AynAgentHost.RegisterTools`, `AynPersonalTools`, `AssistantTools`; see `src/Ayn.Tests/ZeroOAuthIntegrationTests.cs`):

| Tool | Purpose |
|---|---|
| `todo_manage` | add / list local to-dos |
| `notes_capture` / `notes_search` | append / search local `notes.md` (sanitized) |
| `clipboard_search` | clipboard metadata only; masked content never exposed |
| `routine_status` | routine watchdog gauges |
| `system_stats` | non-sensitive system stats (`cpuOnly`, memory, processor count) |
| `get_unread_emails` | latest unread Gmail (sender, subject, time, snippet; limit 1–25; offline cache) |
| `summarize_inbox` | bulleted briefing of unread mail + action items (local model; no secrets) |
| `get_today_calendar_events` / `get_upcoming_calendar_events` | today / next N days (1–30) from private iCal |
| `get_morning_briefing` | calendar + unread mail + to-dos + next Salat + weather in one card |
| `powershell_sandbox` | **read-only** PowerShell; `SandboxCommandValidator` allow-list; **explicit notch approval** (`ApprovalGate`); `SafeProcessRunner` 5 s timeout; output sanitized; rejected otherwise |

**Personal tools** (`AynPersonalTools`, `WidgetOnlyTool`, etc.) are local UI/state operations, not network. Nothing in the tool layer can exfiltrate vault secrets, keys, or full clipboard, and no tool can modify system files or run arbitrary commands; `powershell_sandbox` is the only command execution and it is read-only + approved + allow-listed. Models' own licenses and behavior are upstream's; **local inference does not make model outputs guaranteed correct** — verify important facts.

---

## Mail, calendar, and privacy-safe integrations

### Gmail without OAuth (App Password)

- **`GmailImapService`** (MailKit IMAP + SMTP; MimeKit): IMAP `imap.gmail.com:993`, SMTP `smtp.gmail.com:587`, **16-character App Password**, latest **25** INBOX headers, unread-first search, **5-minute polling** (gated by privacy permission toggle `PersonalIntegrations`), **Sync Now**, offline **`mail-cache.json`** fallback, optional **SMTP send**, `GmailRules`, `MailOverview`, `MailCalendarAlerts`, **10-minute pre-meeting alert** (notch banner + edge-light pulse), **Summarize Unread with AI**.
- Setup: enable **2-Step Verification**, create an **App Password**, enter address + app password. Help: <https://support.google.com/accounts/answer/185833>. (Ayn does not use Google OAuth for this path; no OAuth tokens for Gmail.)
- Credentials stored **DPAPI-encrypted** (`ProtectedData`, `DataProtectionScope.CurrentUser`) in **`%LOCALAPPDATA%\Ayn\vault.dat`** (`CredentialVaultService`); **never logged**, never written to settings, `.env`, `*.key`, `*.pfx`, `*.snk`, `secrets.json`, `*.secret`, `*.bak`, `*.dmp` are git-ignored; never committed. **Nothing goes to an Ayn server.**
- `GoogleAuth.cs` / `GoogleData.cs` contain an optional **OAuth 2.0 + PKCE loopback** helper (`accounts.google.com/o/oauth2/v2/auth`, `oauth2.googleapis.com/token`, no client secret, refresh token **DPAPI-encrypted locally**, nothing sent to Ayn) for Google API use; **the shipping Mail and Calendar tools use zero-OAuth paths** (App Password + secret iCal).

### Calendar without OAuth

- **`GoogleIcsCalendarService`** + **[Ical.Net](https://github.com/ical-org/ical.net)** 5.2.4: fetch **private secret iCal `.ics`** address (Google Calendar → Settings → "Secret address in iCal format"; <https://support.google.com/calendar/answer/37648>), **15 s `HttpClient`** fetch, **RRULE recurrence expansion**, **`calendar-cache.json`** offline cache, `CalendarReminderRules` **10-minute alert**, **Today / Next 7 Days**, `GoogleCalendarTool` (`gcal`), `CalendarFeed`, `CalendarService`, `MailCalendarAlerts`. No sign-in. URL DPAPI-encrypted in the vault. **No OAuth needed.**
- **Local calendar** (`calendar` tool, `CalendarService`) separate from Google; `docs/screenshots/...`.
- **Mail** tool (`mail`) renders cached snapshot immediately; `Summarize Unread` uses local AI; grounded `get_unread_emails` etc. for chat/voice.

**Privacy notes:** optional **Privacy permission** toggles for Gmail/calendar polling; offline caches are local; secrets never leave the vault; **`Clear data`** queue; `SecretStore`; `SensitiveDataGate`; `SafeProcessRunner`; no analytics; **no telemetry leaves the machine**; `AYN_DATA_DIR` can sandbox data for tests.

**References:** [Gmail App Passwords](https://support.google.com/accounts/answer/185833) · [Google Calendar iCal](https://support.google.com/calendar/answer/37648) · [MailKit](https://github.com/jstedfast/MailKit) · [MimeKit](https://github.com/jstedfast/MimeKit) · [Ical.Net](https://github.com/ical-org/ical.net) · [DPAPI `ProtectedData`](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection) · [Windows SMTC](https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/system-media-transport-controls).

---

## Salat times

See [Salat times](#salat-times) above for methods and references. Reminders integrate with notifications, alert chimes, `RoutineWatchdogService`, `AynNudgeService`, and grounded `get_morning_briefing` / `next salat`. Per-day Pending/Completed/Missed + streak; `Ayn.Salat` tests (`Pass3SalatPanelTests`, `Step3SalatLogTests`, `NotchAlertRoutingTests`, `NotchOpenTriggerTests`).

---

## Breaks, water, meals, and the routine watchdog

`Ayn.Routine` is pure, testable logic (`RoutineModels`, `RoutineWatchdogService`, `RoutineWatchdogServiceTests`); `WindowsBuddy.Extras.BreakScheduler`; `WindowsBuddy.Tools.Timer.*` (`TimerService`, `HydrationService`, `SalatLogService`, `TimerTool`); `AynNudgeService`; `BreakScheduler` constants `MinBreakMinutes=1`, `MaxBreakMinutes=120`, `DefaultBreakMinutes=5`, `ReminderLife=15s`, work default `25 min`; UI presets 2/5/10/15; `HydrationService` `DefaultTargetMl=2500`, `GlassMl=250`, `KeepDays=60`, `TargetMl` min one glass; `GlassMl=250` also for voice `log a glass`. Notifications tappable; `ActivityType`, `PillActivityArbiter`, `NotchOpenTriggerRules`, `AlertChimes`; `NotchAlertRoutingTests`, `NotchOpenTriggerTests`, `NotificationRoutingTests`, `Pass5FBreakTests`, `Pass7BreakPanelTests`, `Pass8SkipBreakTests`, `Step2HydrationTests`, `Step4CalendarMailTests`, `Step1GmailTests`. See `docs/PLAN-WIDGET-AND-AI-ALERTS.md`.

---

## Privacy and security

- **Local-first:** everything stored on your PC; no Ayn server; no account; no telemetry; no cloud AI; **offline tools work with no network**. Only optional outbound calls: weather (Open-Meteo / wttr.in), model + GPU-runtime downloads (pinned + hashed + allow-listed + consented), Gmail IMAP/SMTP, secret-iCal fetch, optional OAuth (above).
- **Secrets:** DPAPI `CurrentUser` + per-install entropy; `vault.dat`; never logged; secrets never committed; `.gitignore` blocks `.env`, `*.key`, `*.pfx`, `*.p12`, `*.snk`, `secrets.json`, `*.secret`, `*.bak`, `*.dmp`, `*.tmp`; `bin/`, `obj/`, `publish/`, `AynSetup/app/`, `releases/`, `AynJit/`, `AppData/`, `runtime-packages/`, `src/Ayn/runtime/llama.cpp/*` (licenses kept), `docs/qa-evidence/`, `docs/ui-audit/`, `reference/`, `e2e_results.log`.
- **Agent safety:** read-only allow-listed sandbox + explicit approval; `SandboxCommandValidator`; `SafeProcessRunner` (timeout, no shell); `SensitiveDataGate`; masked clipboard; `notes` sanitized; no secrets in model context; local SQLite history is your data and never masked for *you*, but sanitized before model use; `docs/archive-ollama-era/CHAT-SECURITY-REVIEW.md`, `docs/QA_AUDIT_REPORT.md`, `docs/FINAL-REPORT-2.1.1.md`, `docs/SPRINT3-QA-PERF-REPORT.md`, `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `2.1.1.md`.
- **Installer:** per-user; `%LOCALAPPDATA%\SabrWare\Ayn`; no admin; stable `UpgradeCode`; major upgrade; `ARPPRODUCTICON`; `Product.wxs`; `Files.wxs` generated; `Scope="perUser"`.
- **Data dir override for testing:** `AYN_DATA_DIR` (legacy `WINDOWSBUDDY_DATA_DIR`); sandboxed `…_qa<hash>` instance; legacy `WindowsBuddy` folder fallback (`AppPaths`); `UseLegacyFolderForThisSession`.
- **Known security notes in docs:** see `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `2.1.1.md` (e.g. historical hard-coded agent-bridge port `48912` in the removed Ollama/agent-bridge era; current tree removed `src/Ayn/Extras/AgentBridge/`; docs archived to `docs/archive-ollama-era/`; "edge light off on this Windows build"; QA-headless caveats; historical `%LOCALAPPDATA%\Ayn` vs install `%LOCALAPPDATA%\SabrWare\Ayn` distinction; known limits below). Treat docs as dated snapshots; code is source of truth.

---

## Where Ayn stores data

- **Install folder (app):** `%LOCALAPPDATA%\SabrWare\Ayn` (MSI; no admin). Portable `Ayn.exe install` → `%LocalAppData%\Ayn`.
- **Data folder:** `%LOCALAPPDATA%\Ayn` (`AppPaths`, folder `Ayn`, legacy `WindowsBuddy`, override `AYN_DATA_DIR`, legacy `WINDOWSBUDDY_DATA_DIR`, `AYN_DATA_DIR\Local\…` when sandboxed, `OpenableDataDir`).
- Contents include: `models\` (GGUF + `ggml-tiny.bin`), `vault.dat` (DPAPI), `mail-cache.json`, `calendar-cache.json`, `notes.md`, `todo` data, `notes`, `settings` (`settings\`, modules), `LocalAppData` state, `chat` SQLite (`AynSessionStore`, `ChatStore`), session store DB, `notch`/theme config, `runtime\llama.cpp` app-side (in install folder; data models under data folder), `docs/...` no. **Nothing here is in the git repo.** `AppData/` ignored in repo; `AYN_DATA_DIR` for QA.
- **Logs / evidence:** local only; `e2e_results.log` ignored; `docs/qa-evidence/`, `docs/ui-audit/` ignored; `*.dmp`, `*.bak`, `*.tmp` ignored.

---

## Command line

`Ayn.exe [command] [options]` (`src/Ayn/WindowsBuddy/Program.cs`, "Ayn CLI v1.0"):

```
capsule / buddy     Launch the Ayn notch (default)
taskbar / studio    Open Taskbar Studio customization window
ui                  Launch the Ayn notch
apply [themePath]   Apply theme (e.g. themes/minimal)
reset               Restore previous desktop configuration
status              Show live hardware telemetry & active theme
verify [themePath]  Validate theme schema & assets without applying
install             Install Ayn to %LocalAppData%\Ayn
```

Built-in QA verbs used in reports (`docs/*QA*`, `2.1.1.md`): `onboarding-qa`, `theme-contrast-qa`, `theme-qa`, `settings-qa`, `settings-hover-qa`, `settings-nav-qa`, `defaults-qa`, etc. `capsule` also supported (`Ayn.exe capsule`). `AYN_DATA_DIR` / `WINDOWSBUDDY_DATA_DIR` sandbox data. See `docs/SPRINT3-QA-PERF-REPORT.md`, `docs/QA_AUDIT_REPORT.md`, `docs/MANUAL-TEST-REPORT-2026-11-30.md`.

---

## Repository layout

```text
Ayn/
├── README.md                    This file
├── LICENSE                      MIT, Copyright (c) 2026 SabrWare
├── Ayn.sln                      Solution: src + tests, build & test from repo root
├── 2.1.1.md                     Ayn 2.1.1 verification + zero-OAuth integration report
├── .gitignore                   secrets, bin/obj, releases/, AynSetup/app, runtime, reference, …
├── assets/                      Brand assets (assets/brand, symbols, renders; build lockup script)
├── docs/                        QA/release reports, PLAN-WIDGET-AND-AI-ALERTS, screenshots, archive-ollama-era/
│   ├── screenshots/             Images used in this README + theme/panel QA shots
│   └── archive-ollama-era/      Archived docs from removed Ollama-era agent bridge / chat pipeline
├── reference/                   Local reference material (git-ignored; e.g. reference/taby)
├── releases/                    Local MSI output (git-ignored; binaries via GitHub Releases)
├── AynSetup/                    Installer payload folder (AynSetup/app git-ignored; built by publish + robocopy)
├── tools/
│   └── fetch-llama-runtime.ps1  Fetch pinned llama.cpp b12927 CPU runtime + verify SHA-256
├── src/
│   ├── Ayn/                     WPF app + WindowsBuddy.* (notch, Home, tools, services, settings, onboarding, extras, assets, fonts, runtime\llama.cpp)
│   ├── Ayn.Agent/               Chat agent (AynAgentService, ChatController, ChatStore, AynSessionStore), llama.cpp runtime manager, IInferenceProvider, model install/import, sandbox, SQLite, Kokoro TTS
│   ├── Ayn.Routine/             Break, water, meal, salat routine logic + routine watchdog (pure)
│   ├── Ayn.Installer/           WiX v4 source (Product.wxs, Files.wxs generated, generate-files.ps1)
│   ├── Ayn.Tests/               xUnit tests for application (net8.0-windows…)
│   └── Ayn.UiTests/             FlaUI.UIA3 UI tests (run against installed app; xUnit)
├── tests/
│   ├── Ayn.Agent.Tests/         xUnit tests for Ayn.Agent (incl. inference runtime, model installer/importer, backend)
│   └── Ayn.Routine.Tests/       xUnit tests for Ayn.Routine
└── src/Ayn/runtime/llama.cpp/   Bundled llama.cpp b12927 CPU binaries (git-ignored; LICENSE* kept)
```

Solution projects: `src/Ayn`, `src/Ayn.Agent`, `src/Ayn.Routine`, `src/Ayn.Installer`, `src/Ayn.Tests`, `src/Ayn.UiTests`, `tests/Ayn.Agent.Tests`, `tests/Ayn.Routine.Tests` (see `Ayn.sln`). `Ayn.Agent` targets `net8.0`; app targets `net8.0-windows10.0.19041.0` with WPF + WinForms interop, `AllowUnsafeBlocks`, `System.Management`, `System.Drawing.Common`, `System.Speech`, etc. `RootNamespace` empty on `Ayn`, `WindowsBuddy.*` namespaces; `Ayn.Agent` root `Ayn.Agent`. See `src/Ayn/Ayn.csproj`, `src/Ayn.Agent/Ayn.Agent.csproj`, `src/Ayn.Routine/Ayn.Routine.csproj`.

**Git state:** repo root is this folder; remote `origin https://github.com/salahuddinselim/Ayn.git`, branch `main`; no submodules; `reference/`, `releases/`, `AynSetup/app`, `src/Ayn/runtime/llama.cpp/*` (except licenses), `docs/qa-evidence`, `docs/ui-audit`, `e2e_results.log`, secrets, `bin/obj`, `*.zip`, `*.staging-*`, `runtime-packages/`, `AynJit`, `AppData`, `*.bak`, `*.dmp`, `*.tmp` ignored; `docs/archive-ollama-era/` and `tools/` tracked; `2.1.1.md` tracked; `releases/` not tracked; no `CONTRIBUTING.md`/`CODE_OF_CONDUCT` in tree (see Contributing).

---

## Build and test

Windows, **.NET 8 SDK** (8.0.4xx), PowerShell. From repository root. WPF/WinForms require Windows; no cross-platform build.

```powershell
# one-time on a fresh checkout / new machine: fetch pinned llama.cpp CPU runtime (SHA-256 verified)
powershell -ExecutionPolicy Bypass -File tools\fetch-llama-runtime.ps1

dotnet restore Ayn.sln
dotnet build  Ayn.sln -c Release
dotnet test   Ayn.sln -c Release
```

- `dotnet test` runs `src/Ayn.Tests`, `src/Ayn.UiTests`, `tests/Ayn.Agent.Tests`, `tests/Ayn.Routine.Tests` (**xUnit**; `Microsoft.NET.Test.Sdk`; `xunit.runner.visualstudio`; `FlaUI.UIA3`; `coverlet.collector` in UI tests). **`Ayn.Tests` is part of `Ayn.sln`.**
- **UI tests** (`Ayn.UiTests`) launch the **installed `Ayn.exe`**; **install the app first**; settings QA verbs need an interactive/non-headless session (see `docs/SPRINT3-QA-PERF-REPORT.md`, `2.1.1.md` known headless issues; **historical note in `2.1.1.md` about agent-bridge port 48912** applies to removed code; `docs/archive-ollama-era/`).
- **Bundled runtime:** build/installer require `src\Ayn\runtime\llama.cpp` to exist; it is git-ignored; run `tools\fetch-llama-runtime.ps1`. GPU runtime packages are downloaded at runtime with consent, not committed.
- **Verified on this machine** (Windows, .NET SDK **8.0.428**, Release): `dotnet test Ayn.sln -c Release` → **Passed: 453, Failed: 0, Skipped: 0** (`Ayn.Routine.Tests` 9, `Ayn.Tests` 294, `Ayn.Agent.Tests` 147, `Ayn.UiTests` 3). Prior recorded run in `2.1.1.md`: 125 passed (older tree; `src/Ayn.Tests` added to solution; counts change with tree). `docs/FINAL-REPORT-2.1.1.md`, `docs/SPRINT3-QA-PERF-REPORT.md`, `docs/QA_AUDIT_REPORT.md`, `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `docs/MANUAL-TEST-REPORT-2026-11-30.md` contain detailed QA; some documented known issues (e.g. edge light, headless QA, historical port notes) are not regressions.
- **Suppress known warnings** as needed (pre-existing `CA1416`, `NU1603` noted in `2.1.1.md`); no errors on verified build.

### Build outputs

- App: `src/Ayn/bin/<Config>/net8.0-windows10.0.19041.0/` (`Ayn.exe`, `Ayn.dll`, runtime `runtime\llama.cpp`, embedded assets/fonts/emoji).
- Libraries: `src/Ayn.Agent/bin/<Config>/net8.0/`, `src/Ayn.Routine/...`.
- Publish (self-contained win-x64): `dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64 --self-contained true -o <dir>`.
- `bin/`, `obj/`, `publish/`, `AynSetup/app/`, `releases/`, `*.zip`, `runtime-packages/`, `*.staging-*`, `AynJit/` ignored.

---

## Rebuild the installer

Requires **.NET 8 SDK**, **Windows**, **WiX Toolset v4** CLI (`wix`, schema `http://wixtoolset.org/schemas/v4/wxs`), PowerShell. `src/Ayn.Installer` (`Product.wxs`, `Files.wxs`, `generate-files.ps1`; **WiX v4** `<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">`, `<Package Scope="perUser">`, `<MajorUpgrade>`, `<MediaTemplate EmbedCab="yes">`, `<Feature>`, `ARPPRODUCTICON`, `Icon`, `Shortcut`, `RegistryValue` HKCU/HKMU, `UpgradeCode 8C7A1E42-6D93-4F1B-9A87-2E5C4B1D0F63`, `Version 2.1.1.0`, `Manufacturer SabrWare`, `Name Ayn`).

```powershell
# 1. build + test first
dotnet test Ayn.sln -c Release

# 2. self-contained publish
dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64 --self-contained true -o C:\AynBuild\app

# 3. stage payload (AynSetup/app is git-ignored)
New-Item -ItemType Directory -Force AynSetup\app | Out-Null
robocopy C:\AynBuild\app AynSetup\app /MIR

# 4. regenerate Files.wxs from payload (script hardcodes this repo's AynSetup\app path; adjust if you moved it)
powershell -ExecutionPolicy Bypass -File src\Ayn.Installer\generate-files.ps1

# 5. build MSI (adjust output dir; keep only final MSI in local releases/, not git)
New-Item -ItemType Directory -Force releases | Out-Null
wix build src\Ayn.Installer\Product.wxs src\Ayn.Installer\Files.wxs -arch x64 -o releases\Ayn-Setup-v2.1.1.msi
```

`generate-files.ps1` currently reads `C:\Users\User\Desktop\Ayn\Ayn\AynSetup\app` and writes `src\Ayn.Installer\Files.wxs`; `Product.wxs` references `src\Ayn\Assets\AynAppIcon.ico`. **Keep only the final MSI in local `releases/`, copy only after tests pass and a clean reinstall works; publish MSI to GitHub Releases, not git.** `src\Ayn.Installer\generate-files.ps1`; `AynSetup/app` payload git-ignored. `docs/FINAL-REPORT-2.1.1.md`, `2.1.1.md` (installer verification, `UpgradeCode`, `msiexec`, size, known packaging notes incl. historical duplicate registrations on older builds / stable ProductCode guidance; current `MajorUpgrade` + stable `UpgradeCode`). **The MSI in local `releases/` (`Ayn-Setup-v2.1.1.msi`) is a build artifact and is not pushed.**

**Uninstall / reinstall testing** (`2.1.1.md`, `docs/FINAL-REPORT-2.1.1.md`): `msiexec /x … /qn`, verify zero registrations, `%LOCALAPPDATA%\SabrWare\Ayn`, `Ayn.exe` version, `Ayn.exe capsule`, backup data dir, clean reinstall. Not required for pushing source.

---

## Documentation in this repository

### Release / QA / status (`docs/`, root)

- [`2.1.1.md`](2.1.1.md) — Ayn **2.1.1** verification + **zero-OAuth** Gmail/Calendar + voice/LLM report; install/uninstall; build/test; QA verbs; logo source; known issues; **remote**; historical notes (agent bridge port 48912 in removed code; edge light; etc.)
- [`docs/FINAL-REPORT-2.1.1.md`](docs/FINAL-REPORT-2.1.1.md) — final sprint report
- [`docs/RELEASE-NOTES-2.1.1-sprint3.md`](docs/RELEASE-NOTES-2.1.1-sprint3.md) — Sprint 3 release notes (product-code, QA, docs, known issues; EULA v2.0; edge light; dead `ConnectorKit.OpenUrl`; autostart copy; untested resize/scaling/multi-monitor/etc.; current tree may differ)
- [`docs/SPRINT3-QA-PERF-REPORT.md`](docs/SPRINT3-QA-PERF-REPORT.md) — Sprint 3 QA + performance
- [`docs/QA_AUDIT_REPORT.md`](docs/QA_AUDIT_REPORT.md) — QA audit
- [`docs/MANUAL-TEST-REPORT-2026-11-30.md`](docs/MANUAL-TEST-REPORT-2026-11-30.md) — manual test report
- [`docs/PLAN-WIDGET-AND-AI-ALERTS.md`](docs/PLAN-WIDGET-AND-AI-ALERTS.md) — widget + AI alerts plan
- [`docs/archive-ollama-era/`](docs/archive-ollama-era/) — **archived** pre-removal docs (+ its own `README.md`): `AI-AGENT-AUDIT`, `AI-AGENT-LIFECYCLE`, `AI-CHAT-ARCHITECTURE`, `AI-CHAT-PROPOSAL`, `APP-CHECK-2026-11-29`, `CHAT-MVP-TEST-REPORT`, `CHAT-PERFORMANCE-REPORT`, `CHAT-SECURITY-REVIEW`, `PHASE0-AUDIT`, `PHASE2-NETWORK-AUDIT`, `PRODUCT-REALITY`, `QA-REPORT-2026-11-30`, `SPRINT-4-RELEASE-REPORT` (Ollama-era / removed agent-bridge docs; **not current architecture**; `OllamaLlm` removed; `Ayn.Agent` now llama.cpp-only)
- [`docs/screenshots/`](docs/screenshots/) — images + `panels/` theme QA + `theme-qa*.log`

**In-repo code references for claims above:** `src/Ayn/Ayn.csproj`, `src/Ayn.Agent/Ayn.Agent.csproj`, `src/Ayn.Routine/Ayn.Routine.csproj`, `src/Ayn.Installer/{Product.wxs,Files.wxs,generate-files.ps1}`, `src/Ayn.Tests`, `src/Ayn.UiTests`, `tests/Ayn.Agent.Tests`, `tests/Ayn.Routine.Tests`, `src/Ayn/WindowsBuddy.Tools/ToolRegistry.cs`, `src/Ayn/WindowsBuddy.BuddyCapsule.Theme/ThemeIdRules.cs`, `src/Ayn/Extras/AynSalatService.cs`, `src/Ayn/Extras/AiModels/{AiModelManager,VoiceCommands,VoiceAssistant,VoiceController,SpeechPipeline,SystemSpeechFallback,AssistantTools,AppInference,ModelDownloads,VoiceCommandRunner,VoiceLog}.cs`, `src/Ayn/Extras/{AynAgentHost,AynPersonalTools,CredentialVaultService,GmailImapService,GoogleIcsCalendarService,GoogleAuth,GoogleData,MailTool,MailCalendarAlerts,GmailRules,MailOverview,GoogleCalendarTool,CalendarFeed,SecretStore,SafeProcessRunner,DocConvertTool,QrWifiTool,TodoTool,BreakScheduler,AynSalatService}.cs`, `src/Ayn/WindowsBuddy.Tools.Timer/*` (`HydrationService`, `SalatLogService`, `TimerService`, `TimerTool`), `src/Ayn/WindowsBuddy.Tools.Calendar/CalendarService.cs`, `src/Ayn/WindowsBuddy.Services/{PowerUsage,AppPaths,SystemMonitorService}.cs`, `src/Ayn/WindowsBuddy.Tools.Weather/*`, `src/Ayn.Agent/Inference/*`, `src/Ayn.Agent/Models/*`, `src/Ayn.Agent/{AynAgentService,ChatController,ChatStore,AynSessionStore,SandboxCommandValidator,LazyService,AynAgentTypes}.cs` (`AynMessage`, `ToolCall`, `SensitiveDataGate`, `AynToolRegistry`, `ToolCallParser` in `AynAgentTypes.cs`), `src/Ayn/WindowsBuddy.BuddyCapsule.*`, `src/Ayn/WindowsBuddy.UI.*`, `src/Ayn/WindowsBuddy.Services.*`, `src/Ayn/WindowsBuddy/Program.cs`, `tools/fetch-llama-runtime.ps1`, `Ayn.sln`, `LICENSE`, `.gitignore`, `assets/`, `src/Ayn/Ayn.Licenses.*`, `src/Ayn/WindowsBuddy.Fonts.*`.

---

## Known limits

- **SMS:** no SMS or Phone Link integration; cannot show or reply to text messages.
- **Media controls:** work with apps that report to the Windows media session; some sources do not accept Previous or Next.
- **Electricity cost:** estimate `average watts × time on AC`; not a meter reading; default 120 W (10–2000); price per kWh you enter; **only counted on AC**; battery draw not added; no smart meter.
- **Chat and voice:** need a downloaded **GGUF model** in **AI Models**; without one offline tools still work; voice model = Whisper tiny; **local inference ≠ guaranteed correctness**; CPU-only path always available; GPU optional; model quality/license from upstream; not Bengali-strong for 0.5B etc. (see catalog notes).
- **Weather:** needs network; Open-Meteo primary + wttr.in fallback; no guarantee; not used for Salat calculation (Salat computed astronomically; location shared).
- **Mail/calendar:** Gmail App Password + secret iCal; no OAuth needed for shipping paths; no live-Gmail guarantees; caches offline; `mail-cache.json` / `calendar-cache.json`; SMTP optional; `docs/2.1.1` live round-trip not exercised on dev PC in report; see `2.1.1.md`.
- **Doc Converter:** requires LibreOffice; no Office COM; outputs listed; `docs` tool.
- **Salat:** simplified sun model; verify against local mosque; high-latitude edge cases fallback; no external prayer library; methods listed; not a substitute for religious ruling.
- **Docs:** docs are dated snapshots; `docs/archive-ollama-era/` + `2.1.1.md` historical; code is source of truth; known issues listed in release notes (edge light, QA headless, dead `ConnectorKit.OpenUrl`, autostart copy, not tested resize/scaling/multi-monitor/restart/upgrade in sprint3 doc, historical agent-bridge port 48912 in removed code, historical MSI packaging notes; current `MajorUpgrade` + stable `UpgradeCode`; `releases/` not pushed; MSI ~166MB on Releases not git; `docs/QA-REPORT-2026-11-30.md` (referenced historically) is `docs/archive-ollama-era/QA-REPORT-2026-11-30.md` in current tree).
- **Platform:** Windows-only; x64; .NET 8; WPF; `AllowUnsafeBlocks`; SMTC; `System.Speech`; Windows DPAPI; `System.Management`; LibreOffice external; `AYN_DATA_DIR` test override.
- **No SMS, no accounts, no telemetry, no cloud AI.**

---

## Releases and versioning

- **Version:** `2.1.1.0` (`Ayn.csproj`, `AssemblyVersion`, `FileVersion`, `Product.wxs` `Version="2.1.1.0"`, MSI `Ayn-Setup-v2.1.1.msi`, **GitHub release `v2.1.1`**, tag on `main`; `origin/main`).
- **Downloads:** `https://github.com/salahuddinselim/Ayn/releases/latest/download/Ayn-Setup-v2.1.1.msi`, `https://github.com/salahuddinselim/Ayn/releases/download/v2.1.1/Ayn-Setup-v2.1.1.msi`, `https://github.com/salahuddinselim/Ayn/releases`, `https://github.com/salahuddinselim/Ayn/releases/latest`.
- **MSI ~158 MiB (~166 MB)** GitHub Release asset; not in git; `releases/` local git-ignored; repo keeps source + docs + LICENSE + (tracked release notes). `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `docs/FINAL-REPORT-2.1.1.md`, `2.1.1.md`.
- **Stable `UpgradeCode`**; `MajorUpgrade`; per-user; see `src/Ayn.Installer/Product.wxs`.
- **`docs/archive-ollama-era/`** + `docs/archive-ollama-era/*` archived; **Ollama removed**; `src/Ayn.Agent/OllamaLlm` removed; `Ayn.Agent` = llama.cpp; no `Ollama` dependency. **AgentBridge removed**; `docs/archive-ollama-era/`. 

---

## Contributing

Contributions welcome under **MIT**. Keep changes small, consistent with `WindowsBuddy.*`, `Ayn.*`, `Ayn.Routine`, `Ayn.Agent` style; **don't commit secrets**, `bin/obj`, `releases`, `AynSetup/app`, `src/Ayn/runtime/llama.cpp/*`, `reference`, `e2e_results.log`, `*.zip`, etc.; **run `dotnet test Ayn.sln -c Release`**; **update README + relevant `docs/`**; **verify `tools/fetch-llama-runtime.ps1` on fresh checkout**; pinned SHA-256; `Licenses` kept; add/adjust xUnit tests; installer changes need `generate-files.ps1` + `wix build` verification + clean reinstall; update release notes. There is no `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `CODEOWNERS`, `.github/` template requirement in tree; use GitHub issues/PRs on `https://github.com/salahuddinselim/Ayn`. **Commit everything** (`git add -A` respects `.gitignore`); push `main`; don't push build artifacts. 

**Branch `main`; remote `origin`.** Authored by **Salah Uddin** (`selimsalahuddin19@gmail.com` per `2.1.1.md` historical; no contributors file; `SabrWare` publisher; **MIT**). *(Names in `2.1.1.md` are historical snapshot; not repeated as contributor list.)*

---

## References and third-party components

Ayn is original code under MIT; it **builds on** the following. Versions are those referenced in `*.csproj` / `tools/fetch-llama-runtime.ps1` / `RuntimePackages` at time of writing; upstream licenses apply; model/weights licenses are from upstream; fonts/icons/emoji licenses shipped in `src/Ayn/Ayn.Licenses.*`. "Bundled" = shipped in app/MSI; "NuGet" = restored package; "downloaded" = fetched at runtime with consent + pinned hash where applicable.

### Runtime, framework, build

| Component | Use | Reference |
|---|---|---|
| **Microsoft .NET 8** | WPF app + libs (`net8.0`, `net8.0-windows10.0.19041.0`); self-contained MSI | <https://dotnet.microsoft.com/download/dotnet/8.0> · <https://learn.microsoft.com/en-us/dotnet/> |
| **WPF** (Windows Presentation Foundation) | UI; **WindowsForms interop** (`UseWindowsForms`); `System.Drawing.Common`; `System.Management`; `System.Speech`; `AllowUnsafeBlocks` | <https://learn.microsoft.com/en-us/dotnet/desktop/wpf/> |
| **WiX Toolset v4** | MSI (`src/Ayn.Installer`, `Product.wxs`, generated `Files.wxs`, `wix build`, `Scope="perUser"`, `MajorUpgrade`, `ARPPRODUCTICON`) | <https://wixtoolset.org/> · schema `http://wixtoolset.org/schemas/v4/wxs` |
| **PowerShell** | build, `tools/fetch-llama-runtime.ps1`, `generate-files.ps1`, `robocopy`, `msiexec` | <https://learn.microsoft.com/en-us/powershell/> |
| **Windows DPAPI** | `ProtectedData.Protect/Unprotect`, `DataProtectionScope.CurrentUser`, per-app entropy; `CredentialVaultService`, `SecretStore` | <https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection> · <https://learn.microsoft.com/en-us/windows/win32/api/dpapi/> |
| **Windows SMTC** | Now Playing / media controls | <https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/system-media-transport-controls> |
| **Windows Management Instrumentation / `System.Management`** | system stats | <https://learn.microsoft.com/en-us/dotnet/api/system.management> |

### Local AI runtime, models, speech

| Component | Use | Reference |
|---|---|---|
| **llama.cpp** `ggml-org/llama.cpp` | `llama-server.exe`, **pinned `b12927`**, CPU bundled + optional **CUDA 12.4** / **Vulkan** packages pinned SHA-256; `tools/fetch-llama-runtime.ps1` SHA-256 `b6981…e018d`; `RuntimePackages`; `KillOnCloseJob`; loopback; separate process; `docs` | <https://github.com/ggml-org/llama.cpp> · <https://github.com/ggml-org/llama.cpp/releases/tag/b12927> · <https://github.com/ggml-org/llama.cpp/releases/download/b12927/llama-b12927-bin-win-cpu-x64.zip> |
| **ggml / GGUF** | model format; `ModelPathRules`; `ModelImporter`; allow-listed hosts; size+SHA-256; consent | <https://github.com/ggml-org/ggml> · <https://github.com/ggml-org/ggml/blob/master/docs/gguf.md> |
| **Hugging Face** | model/weights hosting; catalog URLs; `hf.co`; `huggingface.co`; `github.com` / `githubusercontent.com` allow-list | <https://huggingface.co/> |
| **Qwen2.5** (Qwen) | `Qwen2.5-0.5B/1.5B/3B-Instruct-GGUF` `Q4_K_M`; upstream license | <https://huggingface.co/Qwen> · <https://github.com/QwenLM/Qwen2.5> |
| **Gemma 3** (Google) + **unsloth** GGUF | `gemma-3-1b-it-Q4_K_M.gguf`; upstream **Gemma** license | <https://huggingface.co/google> · <https://ai.google.dev/gemma> · <https://huggingface.co/unsloth/gemma-3-1b-it-GGUF> |
| **whisper.cpp** + **Whisper tiny** | `ggml-tiny.bin`; `SpeechCatalog.WhisperTiny`; upstream license | <https://github.com/ggml-org/whisper.cpp> · <https://huggingface.co/ggerganov/whisper.cpp> |
| **Whisper.net** 1.9.0 + **Whisper.net.Runtime** 1.9.0 | STT wrapper; `WhisperFactory.FromPath`; `SpeechPipeline` | <https://github.com/sandrohanea/whisper.net> · NuGet `Whisper.net`, `Whisper.net.Runtime` |
| **KokoroSharp.CPU** 0.8.4 | `KokoroTTS.LoadModel`, `KokoroVoiceManager`, `af_heart`, `SpeakFast`, `KokoroCpuVoice`; `IAynVoice` | <https://github.com/Lyrcaxis/KokoroSharp> · NuGet `KokoroSharp.CPU` |
| **Kokoro** TTS | 82M ONNX TTS; upstream license; local; not trained by Ayn | <https://github.com/hexgrad/kokoro> |
| **ONNX Runtime** | TTS / speech inference (transitive + shipped `onnxruntime*.dll`, `Microsoft.ML.OnnxRuntime` in payload) | <https://onnxruntime.ai/> · <https://github.com/microsoft/onnxruntime> |
| **System.Speech** 8.0.0 | Windows SAPI fallback TTS/STT; `SystemSpeechFallback`; on-battery voice | <https://learn.microsoft.com/en-us/dotnet/api/system.speech> · NuGet `System.Speech` |
| **NAudio** 2.2.1 (+ `NAudio.*`, `NAudio.Wasapi`, `NAudio.WinMM`, `NAudio.Midi`, `NAudio.Asio`, `NAudio.WinForms`, `NAudio.Core`) | audio capture/playback/resampling; notifications chimes; voice | <https://github.com/naudio/NAudio> · NuGet `NAudio` |
| **MisakiSharp / KokoroSharp transitive** | shipped in payload; see `AynSetup/app` + upstream; not a direct `PackageReference` necessarily | (see `src/Ayn.Agent` + payload; `KokoroSharp` upstream) |

**Inference architecture references (code):** `Ayn.Agent.Inference.*`, `IInferenceProvider`, `LlamaCppInferenceProvider`, `RuntimeInferenceProvider`, `BackendSelector`, `GpuDetection`, `GraphicsStatus`, `InferenceDiagnostics`, `InferenceRuntimeManager`, `RuntimePackageInstaller`, `RuntimeBackend`, `RuntimePackages`, `MinimumCudaDriver=527.41`, `SystemMemory`, `ModelFiles`, `ModelImporter`, `ModelInstaller`, `ModelPathRules`, `AynAgentService`, `AynToolRegistry`, `ToolCallParser`, `ToolCall`, `AynMessage`, `SandboxCommandValidator`, `SensitiveDataGate` (`AynAgentTypes.cs`), `AynSessionStore`, `ChatStore`, `ChatController`, `LazyService`. `Ayn.Agent` NuGet: `Microsoft.Data.Sqlite`, `SQLitePCLRaw.bundle_e_sqlite3`, `KokoroSharp.CPU`; `Ayn` also `Ical.Net`, `MailKit`, `NAudio`, `QRCoder`, `SQLitePCLRaw`, `System.*`, `Whisper.net*`, etc.

### Mail, calendar, data

| Component | Use | Reference |
|---|---|---|
| **MailKit** 5.0.0 | IMAP + SMTP; Gmail App Password; `GmailImapService`; `MailTool` | <https://github.com/jstedfast/MailKit> · NuGet `MailKit` |
| **MimeKit** (transitive via MailKit; shipped) | MIME | <https://github.com/jstedfast/MimeKit> |
| **Ical.Net** 5.2.4 | `.ics` parsing + **RRULE** expansion; `GoogleIcsCalendarService`; `CalendarFeed`; secret iCal | <https://github.com/ical-org/ical.net> · NuGet `Ical.Net` |
| **SQLite** + **Microsoft.Data.Sqlite** 8.0.11 + **SQLitePCLRaw.bundle_e_sqlite3** 2.1.12 | local chat/session DB; `Microsoft.Data.Sqlite`; `AynSessionStore`, `ChatStore`; also app state | <https://sqlite.org/> · <https://github.com/ericsink/SQLitePCL.raw> · <https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/> · NuGet |
| **QRCoder** 1.6.0 | QR codes / Wi-Fi sharing | <https://github.com/codebude/QRCoder> · NuGet `QRCoder` |
| **LibreOffice** (external, optional) | Doc Converter `soffice.exe --convert-to`; not bundled; `FindSoffice()` | <https://www.libreoffice.org/> |
| **Gmail** (optional) | IMAP/SMTP + App Password; no OAuth for shipping path | <https://mail.google.com/> · <https://support.google.com/accounts/answer/185833> |
| **Google Calendar** (optional) | secret iCal `.ics`; `gcal`; no OAuth for shipping path | <https://calendar.google.com/> · <https://support.google.com/calendar/answer/37648> |
| **Google OAuth 2.0 / OIDC** (optional helper `GoogleAuth`) | loopback PKCE; `oauth2.googleapis.com/token`; `accounts.google.com/o/oauth2/v2/auth`; no client secret; **tokens DPAPI-local; nothing to Ayn**; shipping tools zero-OAuth | <https://developers.google.com/identity/openid-connect> · `src/Ayn/Extras/GoogleAuth.cs`, `GoogleData.cs` |
| **Gmail API / Google Calendar API** (optional `GoogleData`) | read-only; used by optional OAuth helper; **not required** | <https://developers.google.com/gmail/api> · <https://developers.google.com/calendar> |

### Weather, salat, routines

| Component | Use | Reference |
|---|---|---|
| **Open-Meteo** | forecast `api.open-meteo.com/v1/forecast`, geocoding `geocoding-api.open-meteo.com`, timezone auto, WMO weather codes; city search; shared location; no API key | <https://open-meteo.com/> · <https://open-meteo.com/en/docs> · <https://open-meteo.com/en/docs/geocoding-api> · <https://open-meteo.com/en/docs/weather-codes> |
| **wttr.in** | second weather source `j1`, only when main unreachable (`WttrFallback`) | <https://wttr.in> · <https://github.com/chubin/wttr.in> |
| **Windows location** | `WindowsWeatherLocation`; shared with Salat; optional | <https://learn.microsoft.com/en-us/windows/uwp/maps-and-location/> |
| **PrayTimes.org conventions** | Salat methods/angles/Asr/time conventions reference; Ayn implements own sun model; no library | <https://praytimes.org/> · <https://praytimes.org/wiki/Main_Page> |
| **Jean Meeus, *Astronomical Algorithms*** | solar position / equation of time / Julian day reference for Salat | ISBN 978-0943396613 · <https://en.wikipedia.org/wiki/Astronomical_Algorithms> |
| **Muslim World League (MWL)** | Fajr 18° / Isha 17° convention | <https://www.mwl.org/> |
| **Islamic Society of North America (ISNA)** | Fajr 15° / Isha 15° convention | <https://www.isna.net/> |
| **University of Islamic Sciences, Karachi** | Fajr 18° / Isha 18° (Karachi); **Hanafi** Asr shadow **2** vs Shafiʿi **1**; `KarachiHanafi` default + `Karachi` | <https://www.karachi.edu.pk/> (convention; see PrayTimes + local sources) |
| **Umm al-Qura (Makkah)** | Fajr 18.5° / Isha +1.5 h Maghrib convention | <https://www.ummulqura.org.sa/> |
| **Egyptian General Authority of Survey** | Fajr 19.5° / Isha 17.5° convention | <https://www.egypt.gov.eg/> (convention; see PrayTimes) |
| **Hanafi / Shafiʿi Asr** | shadow 2 vs 1 | Islamic jurisprudence references; `AynSalatService` `asrShadow` |
| **Ayn.Routine** | own pure routine/watchdog logic; no external dep | `src/Ayn.Routine`, `tests/Ayn.Routine.Tests` |

### Fonts, icons, emoji, brand

| Component | Use | Reference |
|---|---|---|
| **Geist** | `WindowsBuddy.Fonts.Geist-*.ttf`, `Ayn.Licenses.Geist-OFL` | <https://vercel.com/font> · OFL |
| **Inter** | `Ayn.Licenses.Inter-OFL` | <https://rsms.me/inter/> · OFL |
| **Microsoft Fluent Emoji** | `Ayn.Emoji.*.png`, `Ayn.Licenses.FluentEmoji-MIT` | <https://github.com/microsoft/fluentui-emoji> · MIT |
| **Microsoft Fluent System Icons** | `Ayn.Licenses.FluentSystemIcons-MIT`, `VectorIcons` | <https://github.com/microsoft/fluentui-system-icons> · MIT |
| **Ayn brand** | `docs/screenshots/ayn-logo.png`, `assets/brand`, `src/Ayn/ayn-logo*`, `Assets/AynAppIcon.ico`, tray icons; source `logo/gemini-svg.svg` (outer folder; not in repo) + `assets/brand/_build_lockup.py`; see `2.1.1.md` logo notes | `assets/`, `src/Ayn/Assets`, `docs/screenshots`, `2.1.1.md` |

### Testing

| Component | Use | Reference |
|---|---|---|
| **xUnit** | `xunit`, `xunit.runner.visualstudio` (Ayn.Tests 2.9.2/2.8.2; Agent 2.9.3/2.8.2; UiTests 2.5.3/2.5.3; Routine.Tests see csproj) | <https://xunit.net/> |
| **Microsoft.NET.Test.Sdk** | test runner (17.11.1 / 17.14.2 / 17.8.0) | <https://learn.microsoft.com/en-us/dotnet/core/testing/> |
| **FlaUI.UIA3** 4.0.0 | UI automation (`Ayn.UiTests`; installed app; UIA3) | <https://github.com/FlaUI/FlaUI> |
| **coverlet.collector** 6.0.0 | coverage (UI tests) | <https://github.com/coverlet-coverage/coverlet> |

### In-repo references (documents, schemas, scripts)

- **MIT license:** [`LICENSE`](LICENSE) © 2026 SabrWare.
- **Versioning / release:** [`2.1.1.md`](2.1.1.md), `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `docs/FINAL-REPORT-2.1.1.md`, GitHub Releases `v2.1.1`.
- **QA / known issues:** `docs/QA_AUDIT_REPORT.md`, `docs/SPRINT3-QA-PERF-REPORT.md`, `docs/MANUAL-TEST-REPORT-2026-11-30.md`, `docs/RELEASE-NOTES-2.1.1-sprint3.md`, `docs/archive-ollama-era/`, `e2e_results.log` (local, ignored).
- **AI architecture (current):** `src/Ayn.Agent/**`, `src/Ayn/Extras/AiModels/**`, `src/Ayn/Extras/AynAgentHost.cs`, `src/Ayn/Extras/AynPersonalTools.cs`, `docs/PLAN-WIDGET-AND-AI-ALERTS.md`; **archived Ollama-era:** `docs/archive-ollama-era/` (incl. `AI-CHAT-ARCHITECTURE`, `CHAT-SECURITY-REVIEW`, `AI-AGENT-*`, etc.); **`OllamaLlm` removed; no Ollama requirement.**
- **Zero-OAuth:** `2.1.1.md` §2, `src/Ayn.Tests/ZeroOAuthIntegrationTests.cs`, `CredentialVaultService`, `GmailImapService`, `GoogleIcsCalendarService`, `GoogleAuth`, `GoogleData`.
- **Installer:** `src/Ayn.Installer/Product.wxs`, `src/Ayn.Installer/Files.wxs`, `src/Ayn.Installer/generate-files.ps1`, `AynSetup/`, `src/Ayn/Assets/AynAppIcon.ico`, `tools/fetch-llama-runtime.ps1`.
- **CLI:** `src/Ayn/WindowsBuddy/Program.cs`.
- **Paths/privacy:** `src/Ayn/WindowsBuddy.Services/AppPaths.cs`, `src/Ayn/Extras/CredentialVaultService.cs`, `.gitignore`.
- **Brand/licenses:** `src/Ayn/Ayn.Licenses.*`, `src/Ayn/WindowsBuddy.Fonts.*`, `assets/`, `docs/screenshots/ayn-logo.png`, `src/Ayn/ayn-logo.*`, `src/Ayn/Assets/*.ico`, `LICENSE`.
- **Package versions:** see `src/**/*.csproj`, `tests/**/*.csproj`, `Ayn.sln`; **no `Directory.Packages.props`/central package management**; no `nuget.config` in tree (default NuGet feeds); restore `dotnet restore`.

---

## License

**Ayn is published by SabrWare under the MIT License.** See [`LICENSE`](LICENSE). Copyright (c) **2026 SabrWare**. The full permission + no-warranty text is in `LICENSE`. **Third-party** components retain their own licenses (above; `src/Ayn/Ayn.Licenses.*`; llama.cpp `src/Ayn/runtime/llama.cpp/LICENSE*`; model weights upstream; LibreOffice external; Google/Gmail optional external services under their terms). **No warranty.** Contributors retain copyright in their contributions under MIT. 

**End.**
