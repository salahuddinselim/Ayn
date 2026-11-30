# Manual test report — Ayn (2026-11-30)

Method: the app was driven through its own screen (notch dock, header buttons, Settings), with full-screen and zoomed
screenshots taken after each step. Screenshots: `docs/qa-evidence/manual/`. Build: installed DLL matches the build.
Unit tests: 55 pass.

## Dock tools (13 tools opened in turn)

| Tool | Result |
|---|---|
| System | OK. Power, network, performance and volume cards render. |
| Clipboard | OK. |
| Notes | OK. |
| Timers | OK. Focus/break controls render; the "Break 05:00 next" line sits clear of the skip button. |
| File Shelf | OK. |
| To-Do | OK. |
| QR & Wi-Fi Share | Shows one bordered field and two buttons (Generate QR, Save PNG). No labels or preview are visible, so the form may be incomplete. **Not confirmed as a bug**; check against the intended design. |
| Clock & Weather (Clock) | Fixed in this round: the lower cards were hidden under the dock. The clock page now scrolls, the hero is shorter, and the prayer pill sits beside the date. The Dhaka and UTC rows and the Focus card are visible. **Still open:** the London and New York rows need scrolling because the notch is too short for all four rows above the dock. |
| Doc Converter | Fixed: the title appeared twice; now once. Drop zone and rounded dropdown render. The drag-and-drop itself was not performed. |
| Mail | OK. Shows "Connect Gmail" because no Google sign-in exists on this PC. Unread badge and mail list not tested with real data. |
| Calendar | OK. Agenda and reminders render. |
| Screen Time | Fixed in this round: the widget now shows full-PC time (10h 44m at the time of testing), matching the home card. |
| AI Coding | OK. The "By agent" list is a scrollable list, so the last row is cut at the edge by design. |

## Other areas

| Area | Result |
|---|---|
| Home card | OK. Screen time 10h 43m, system, clock & weather, focus, clipboard, notes. |
| Settings window | Opens over the Ayn page and closes from its X button. AI Models page renders. Other pages not walked through. |
| Header gear / close | Work. |

## Not tested in this round

- Onboarding (first-run) flow and the Terms and Conditions reader. The reader was placed in the previous round but was not re-opened here, since the agreement is already accepted on this PC.
- Actual drag-and-drop of a file into Doc Converter.
- Weather wttr.in fallback (main source is working; fallback not triggered).
- Mail and calendar alerts with real Google data (no sign-in on this PC).
- Agent approval card (Agent prompts switch is off on this PC).
- Hold-to-talk for Alt+V (not built).
- Registry cleanup (needs an elevated command).

## Known issues still open

1. **Clock page height:** the London and New York world-clock rows need scrolling. Fix would be a shorter layout or a taller notch.
2. **QR tool layout:** appears incomplete, needs a design check.
3. **Error folder screenshot:** the image you mentioned ("divs over other divs") is not in `C:\Users\User\Desktop\Ayn\error`. The only file there is from 20:27 and has already been addressed. If you meant a different folder or file, send it again and I'll check it.

## Notes on the test method

- The notch collapses when the pointer leaves it, so a few clicks during the run landed in other windows (File Explorer, the browser). Single clicks only selected items; nothing was opened or changed.