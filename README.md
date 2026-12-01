<p align="center">
  <img src="assets/brand/ayn-lockup.svg" alt="Ayn — العين — by SabrWare" width="620">
</p>

<p align="center">
  <strong>Ayn (العين) — the monochrome notch for Windows</strong><br>
  Free and open source by <strong>SabrWare</strong>. No account, no subscription, no mandatory telemetry.
</p>

---

## Overview

**Ayn** ("the eye" in Arabic) is a Windows 10/11 companion that lives in the screen notch:
an animated monochrome companion, live status pills, a dock of local productivity tools,
health and routine reminders, and an optional **100% CPU-only** local AI agent.

Everything runs on your PC. There is no cloud account, no licence purchase, and no GPU
requirement. The default palette is pure black (`#000000`) with white (`#FFFFFF`) accents
and `#A3A3A3` secondary text; the Glass theme is a neutral greyscale material.

## Current status (2026-11-30)

**Working in the current build**
- Notch with Home, Clock & Weather (one page, Clock | Weather switch), Focus, Clipboard, Notes, Screen Time, To-Do, Salat times (Hanafi default, live timetable), Breaks & Meals, QR & Wi-Fi share, Doc converter, Units, Links, Message banner.
- Glass, Silver, Pure Black, Ember Dark and Vivid themes, with a single theme-aware hover colour.
- Full-PC screen time from boot to shutdown (opt-in, Privacy page): reads Windows System event log entries 6005, 6006, 6008, 1074 and Kernel-Power 42/1.
- Permission store (`%LOCALAPPDATA%\Ayn\permissions.json`): every background collector is off until the user turns it on.
- Agent bridge (opt-in, AI Coding page): adds Ayn's hooks to `~/.claude/settings.json` with a backup, removes only its own hooks when switched off, and can restore the backup. Permission requests show as a notch toast; Claude always shows its own prompt.
- Google Calendar and Gmail: App Password (IMAP/SMTP) and a private iCal link. No browser sign-in, Google Cloud project or consent screen is required; the legacy OAuth helper is optional and not used by these connections.

### Zero-OAuth Gmail and Google Calendar (this build)

No Google Cloud Console project, OAuth client ID or consent screen is needed for either connection.

- **Gmail** (`GmailImapService`): IMAP `imap.gmail.com:993` and optional SMTP `smtp.gmail.com:465`, using a 16-character Google App Password. Reads the newest 25 INBOX headers, prioritises unread mail, and caches them in `%LOCALAPPDATA%\Ayn\mail-cache.json`. Polls every 5 minutes, with **Sync Now** for an instant refresh. Any DNS/socket/auth failure keeps the cached list on screen.
- **Google Calendar** (`GoogleIcsCalendarService`): fetches the private "Secret address in iCal format" URL with a 15-second timeout, parses RFC 5545 with **Ical.Net**, expands recurring events across today and the next 7 days, and caches them in `calendar-cache.json`. A 10-minute pre-meeting alert shows a monochrome edge-light pulse and a notch banner with **Join / Details** (opens the Meet link, or the calendar tab) and **Dismiss** actions.
- **Credentials** (`CredentialVaultService`): the Gmail address, App Password and secret iCal URL live only in `%LOCALAPPDATA%\Ayn\vault.dat`, encrypted with Windows DPAPI (`CurrentUser`). They are never written to `settings.json`, logs or UI debug output.
- **Permissions**: both background pollers run only while **Settings → Privacy → Mail and calendar connections** is on (off by default).
- **Where to configure**: Settings → Mail, Settings → Google Calendar, or the optional, skippable steps in first-run onboarding. Both tools are in the notch dock and the launcher.
- **Local voice/LLM tools**: `get_unread_emails`, `summarize_inbox`, `get_today_calendar_events`, `get_upcoming_calendar_events` and `get_morning_briefing` are registered on the CPU agent and answered by text chat or Alt+V push-to-talk. The morning briefing combines calendar, unread mail, open to-dos, the next Salat time and the weather.

Setup: enable 2-Step Verification, create an App Password at <https://myaccount.google.com/apppasswords>, and copy the secret iCal address from Google Calendar → Settings → your calendar → Integrate calendar.

