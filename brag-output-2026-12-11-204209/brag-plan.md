# Brag plan: Ayn 1.1.2, the Friday release

- **What it is:** a small notch at the top of the Windows screen. Hover it and your widgets open.
- **Who it's for:** Windows 10/11 users; this release speaks to people whose Friday has Jumu'ah in it.
- **What sets it apart:** it knows what Friday means. On Fridays, Dhuhr becomes Jumu'ah, at your own mosque's time.
- **Visual hook:** a calendar-flat "just Friday", answered by the real pill in the app: "Jumu'ah in 42m".
- **Tone:** `polished`, warm and unhurried. No jokes about prayer.
- **Caption:** Your PC thinks it's just Friday.

## Scope
- **No Bangla anywhere** (user request: that part isn't finished). No voice and no AI chat either.
- No claim about the reminder pop-ups: 1.1.2.md says they have not been watched live.
- Every UI image is the published 1.1.2 build, rendered at 3x from a throwaway profile by `work/harness`.
- Placeholder data: notes, to-dos, clipboard items and the prayer log are made up. City is Dhaka, the app's default.
  The clock page is set to 12:48, passed through the app's own countdown code.

## Visual idea
The sky behind the notch is the day: morning, noon, then Asr, Maghrib and Isha as each prayer is ticked, then night.
Black notch, Geist type (the app's font), monochrome UI. The only colour is the sky.

## Music
100 BPM (1 beat = 0.6 s = 18 frames), D major. Soft pad, plucked melody, round bass, light kick and shaker.
Clicks are plucks from the current chord. Chords change on the cuts.

## Storyboard: 38 beats, 22.8 s, 684 frames at 30 fps
| # | Beats | Time | Scene |
|---|---|---|---|
| 1 | 0-4 | 0.0-2.4 | **Hook.** Morning sky, resting notch. "Your PC thinks it's just Friday." |
| 2 | 4-9 | 2.4-5.4 | **Reveal.** Pointer hovers, notch opens on Home. "Meet Ayn, a notch for Windows." Click on the clock. |
| 3 | 9-14 | 5.4-8.4 | **Payoff.** Clock page; the pill lifts out: "Jumu'ah in 42m". "Ayn knows it's Jumu'ah." |
| 4 | 14-21 | 8.4-12.6 | **Mosque time.** Real setting: type 13:30, Save, "Saved." "Set your mosque's time." |
| 5 | 21-27 | 12.6-16.2 | **Tracker.** One prayer ticked per beat, sky moves to night, streak 6 to 7. "Mark all five. Keep your streak." |
| 6 | 27-31 | 16.2-18.6 | **The rest.** Notes, to-dos, clipboard, focus timer: one real tab per beat. |
| 7 | 31-38 | 18.6-22.8 | **Outro.** Notch closes. Logo, "Ayn", "Free for personal use on Windows 10 & 11", GitHub address. |

Each scene's old content is gone before the new content starts.
