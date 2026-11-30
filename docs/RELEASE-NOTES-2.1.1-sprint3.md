# Release notes — Sprint 3 (v2.1.1)

## Product-code changes
- Visible text fixed: degree signs, middle dots, em dashes, curly quotes, and ellipses in Settings, Drop, the clipboard privacy text, and the Updates build string (mojibake, about 50 literals in 3 files).
- Edge light: the compositor interop cast and desktop-target casts were rewritten to use COM vtables. The light still stays off on this build (open). The WPF per-frame fallback remains disabled.
- Settings: the "Start Ayn when Windows starts" search entry matches the real row title; "login" added as a keyword.
- Data-clear queue: journal fields are properties, so they serialize; queued clears merge; duplicate targets are collapsed.
- Onboarding: no sign-in step. Launch at login is removed from onboarding and kept in Settings.
- Updates page: renamed from "License & Updates".

## QA-only changes
- Dock pill probe matches the theme's real indicator colour.
- Tab-switch test warms every tab before its baseline; per-subscription delta output restored.
- Settings and EULA QA expectations updated (12 pages, 11 sections, EULA version 2.0, row title, built-in EULA check).

## Documentation
- docs/PRODUCT-REALITY.md, docs/SPRINT3-QA-PERF-REPORT.md, docs/AI-CHAT-PROPOSAL.md, docs/APP-CHECK-2026-11-29.md, AynSetup/README.txt.

## Known issues
- Edge light off on this Windows build.
- Subscription count transient at 40 switches (not a steady leak).
- Dead `ConnectorKit.OpenUrl`.
- Settings copy for autostart is long.
- Not tested: resize, scaling, multi-monitor, minimize/restore, Windows restart, upgrade install.
