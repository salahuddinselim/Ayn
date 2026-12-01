# Ayn (العين) QA Audit Report — 2026-12-01

Auditor: automated QA pass by Claude Code. Build under test: **Ayn 2.1.1.0** (publish of `src/Ayn` at commit `b251e9a` plus uncommitted working-tree changes; no source files were modified in this pass).

Status key: **PASS** = verified with evidence · **FAIL** = verified defect · **PARTIAL** = some of the gate verified · **NOT RUN** = not executed in this pass (reason given).

## Summary

| Phase | Result |
|---|---|
| 1. Installer, registry, build, stability | **PASS** (one gate partial: theme/collapse monitoring) |
| 2. Onboarding, permissions, hardware/model tier | **NOT RUN** |
| 3. UI/UX, monochrome branding, spacing | **FAIL** (Edge Light broken; pet references remain). Dark-theme view sweep PASS. Light theme and spacing token checks NOT VERIFIED |
| 4. Functional feature matrix | **PARTIAL** — only static checks and one view sweep; live functional tests NOT RUN |
| 5. Report and sync | This document. README updated (see end) |

Blocking defects found: **2** (Edge Light disabled itself on every start; pet-feature residues remained in code). **Both fixed in the follow-up pass below** and the rebuilt MSI was reinstalled and re-verified.

### Follow-up fix pass (same day)

- **F2 Edge Light — FIXED.** `NotchEdgeLight.Update` now catches a compositor failure that happens after the surface is created, swaps to the existing `EdgeLightWpf` surface, and retries once, instead of disabling the feature for the session. Verified: `engine.log` 18:00:44 `compositor path failed (ArgumentException); switching to WPF edge light`; no `disabled after error` line; no further Edge Light errors in 60 s. **Trade-off:** the WPF surface redraws every frame, which is why `AllowWpfFallback` was off. CPU cost of the WPF edge light was not measured.
- **F1 Pet residues — FIXED (partially, by design).** Removed the dead `pet-acceptance-qa` and `pet-contact-sheet` CLI labels (`WindowsBuddy/Program.cs`). Renamed the `"pet watchdog: "` log text to `"notch watchdog: "`. **Kept** the `"pet"` persistence category in `PersistenceHelper.cs` so existing backup files still categorize correctly.
- Re-verified after the fix: `dotnet test -c Release` 127/127; MSI rebuilt; reinstall SHA-256 parity for `Ayn.dll` and `Ayn.exe`; single uninstall entry `{C83FAC35-CF86-4C1D-B7E8-59FD403D3EE6}` 2.1.1.0; 60 s run alive at ~269 MB with no new crash records or `crash.log`. Pre-reinstall backup: `C:\Users\User\AynBackup-20261201-180010\LocalAyn`.

---

## Phase 1 — Installer, registry, build, stability

