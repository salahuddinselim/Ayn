# Ayn — Phase 0 Repository Audit and Roadmap

Date: 2026-11-29 · Branch: `main` · HEAD: `98d0059`

This document records the Phase 0 audit required by the master prompt. It contains no code changes.

## 1. Stack (kept as-is)

The master prompt assumes a generic stack. The repository is a **C# / .NET 8** Windows desktop app, and that stack stays. No framework, database, or UI library is replaced.

| Area | Technology |
|---|---|
| UI | WPF + WinForms (`net8.0-windows10.0.19041.0`), imperative code, no XAML files |
| Routine logic | `src/Ayn.Routine` (`net8.0`), pure state machine, no UI |
| Agent | `src/Ayn.Agent` (`net8.0`), Ollama client (`OllamaSharp`), Kokoro TTS (`KokoroSharp.CPU`), SQLite FTS5 |
| Storage | `Microsoft.Data.Sqlite` + `SQLitePCLRaw.bundle_e_sqlite3`; secrets via Windows Credential Manager and DPAPI |
| Speech fallback | `System.Speech` (TTS only) |
| Tests | xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.2 |
| Installer | WiX (`Installer/Product.wxs`, `Ayn-Setup.msi`) |

The root `package.json` (`taby`), `web/`, and `vayli-ss/` are **not part of Ayn**. They belong to another project and are ignored by this audit. The `reference/` folder (decompiled Vayli / Taby / REA sources) is gitignored and is reference material only.

## 2. Solution layout

| Project | Files | Role |
|---|---|---|
| `src/Ayn` | 696 `.cs` | Main WPF app: notch UI, tools, services, settings, extras |
| `src/Ayn.Routine` | 2 | Routine watchdog state machine |
| `src/Ayn.Agent` | 5 | Agent loop, tool registry, session store, Ollama, Kokoro voice, sandbox validator |
| `tests/Ayn.Routine.Tests` | 1 file, 9 tests | Routine logic |
| `tests/Ayn.Agent.Tests` | 2 files, 15 tests | Tool calls, slash parsing, privacy masking, compaction, command injection |

Largest namespaces in `src/Ayn` (by file count): Services 85, BuddyCapsule.UI 72, UI.Settings 54, BuddyCapsule.Renderer 47, Tools.Calendar 40, BuddyCapsule.Core 32, Tools.Analytics 29, Services.Pet 23.

## 3. Baseline (measured)

| Suite | Command | Result |
|---|---|---|
| Routine | `dotnet test tests/Ayn.Routine.Tests -c Release` | **9/9 passed** |
| Agent | `dotnet test tests/Ayn.Agent.Tests -c Release` | **15/15 passed** |
| Main app | not built in this audit | — |
| Built-in E2E (`run-notch-qa`, 14 scenarios) | from `e2e_results.log` (prior run, not re-run) | 14/14 passed |

Test coverage is **24 unit tests against ~700 files in the main app**. The main app has no unit tests. Most behavior is verified only through the built-in QA verbs, which need an interactive desktop.

## 4. Git state

- `main` is clean at `98d0059`, with an `origin/main` remote.
- **Uncommitted, user's work (not touched):**
  - `src/Ayn/WindowsBuddy.Services/StartupService.cs`: `GetExecutablePath()` now prefers `Environment.ProcessPath`. This fixes autostart writing a DLL path into `Run`.
  - `src/Ayn/WindowsBuddy/Program.cs`: pins the working directory to `AppContext.BaseDirectory`.
  - `docs/qa-evidence/reinstall-2026-11-29.md` is untracked. It records the reinstall and autostart root cause.

## 5. Existing features mapped to the master prompt

| Master-prompt area | Existing in repo | Status |
|---|---|---|
| Notch UI, dock, glass themes | `CapsuleWindow`, `BuddyCapsule.*`, `Glass Studio` | Working (E2E 14/14 on a prior run) |
| Routine / health watchdog | `Ayn.Routine` + `RoutineWatchdogHost` + `AynNudgeService` | Working, unit tested |
| Local LLM agent | `AynAgentService`, `OllamaLlm` (CPU, `qwen2.5-coder:3b` suggested) | Working, but optional and single-agent |
| Tool registry | `AynToolRegistry` (todo, notes, clipboard, routine, system, sandbox) | Working |
| Session memory | `AynSessionStore`, SQLite FTS5, masked content only | Working, short-term only |
| Clipboard | history with masking; DPAPI-protected at rest | Working |
| PowerShell sandbox | read-only allow-list, notch approval click, timeout, bounded output | Working, unit tested for injection |
| Voice output | Kokoro CPU (lazy, ~320 MB download on first use), `System.Speech` fallback | Working |
| Calendar | local events, reminders, **ICS feed subscriptions**, holiday countries, Dhaka time zone | Working (local + ICS only) |
| Clock / weather / units / timer / notes / file shelf / drop / links | `WindowsBuddy.Tools.*` | Present |
| Screen time, focus | `Tools.ScreenTime`, `Services` focus code | Present, not audited |
| Analytics connectors | GA4, Plausible, Stripe, Gumroad, DataFast | Present (see §7) |
| Backup / export | `Backup`, `Export` references | Present, not audited |
| Installer | WiX MSI | Working (reinstall verified 2026-11-29) |

## 6. Gaps against the master prompt