**Known limitations**
- Onboarding (including the optional Mail/Calendar steps), local model downloader and switcher, Alt+V voice input with grounded mail/calendar tools, the Allow/Deny approval card, the seven-day screen-time chart, the Mail/Calendar dock tools, and the weather fallback are all present in this build.
- The UI is constructed entirely in C#; this repository has no `.xaml` files. Settings pages are built in `WindowsBuddy.UI.Settings/SettingsPages.cs` and capsule tools in `WindowsBuddy.BuddyCapsule.Core/CapsuleWindow.cs`.
- The WiX installer generates a new ProductCode on each build; a stable major-upgrade identity is still outstanding. The MSI is also larger than GitHub's 100 MB attachment limit.

**Tests**
- `src/Ayn.Tests` (65): DPAPI vault round-trip, RFC 5545 recurrence and Meet link extraction, 10-minute reminders, offline cache preservation, grounded tool routing, and loopback agent-bridge tests on a free ephemeral port (no conflict with a running Ayn).
- `tests/Ayn.Routine.Tests` (9) and `tests/Ayn.Agent.Tests` (53). All projects are in `Ayn.sln`; `dotnet test Ayn.sln` runs 127 tests with 0 failures.

## Feature matrix

| Area | What is included |
|---|---|
| **Notch UI** | Always-on-top capsule with resting pill and spring-eased expanded view, top status bar, context card, and a 14-slot icon dock. Live opacity/blur controls in **Appearance → Glass Studio**; Geist typography and Fluent System Icons. |
| **Animated companion** | Cursor-tracking eyes (`EyesView`, `CompositionTarget.Rendering`, smoothed gaze), blink/glance scheduler, a pose-based pet (`PetView` + `Ayn.Pet.eye-areas.json`) with idle, wave, sleepy, charging and music states. |
| **Routine & Salat watchdog** | `RoutineWatchdogService` (pure state machine) + `RoutineWatchdogHost` (5 s sampler): YouTube session escalation (30/45/60 min, 15 min repeats, 5 min away reset), 60–90 min sitting goal with 10 min stand-up break and one snooze, 50 min water nudge with fasting mode, Dhaka preset (Karachi + Hanafi Asr), 10 min Azan heads-up, prayer-relative Lunch/Asr+20 Gym/Isha+15 Dinner, and a priority dispatcher that protects sticky Salat/StandUp cards. |
| **CPU-only AI agent** | `Ayn.Agent`: OllamaSharp client (default `qwen3.5:4b`, alternatives `gemma4:e2b`, `qwen2.5-coder:3b`), streaming agent loop with tool calling, Plan Mode/goal tracking, `/plan /note /todo /ask /status /voice` parsing, SQLite **FTS5** session memory with 12-turn compaction, and a lazily loaded **KokoroSharp.CPU** 82M voice with a `System.Speech` fallback on battery power. Masked clipboard text is never injected into prompts or the FTS index. |
| **Productivity suite** | Home widgets, screen time, clipboard (DPAPI-protected history), notes, file shelf, Wi-Fi QR sharing, Drop, timer/hydration, to-do, calendar, weather, clock, breaks & meals, file/document conversion, and local AI coding usage statistics. |

> **Implementation note:** the Windows UI is built imperatively in C# — this repository
> contains no `.xaml` files. The character is the `EyesView`/`PetView` renderer pair, and
> the slash-command parser lives in `Ayn.Agent`. The notch input surface for invoking slash
> commands directly from the pill is not yet wired; commands can currently be driven through
> `AynAgentHost` from application code.

## Requirements