| Gate | Result | Evidence |
|---|---|---|
| 1.1 Stale Windows Installer entries | **PASS** | Before: exactly one Ayn Uninstall entry, `{4BA9AE46-E656-4A1B-9A57-5D056DB1562C}` 2.1.1.0, in `HKLM\...\WOW6432Node\...\Uninstall`. No orphans existed. After uninstall: zero Ayn entries. After reinstall: exactly one, `{CB9E51D2-9ADB-4C68-AA15-6442083BB65C}` 2.1.1.0. |
| 1.2a `dotnet test -c Release` | **PASS** | `docs/qa-evidence/audit-run/dotnet-test-release.log`. Ayn.Routine.Tests 9/9, Ayn.Agent.Tests 53/53, Ayn.Tests 65/65. **127 passed, 0 failed.** |
| 1.2b Release MSI build | **PASS** | `publish` (`dotnet publish src/Ayn/Ayn.csproj -c Release -r win-x64 --self-contained`) → `C:\Users\User\AynBuild\app`; synced to `AynSetup\app`; `Installer\generate-files.ps1` generated 549 components; `wix build` (WiX 5.0.2) → `C:\Users\User\AynBuild\Ayn-Setup.msi` (150.5 MB), exit 0. Two WIX5437 deprecation warnings (non-blocking). |
| 1.2c SHA-256 parity | **PASS** | `Ayn.dll` `44F6C8F6…1E55` (build = installed). `Ayn.exe` `181439AE…2B28` (build = installed). |
| 1.2d Install + launch installed `Ayn.exe` | **PASS** | `msiexec /i … /qn` exit 0; install log `C:\Users\User\AynBuild\install.log`. Launched `%LOCALAPPDATA%\SabrWare\Ayn\Ayn.exe capsule`. |
| 1.3a Run key points to installed exe | **PASS** | `HKCU\…\Run\Ayn` = `"C:\Users\User\AppData\Local\SabrWare\Ayn\Ayn.exe" capsule`. (The Nov 29 defect where it pointed at `Ayn.dll` is gone.) |
| 1.3b 60 s stability | **PASS** | Process alive at 10/20/30/40/50/60 s; working set ~236–252 MB. |
| 1.3c Crash records | **PASS (with caveat)** | No new `crash-*.json` after the 12/1 build and no `logs\crash.log` created. 10 pre-existing crash records from 11/30 (unchanged; sample type `System.InvalidOperationException`, tool `home`) — see Finding F5. |
| 1.3d Window expand/collapse, theme switches, tab navigation during monitoring | **PARTIAL** | Expand via notch click and navigation of all 14 dock tabs performed (Phase 3). Theme switching and collapse were not exercised. |

**Note — install scope differs from the spec.** The spec expects `Program Files`. This MSI is `Scope="perUser"` and installs to `%LOCALAPPDATA%\SabrWare\Ayn` by design (`Installer/Product.wxs`). That is consistent with the Run key and the prior reinstall note, so it is not treated as a failure.

**Destructive steps performed (authorized by the audit brief):**
- Backed up `%LOCALAPPDATA%\Ayn` (145 files) to `C:\Users\User\AynBackup-20261201-174548\LocalAyn` **before** any change.
- Stopped the running Ayn process (PID 25208, started 4:59 PM) and uninstalled the previous package.
- Moved `e2e_results.log` out of the install folder into the backup folder, then removed the empty install folder.
- The user-data folder `%LOCALAPPDATA%\Ayn` was **not** modified by the uninstall/reinstall. The app has since written new logs and state to it (normal runtime behavior).

---

## Phase 2 — Onboarding, permissions, device-adaptive LLM

| Gate | Result | Reason |
|---|---|---|
| 2.1 Fresh-profile onboarding wizard, `permissions.json` mirror in Settings → Privacy | **NOT RUN** | Requires moving the user's real `%LOCALAPPDATA%\Ayn` aside and driving the wizard. Needs explicit go-ahead; the backup above exists. |
| 2.2 GPU VRAM / RAM detection and tier recommendation (3B / 8B / 14B) | **NOT RUN** | Not executed in this pass. Live model switching and download UI not exercised. |

---

## Phase 3 — UI/UX, branding, spacing

### 3.1 Views (dark theme) — **PASS (render)**

Captured by clicking each dock icon of the expanded notch; each view rendered distinctly. Files in `docs/qa-evidence/audit-run/dock01…dock14`.

Views: Home · System · Clipboard · Notes · Timer/Focus · Shelf/Files · To-Do · Settings · Screen Time · Mail · Calendar · Links/Files · Analytics/Bars · Calendar.

Spot-checked: **System** (CPU 4%, RAM 87%, Disk 1%, Wi-Fi, Volume), **Mail** ("Gmail is not connected. Add your address and App Password in Settings → Mail." — correct empty state).

**Not verified:** light "Acrylic Glass" theme (not switched — would modify settings); pixel-level spacing.

### 3.2 Monochrome branding and pet removal — **FAIL**

