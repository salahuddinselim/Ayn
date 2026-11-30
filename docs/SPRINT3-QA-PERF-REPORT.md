# Sprint 3 — QA and performance report (v2.1.1, 2026-11-30)

**Environment:** Windows 11 Pro 10.0.26300 (dev build), desktop session, fresh disposable profiles (`AYN_DATA_DIR`). Real user data was backed up to `C:\Users\User\AynBackup-20261130-004806` (81 files) and not used by any test.

## Corrected QA baseline

| Item | Before | Correction | Evidence now |
|---|---|---|---|
| Dock pill probe | searched dark grey (30–90); the pill is white | probe uses `ThemeTokens.DockPill` | PureBlack ×3 and Silver ×3 (light): 0 switches off; layout check 0 off |
| Subscription baseline | taken at switch 1, before tabs loaded | every tab warmed, then baseline | 20 switches 91→91; 60 switches 91→91; 100 switches 91→91 (managed memory fell, handles flat) |
| 40-switch subscription run | reported as a leak | not a steady climb | 91→106 in 4 of 4 runs, returning to 91 at 60 and 100 switches. **Transient; no steady growth.** Cause not fully identified (likely weak-reference/GC timing of subscriber objects). Check kept strict. |

## Product defect found and fixed
- **Mojibake in visible text** (about 50 literals in 3 files): UTF-8 read as Windows-1252, for example `Â°C`, `Â·`, `â€”`. An intermediate repair attempt double-encoded those files; that was reversed by a lossless recovery, then re-verified. Visible text is now correct in the Settings General and Updates screens.

## Test results (installed build, after reinstall)

| Test | Result |
|---|---|
| settings-qa | ALL PASSED |
| onboarding-qa | ALL PASSED |
| defaults-qa, theme-contrast-qa, theme-qa | PASSED |
| run-notch-qa | 14/14 |
| run-message-qa | 32/32 |
| tab-switch-qa dock check (source build) | pill on the selected icon for all switches, dark and light |
| settings-hover-qa | PASSED |
| settings-nav-qa | 1 of 599 switches ≥ 50 ms (baseline also 2 of 599) |
| edge-qa | 120 FAIL: the edge light is off on this build (managed geometry wrapper marshals to null). Known, open. |
| Unit: Routine / Agent | 9/9 · 15/15 |

## Startup (installed build, fresh profile, 3 launches, from the app's boot log)
- First notch render: **0.91 s, 1.05 s, 1.52 s** after process start. Interactive: 0.97–1.56 s.
- Working set at 25 s: 205–207 MB (includes tab warm-up).

## Memory and CPU (installed build, fresh profile, idle)

| t | Working set | Private | Threads | Handles |
|---|---|---|---|---|
| 5 s | 189 MB | 104 MB | 30 | 1013 |
| 30 s | 206 MB | 112 MB | 28 | 1026 |
| 60 s | 206 MB | 121 MB | 23 | 937 |
| 90 s | 208 MB | 122 MB | 22 | 931 |
| 120 s | 27 MB (Windows trimmed) | 122 MB | 22 | 931 |

- Private memory rises for about a minute, then stays flat. Idle CPU over the last 30 s: **0.68%** of one core (other runs measured 0.4% and 0.7%).
- **Not measured:** memory during interaction beyond tab switching, theme switching, minimize/restore, long sessions, and shutdown. These need a desktop session with repeated input.

## Not tested (no desktop interaction available in this session)
- Resize, Windows display scaling, multi-monitor, minimize/restore cycles.
- Windows restart and autostart at logon.
- Upgrade over an older version. A same-version reinstall was tested: uninstall, rebuild, install, user data kept.

## Security review (static, this sprint)
- No hard-coded secrets; no certificate-validation bypass.
- LAN share server (port 8787): starts only on user click, 5-minute lifetime, GUID token, Host-header check. Acceptable.
- Links tab: only `http`/`https` reach the shell; input without a scheme gets `https://`. Acceptable.
- `ConnectorKit.OpenUrl` runs URLs through the shell but has **no callers** (dead code, Low). Recommend removal.
- Process launches: 36 sites matched by pattern. Those with dynamic arguments are the approval-gated agent sandbox and the Links URL opener above. No Critical or High findings in what was reviewed.
- Not reviewed in depth: the PowerShell sandbox allow-list, backup/restore import validation, dependency vulnerability scan.

## Known open issues
1. Edge light off on this build (managed geometry).
2. 40-switch subscription transient, cause not fully identified.
3. Settings copy for "Start Ayn when Windows starts" is long and refers to Windows account settings. Needs a copy review; not changed.
4. Dead `ConnectorKit.OpenUrl`.