- Windows 10 1809+ or Windows 11 (x64)
- .NET 8 SDK (verified with 8.0.428)
- CPU only. No GPU, CUDA or DirectML runtime is required.
- Optional for AI: [Ollama](https://ollama.com) listening on `http://localhost:11434`.
  Force CPU execution with `OLLAMA_NUM_GPU=0` and pull a small model:
  ```powershell
  ollama pull qwen2.5-coder:3b
  ```
  Kokoro voice model (~320 MB) downloads on first use; until then the library holds only an
  uninitialised `Lazy`, so idle overhead stays minimal.

## Build and test

```powershell
dotnet build Ayn.sln -c Release
dotnet test  Ayn.sln -c Release
```

The solution contains five projects:

| Project | Purpose |
|---|---|
| `src/Ayn` | The WPF application (imperative UI, services, tools). |
| `src/Ayn.Routine` | Pure, UI-free routine watchdog state machine. |
| `src/Ayn.Agent` | CPU-only agent loop, tool registry, FTS5 memory, Kokoro voice, sandbox validator. |
| `tests/Ayn.Routine.Tests` | 9 xUnit tests for YouTube/sitting/water/Salat/schedule/priority logic. |
| `tests/Ayn.Agent.Tests` | 15 xUnit tests for tool calling, slash parsing, privacy masking, compaction and command injection. |

### Built-in E2E QA

QA verbs refuse to run against the real user profile. Point `AYN_DATA_DIR` at a throwaway folder:

```powershell
$env:AYN_DATA_DIR = Join-Path $env:TEMP 'AynQaProfile'
$exe = '.\src\Ayn\bin\Release\net8.0-windows10.0.19041.0\Ayn.exe'

& $exe theme-contrast-qa     # WCAG text/icon contrast across all themes
& $exe theme-qa              # screenshots + listener/heap regression checks
& $exe defaults-qa           # fresh-profile defaults
& $exe run-notch-qa          # 14 live-notch scenarios
& $exe run-message-qa        # mouse + touch message banner flows
& $exe tab-switch-qa 20      # real-click tab switching and leak checks
& $exe edge-qa               # requires a live Windows compositor backend
```

`edge-qa` and the dock-pill pixel assertion in `tab-switch-qa` depend on a composited
interactive desktop; in headless/remote sessions they fall back to the WPF edge-light
surface and report failures that do not occur on a normal desktop.

## Architecture

```
Program.cs ── ThemeTokens / ToolRegistry / window bootstrap
   ├── CapsuleWindow (notch UI, dock, pills, edge light, approval gate)
   ├── AynExtrasService ── Salat, breaks, meals, city lookup
   ├── RoutineWatchdogHost ── 5 s sampler ──> Ayn.Routine (pure state machine)
   │        └── AynNudgeService ── priority dispatcher ──> notch cards
   └── AynAgentHost ──> Ayn.Agent
            ├── OllamaLlm (CPU-only local model)
            ├── AynToolRegistry (todo / notes / clipboard / routine / system / gated sandbox)
            ├── AynSessionStore (SQLite FTS5, masked content only)
            └── KokoroCpuVoice ── System.Speech fallback
```

User data lives in `%LOCALAPPDATA%\Ayn\`. Agent sessions are under `agent\sessions.db`,
routine state is in memory, and clipboard history is DPAPI-protected at rest.

## Security and privacy

- Clipboard text is masked before it can enter LLM context or the SQLite FTS index;
  `clipboard_search` returns metadata only.
- `powershell_sandbox` uses a strict read-only allow-list and requires an explicit notch
  approval click. All helper processes run with `UseShellExecute=false`, bounded output,
  and a timeout.
- Drop helper paths are confined to the configured save folder, with `..`, alternate data
  streams and reparse points rejected.
- The Wi-Fi QR share server binds only to a private LAN address with a random one-time token,
  exact-path and `Host` header validation, and a five-minute lifetime.
- Credentials use Windows Credential Manager plus a DPAPI-protected mirror; secrets,
  `.bak`, crash dumps and build artifacts are excluded by `.gitignore`.

## Credits

Ayn's interface and original module set were reconstructed from the shipped Windows app
**Vayli** by **Modi Studio** (Microsoft Store, version 1.1.62.0) using static reverse
engineering. Full credit for the original design, eye renderer, edge-light effects, notch
behaviour and module architecture goes to Modi Studio. Ayn is a separate, independent, free
and open-source rebuild by SabrWare, with the original commercial licensing, activation and
payment flows removed and new personal features added.

Open-source components: .NET/WPF, WiX Toolset, QRCoder, MailKit/MimeKit (IMAP/SMTP), Ical.Net (RFC 5545), Microsoft.Data.Sqlite,
SQLitePCLRaw, OllamaSharp, KokoroSharp.CPU, ONNX Runtime, Geist (OFL), Fluent System Icons
and Fluent Emoji (MIT), and LibreOffice for optional document conversion.

Source and releases: <https://github.com/salahuddinselim/Ayn>
