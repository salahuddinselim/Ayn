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

Open-source components: .NET/WPF, WiX Toolset, QRCoder, Microsoft.Data.Sqlite,
SQLitePCLRaw, OllamaSharp, KokoroSharp.CPU, ONNX Runtime, Geist (OFL), Fluent System Icons
and Fluent Emoji (MIT), and LibreOffice for optional document conversion.

Source and releases: <https://github.com/salahuddinselim/Ayn>
