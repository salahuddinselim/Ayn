# Ayn 2.1.1 — full check and build report (2026-11-30)

## Build outputs
- Installer: `Installer\Ayn-Setup.msi` (142.6 MB, self-contained, win-x64, per-user). Version 2.1.1.0.
- Application: `AynSetup\app\Ayn.exe` (file version 2.1.1.0) and the runtime files beside it. The exe needs that folder. Ship the MSI.
- Unit tests: 55 pass. Installed DLL matches the latest build.

## Logo and icons
- Correct logo: the two white pills on black (`src\Ayn\ayn-logo.png`, `ayn-logo.ico`). It is used by the exe, the MSI, and the notch header (verified on screen).
- Stale: `src\Ayn\app.ico` is an old mascot face. Nothing references it. Not deleted; remove it if you agree.
- Fixed: the tray icons (`Ayn.Brand.tray-dark.ico`, `tray-light.ico`) were blurry, and the light one was white on black. Regenerated from the real logo at 16/20/24/32 px. Dark version is white on transparent; light version is near-black on transparent. Embedded in the exe.

## Flows verified on screen
1. Install: MSI installs and the app starts with no new crash.
2. Notch: header logo, header gear (opens Settings), close.
3. Dock tools (14 opened and captured): Home, System, Clipboard, Notes, Timers, File Shelf, To-Do, Clock & Weather (Clock and Weather buttons), Doc Converter, Mail, Screen Time, Calendar, AI Coding, QR & Wi-Fi.
4. Settings pages (10 captured): General, Notch, Appearance, Modules, Live Activities, Privacy, Breaks & Meals, Salat Times, Google Calendar, Mail. Earlier: AI Models.
5. Alerts: the break (walk) alert shows on the Ayn card (captured). Its 60-minute setting matches Settings → Breaks.

## Not verified / not done
- Header palette and mic buttons, and the header close X: not clicked. The mic would start a recording.
- Settings pages not captured this round: To-Do List, Wi-Fi QR, Updates, About, AI Models.
- Prayer, water and meal alerts at their real times: not confirmed on screen.
- Google Calendar and Mail: "Connect with Google" needs a Google client ID, which is not set on this PC.
- First-run onboarding and the Terms reader: not re-run this round (already accepted on this PC).
- Drag and drop into Doc Converter: not performed.
- Agent approval card: not triggered.
- Hold-to-talk for Alt+V: not built.

## Problems found
1. **Duplicate "Ayn" entries** (about 70) in the machine-wide uninstall registry, from earlier reinstalls. Cleanup needs an elevated command.
2. **Uninstall of the old build fails (exit 1605)**: the MSI product code changes each build, so the new install sits beside the old registration. The packaging needs a stable product code with a proper upgrade.
3. **Edge Light "beat" disables itself** when no media session is playing (log: "[Beat] disabled after error"). It is a degraded state, not a crash.
4. **QR & Wi-Fi tab** shows one bordered field and two buttons with no labels. It may be incomplete.
5. **Clock page**: London and New York rows still need scrolling above the dock.
6. **Windows notifications**: the tray bell shows a slash, so Windows notifications appear to be off. Ayn's alerts now also show on the Ayn card, so they still reach you.
7. **Prayer alerts** were blocked while idle. Fixed in code; not confirmed at a real prayer time.

## Changes made this round
- Tray icons regenerated (fix above).
- Built the 2.1.1 publish and MSI. Installed the MSI over the current build.
- Walk and break alert wording fixed for singular and plural.
- Diagnostic log line added to the break timer ("[Break] idle=… workSec=… onBreak=…"). Remove later if noisy.
- Work interval restored to 60 minutes after the test.