- **F1 (FAIL).** Pet-feature residues remain:
  - CLI entry points: `pet-acceptance-qa` and `pet-contact-sheet` commands (`src/Ayn/WindowsBuddy/Program.cs:483, 693–694`).
  - Log text `"pet watchdog: "` (`src/Ayn/WindowsBuddy.BuddyCapsule.Core/NotchStateMachine.cs:875`).
  - `"pet"` persistence category (`src/Ayn/WindowsBuddy.Services/PersistenceHelper.cs:887`).
  - **Not fixed:** the `"pet"` category may be needed to categorize existing user backup files, so removing it is a data-compatibility decision. The CLI commands and log text are safe to remove once you confirm.
- **Closed-notch Edge Light — FAIL (F2).** On every start the edge light throws `ArgumentException: The parameter is incorrect` and disables itself (`engine.log` 16:59:49 and 17:46:34 today). Root cause: `EdgeLightComposition.Path()` (`src/Ayn/WindowsBuddy.BuddyCapsule.Renderer/EdgeLightComposition.cs:382`) wraps a native `ID2D1PathGeometry` in a hand-written `GeometrySource`; `CompositionPath`'s WinRT marshaller then fails with `Object parameter must not be null` in `CompositionPath.Create`. The app does not crash, but the pulse feature is dead.
  - **Not fixed in this pass:** a correct fix needs either a valid ComWrappers CCW for `IGeometrySource2D` or moving the edge-light outline to WPF geometry. Both change the renderer, so this is your decision. Recommended: rewrite the outline using WPF `PathGeometry` on a transparent overlay. It's the lower-risk path.

### 3.3 Spacing / contrast (`20×16` padding, `14px` card gap, dock `16,14,16,16`, `ElevatedControlBrush`) — **NOT VERIFIED**

The UI is built in C# (the README says "imperative UI"), not XAML, so the XAML grep returned nothing. A C# grep for literal `Thickness(20,16)`, `Thickness(0,0,0,14)`, `Thickness(16,14,16,16)`, and `ElevatedControlBrush` also found **no literal matches**. That means the spec values may be expressed another way, or not at all. I did not confirm either way. Measuring rendered padding needs a UI-automation or layout-inspection pass. Not done.

---

## Phase 4 — Functional feature matrix

| # | Feature | Result | Evidence / reason |
|---|---|---|---|
| 1 | Shared location & Salat | **PARTIAL** | Code: default coordinates `23.8103, 90.4125` (`Extras/AynExtrasConfig.cs:22–23`, Dhaka); default method `KarachiHanafi` (`Extras/AynSalatService.cs:21`). The city fix that stops `"india"` is in place (`Extras/AynExtrasService.cs:204`, reverse geocode). **Differences:** the method label reads `Karachi · Hanafi` (spec: `Karachi (Hanafi)`) — cosmetic (F6). Live reverse-geocode and 6-time render NOT RUN (needs network and a Salat card screenshot). |
| 2 | Clock \| Weather page, wttr.in fallback | **NOT RUN** | Clock/weather card visible on Home (`23°, Clear Sky · Gulshan`). Pill switching, `wttr.in` fallback and DNS-failure simulation not executed. |
| 3 | Full-PC Screen Time (events 6005/6006/1074/42/1) | **NOT RUN** | Home shows `Screen Time 1h 40m` (`PC on since Mon 2:54 PM`). Event-log parsing not verified. |
| 4 | To-Do & 7-day expiry | **NOT RUN** | View exists in the dock sweep; add/complete/expiry not exercised (would change `todo.json`). |
| 5 | Mail IMAP / Calendar `.ics` / 10-min alert | **NOT RUN** | Mail empty-state verified. Requires credentials/feeds and network. |
| 6 | Mic / `Alt+V` / local STT + tools | **NOT RUN** | Requires microphone, audio and STT model. |
| 7 | AI coding telemetry & hook bridge | **NOT RUN** | Toggling this writes `~/.claude/settings.json` (with `.bak`). That is the user's live Claude Code config, so I need your go-ahead before running it. |
| 8 | Breaks / water / YouTube watchdog | **NOT RUN** | Time-based; not exercised. Unit-tested logic (`Ayn.Routine.Tests`, 9/9) passed. |

---

## Findings