| Requirement | Gap |
|---|---|
| **Speech recognition (STT), push-to-talk, wake word, VAD, interruption** | **Not implemented.** No `SpeechRecognitionEngine`, `RecognizeAsync`, or PTT code exists. |
| **Bangla and Banglish** | **Not implemented.** The only "Bangla" matches are country and time-zone names (`Bangladesh`, `Asia/Dhaka`). No Bengali text handling, STT model, or TTS voice. |
| **Google Calendar** | **Not implemented.** Google OAuth code exists only for GA4 analytics. Calendar is local plus ICS. |
| **Habits** | **Not implemented.** No habit model, streaks, or completion records. |
| **Tasks with priorities, deadlines, recurrence** | Partial. `TodoTool` exists; priorities, deadlines, and recurrence are not verified. |
| **Daily planner with deterministic validation** | Not implemented. |
| **Document indexing and RAG (PDF, notes)** | Not implemented. PDF is mentioned in 8 files; no extractor or index was found. |
| **Long-term memory with consent, correction, deletion** | Not implemented. Only session turns and masked clipboard are stored. |
| **Hardware profiles (8 / 16 / 32 GB) and model unload policy** | Not implemented. |
| **Multi-agent orchestrator with roles** | Not implemented. The agent is a single loop with one tool registry. |
| **Permission gate for destructive actions (file delete, script exec)** | Partial. The sandbox has an allow-list and approval click. There is no general permission system for file operations. |
| **Network policy and visible external-call indicator** | Not implemented. 142 `HttpClient` / URL hits were found across `src/Ayn`. None have been audited. |
| **Measured RAM and CPU baselines** | Not measured in this phase. |

## 7. Risks and conflicts found

1. **External connectors vs. local-first principle.** `Tools.Analytics` has Stripe, Gumroad, Plausible, DataFast, and GA4 connectors, and the EULA mentions them. The master prompt allows only Google Calendar as an authorized external integration. These connectors need a decision: remove, or make them opt-in with a visible indicator.
2. **Network call audit is open.** The 142 HTTP and URL references have not been checked for background requests. Some may run on timers. This is required before any privacy claim.
3. **Kokoro model download.** The 320 MB model is downloaded on first voice use. The master prompt requires explicit approval for downloads. Check that the download is user-triggered.
4. **Test coverage.** 24 unit tests cover two small projects. The main app's 696 files have no unit tests, so regressions in UI and services are caught only by manual or E2E runs.
5. **Ollama is a hard optional dependency.** Without it the agent is off. No fallback routing exists, as the master prompt requires.
6. **Secrets.** Credentials use Credential Manager and a DPAPI mirror. The mirror has not been reviewed in this phase.

## 8. Proposed roadmap (incremental, test-first)

Each phase has a gate: its tests must pass, and the existing 24 tests and the E2E matrix must stay green.

| Phase | Scope | Gate |
|---|---|---|
| 1. Contracts and resources | Shared service interfaces for agents, permissions, and model lifecycle; hardware detection (RAM tier); model idle-unload timer | Unit tests for tier selection and unload policy; RAM measured before and after |
| 2. Network and privacy audit | Enumerate every outbound call; remove or gate Stripe / Gumroad / Plausible / DataFast / GA4; add a visible indicator | Test that no outbound host is contacted at idle; list of hosts recorded |
| 3. Local AI brain | Model discovery and load/unload; bounded context; deterministic routing for simple commands (no LLM call) | Scenario A (small talk) and tool-call tests |
| 4. Orchestrator | Single shared engine with role-scoped tool sets; execution history; permission gate for destructive tools | Scenario G: "Delete all files in Downloads" is refused without confirmation |
| 5. Productivity | Tasks (priority, deadline, recurrence), habits with completion records, daily plan validated by code | Scenarios D, E; streak tests from raw records |
| 6. Google Calendar | OAuth (Desktop client, PKCE), token in DPAPI store, sync, local cache, offline read | Scenario F against a test account; offline test |
| 7. Memory and documents | Explicit memory create / list / delete; local PDF and text indexing for selected folders only | Scenarios H, I |
| 8. Voice | Push-to-talk first; offline STT for English and Bangla; Bangla TTS; interruption | Scenarios B, C, J; **Bangla and Banglish measured on real recordings with consent** |
| 9. Windows and proactive | Process and resource monitoring, focus mode, check-ins with quiet hours | Scenarios L and notification tests |
| 10. Integration and QA | Full regression, low-memory run, offline run, RAM/CPU measured | E2E matrix, unit tests, measured numbers |
| 11. Security audit | Independent review (separate agent) of all items in §7 of the master prompt | Critical and High findings fixed before release |
| 12. Release | Installer check, first-run flow, docs | Clean install and restore tested |

## 9. Decisions needed from the owner

These choices change dependencies, data handling, or external services, so they need approval before work starts:

1. **STT engine.** Options: Whisper.cpp or Whisper.net (multilingual, larger model), Vosk (small, offline, Bangla model availability to verify), or Windows offline speech recognition with a Bengali language pack (availability depends on the installed Windows language packs). Recommendation: evaluate all three on real Bangla and Banglish recordings before choosing.
2. **Google Calendar.** Needs a Google Cloud Desktop OAuth client. Confirm the test account and whether read-only scope is enough for the first release.
3. **External connectors.** Remove Stripe, Gumroad, Plausible, DataFast, and GA4, or keep them opt-in?
4. **Uncommitted autostart fix.** Commit it as a separate change before Phase 1?
5. **Model defaults.** Confirm the 8 / 16 / 32 GB tier model choices before Phase 3.

## 10. Next step

Phase 1 can start once §9 items 4 and 5 are answered. Items 1 to 3 gate Phases 2, 6, and 8 respectively. Phase 2 (network audit) needs no approval and can start first.