| ID | Severity | Finding | Status |
|---|---|---|---|
| F1 | Medium | Pet residues in CLI (`pet-acceptance-qa`, `pet-contact-sheet`), log text, and `"pet"` persistence category. | Open — needs your decision on the persistence category. |
| F2 | **High** | Closed-notch Edge Light disables itself on every start (`CompositionPath` null marshal). Phase 3 gate fails. | Open — renderer change; recommended fix in §3.2. |
| F3 | Low | Hang dumps from earlier builds present (`hang-20261130-223355`, `hang-20261201-000006`, 2003 ms UI hang). Pre-existing, not reproduced in this pass. | Open — needs investigation with the paired minidumps. |
| F4 | Low | README says `Ayn.Agent.Tests` has 15 tests; the suite now has 53. README test counts are stale. | Updated in README below. |
| F5 | Low | 10 crash records from 11/30 (`InvalidOperationException`, tool `home`) remain in `logs\crashes\`. None since the 12/1 build. | Open — likely fixed by a later build; unverified. |
| F6 | Low | Salat method label `Karachi · Hanafi` vs spec `Karachi (Hanafi)`. | Open — cosmetic; say if you want the spec wording. |
| F7 | Medium | Repo copies `AynSetup\Ayn-Setup.msi` and `Installer\Ayn-Setup.msi` are **stale** (pre-existing modifications). The verified new build is at `C:\Users\User\AynBuild\Ayn-Setup.msi`. The MSI is 150.5 MB, over GitHub's 100 MB attachment limit (already noted in README). | Open — not overwritten; decide whether to sync. |
| F8 | Process | A stray `Ctrl+Shift+A` keystroke was sent to the focused window (Chrome) while I was trying to open the notch. No visible effect on the browser was observed. I switched to UI-scoped mouse clicks after that. Two full-desktop screenshots that captured personal browser content were deleted immediately. | Closed. |
| F9 | Privacy | `docs/qa-evidence/audit-run/` screenshots show the notch over the desktop background and the Home clipboard/notes/location widgets. They are untracked and **should not be committed as-is**. | Open — your call before any `git add`. |

## Evidence index

- `docs/qa-evidence/audit-run/dotnet-test-release.log` — test run (127/127).
- `C:\Users\User\AynBuild\install.log` — MSI install log.
- `C:\Users\User\AynBuild\Ayn-Setup.msi` — verified Release MSI (150.5 MB).
- `docs/qa-evidence/audit-run/03-ayn-window-crop.png` — captured window area (Chrome visible behind collapsed notch).
- `docs/qa-evidence/audit-run/04-after-notch-click.png` — expanded Home view.
- `docs/qa-evidence/audit-run/dock01…dock14.png` — dark-theme sweep of all dock views.
- Backup: `C:\Users\User\AynBackup-20261201-174548\LocalAyn` (145 files, pre-change snapshot of `%LOCALAPPDATA%\Ayn`).
- Engine log: `%LOCALAPPDATA%\Ayn\logs\engine.log` (EdgeLight errors at 16:59:49 and 17:46:34).

## Decisions needed

1. **F2 Edge Light:** approve the WPF-geometry rewrite (recommended) or a ComWrappers CCW fix?
2. **F1 pet residues:** remove the CLI commands and log text now? Keep or drop the `"pet"` persistence category (data compatibility)?
3. **F7:** sync the verified MSI into `AynSetup\` and `Installer\`, or leave the repo copies untouched?
4. **Phase 2 and Phase 4 #7:** approve a fresh-profile run (touches the real `%LOCALAPPDATA%\Ayn`, backup exists) and the `~/.claude/settings.json` hook toggle test?
5. **F9:** keep evidence screenshots out of git?

Nothing has been committed or pushed.

---

## Second pass — open items (2026-12-01)

Build under test: the MSI rebuilt from the current working tree (includes all changes below). Test run: `dotnet test -c Release` **134/134** (Routine 9, Agent 53, Ayn.Tests 72 including 7 new hook tests). Reinstall: hashes match, one uninstall entry `{66D27596-A1A0-4BF2-827C-B3285006C284}` 2.1.1.0.

### Fixed in this pass

| Item | Change | Verification |
|---|---|---|
| Salat label (F6) | `Karachi · Hanafi` → `Karachi (Hanafi)`, Shafi'i likewise (`Extras/AynSalatService.cs`) | Spec wording; no test asserted the old label |
| Onboarding Gmail page overflow | Connect button and status moved beside the App Password field; password field narrowed to 170 px so the trailing column fits the row; note folded into the row description | Onboarding QA step 5 bounds check passes |
| Onboarding QA stale (wrong flow) | QA still assumed a 5-step flow (Ready at index 4, last step index 4). Updated to the 7-step flow (Ready = index 6), loop covers all steps, Right/Left arrow expectations corrected, and one duplicate key press removed | **Onboarding QA: ALL PASSED, 262 checks** |
| Hook backup collision (new bug) | `ClaudeHookConfig.Backup()` used a per-second timestamp with overwrite disabled, so toggling hooks on and off in the same second threw `IOException`. Now millisecond-stamped with a collision counter | Regression test `Uninstall_removes_only_ayn_entries_and_keeps_user_hooks` |
| Hook logic unverified (Phase 4 #7, file part) | `SettingsPath` made settable (default unchanged) so tests run against a temp file; 7 new tests cover install into missing file, preserving the user's own hooks, idempotence, uninstall of only Ayn entries, no-op uninstall, invalid JSON never overwritten, backup restore | **7/7 pass.** Your real `~/.claude/settings.json` was not touched |
| Repo MSI copies (F7) | `AynSetup\Ayn-Setup.msi` and `Installer\Ayn-Setup.msi` replaced with the verified build (SHA-256 identical) | Hash check |
| Defaults QA verb (F-new) | `defaults-qa` is listed in the README but **has no implementation**; the command falls through and launches the GUI, which never exits. README entry is stale | Documented; verb not removed |

### Verified with the project's own QA verbs (throwaway profile `AYN_DATA_DIR`)

| Verb | Result | Comparison with committed HEAD |
|---|---|---|
| `onboarding-qa` | **PASS, 262/262** | — (was 12 failing, see above) |
| `theme-contrast-qa` | **PASS** — WCAG contrast across all themes | — |
| `theme-qa` | **PASS** — screenshots + listener/heap checks | — |
| `storage-qa` | Exit 0 | — |
| `edge-qa` | Exit 0; freeze check reports 0 hangs | — |
| `settings-qa` | **1 FAILED** (detail not printed by the verb) | Not run on baseline — unexplained |
| `run-notch-qa` | 10 of 14 pass; scenarios 2–5 fail (Copy, Charging, Wi-Fi, Media transients never appear) | **Identical failures on baseline HEAD** → pre-existing |
| `run-message-qa` | 30 pass, 2 fail (touch Brief: take-down, clear input) | **Identical on baseline** → pre-existing |
| `tab-switch-qa` | 7 checks fail, including a **4.0 s first-frame stall on Clock/Notes** | Baseline: 6 fail, same 4000 ms stall (on Notes) → pre-existing |
| `settings-nav-qa` | Fails: 33 switches show a flash frame; 1 of 749 switches ≥50 ms | **Identical on baseline** → pre-existing |

**Conclusion:** the notch transient, message touch, tab-switch, and settings-navigation failures are in the committed code, not introduced in this session. They are real open defects, and the 4 s first-frame stall is the most serious because it's a visible freeze.

### Hang report (F3, updated)

- One new hang report at 18:56:00 — 2.0 s UI-thread stall, `activated=False`, notch resting, **during the first cold launch after reinstall**.
- Three further launches with 40 s each: **0 hangs**. 90 s steady-state watch: 0 hangs.
- Not reproduced; cause not established (the UI-thread stack needs the paired minidump in a debugger). Left open as a watch item.

### Crash records (F5, updated)

- The 10 crash records from 11/30 are unchanged. **No new crash records** in any run this pass, and no `crash.log`.

### Still open (not done in this pass)

1. **Pre-existing E2E defects** listed above — notch transients, message touch flows, tab-switch stall, settings-nav flashes, `settings-qa` failure. Each needs its own diagnosis; the 4 s clock/notes stall is the priority.
2. **Edge Light CPU** — the WPF fallback redraws every frame; not measured.
3. **Phase 2 hardware tier** (3B/8B/14B detection and recommendation) — not run.
4. **Phase 4 live features** #2–#6 and #8 (time/network/audio/accounts), and the live bridge auth check (#7 authenticated vs unauthenticated requests). Hook *file* behavior is now unit-tested; the live bridge was not exercised.
5. **Pet persistence category** (`"pet"` in `PersistenceHelper`) — kept deliberately for backup compatibility; remove only after confirming no legacy files need it.
6. **Privacy (F9)** — `docs/qa-evidence/audit-run/` holds screenshots with clipboard/location/browser content. Untracked; keep it out of commits.
7. **MSI size** — 150 MB exceeds GitHub's 100 MB attachment limit (pre-existing).

Nothing has been committed or pushed.

## README update

See the "QA audit" entry added to `README.md`.

## Third pass — user-reported issues (2026-12-01)

| Report | Cause (verified) | Change | Verification |
|---|---|---|---|
| Screen time: "PC on since Mon 2:54 PM" after a 5 PM start | `PcUptime.ForDay` took the earliest start of any session touching the day, so yesterday's wake (14:54, running past midnight) was reported. | First start that happens *today*; a new boot always starts a fresh session. | 2 regression tests from the real event sequence; live card now shows **4h 11m, PC on since 4:58 PM** (`ui-20261201-1956/live-home-after-fix.png`) |
| App can't tell what music is playing | `MediaService` used `Type.GetType("…, ContentType=WindowsRuntime")`, which returns null on .NET 8, so media init never ran (no log line). Then `Assembly.Load("System.Runtime.WindowsRuntime")` fails because the self-contained publish lacks that DLL. | Use the compiled WinRT types directly; log init success/failure. | Log: `Media: Windows media session manager ready.` then `Media selected: … source=Brave`. Playback state was not checked (no music was playing). |
| Salat, water and 5-min rest reminders | Defaults on. | Break reminders (`BreakEnabled`), prayer notifications (`SalatEnabled`) and water reminders (`HydrationEnabled`) default off, with a one-time migration of saved settings (`ReminderPolicyVersion`). Switches remain in Settings. | Live `ayn_extras.json`: `breakEnabled:false`, `salatEnabled:false`, `reminderPolicyVersion:1`. |
| Terms & Conditions opened in a separate window | The full-text reader was a second `Window`. | Reader is hosted as an overlay inside the same Ayn window; Close/Escape restores the page. | Onboarding QA: `Terms: the agreement opens inside the Ayn window` and `closing the agreement returns to the same page` pass. Visual capture not taken. |
| Overlap: dock covers the Clock tab | The Clock & Weather content is taller than the 252 px content area. It scrolls, but the lower cards still stop at the dock edge. | Reduced the reserved bottom space only. **Still open:** the tab needs a more compact layout. | `clock-after-fix/` captures |
| Overlap: settings sidebar footer | Last nav item clipped at the scroll edge, which reads as overlap. | Hairline divider above the footer. | Captures `settings/sheet_settings_main.png` |

**Screenshots taken:** 113 dock views (5 themes) in `ui-20261201-1956/`, with contact sheets per theme, and 43 settings pages in `ui-20261201-1956/settings/`.

**QA results this pass:** `onboarding-qa` 263/263 pass · `settings-qa` 214/214 pass · `theme-qa clock` pass · unit tests 136/136 pass.

**Open:**
- Clock tab overlap (needs a compact layout).
- Four `theme-qa` contrast failures on the Files and AI Coding tabs. Both tabs are disabled by default, so the sweep captured the previous view. Not confirmed; needs a run with those tabs enabled.
- Pre-existing E2E failures from the earlier pass (notch transients, message touch flows, tab-switch first-frame stall, settings navigation flashes) remain open.

Duplicate Ayn uninstall registrations from successive reinstalls were removed; one entry remains.
