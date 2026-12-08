# Brag plan: Ayn 1.1.1

## The questions
- **What is it?** Ayn is a small notch at the top of the Windows screen. Hover it and a panel opens with your widgets.
- **Who is it for?** Windows 10 and 11 users who want glanceable widgets (system, clock, focus timer, clipboard, notes, music) without opening apps.
- **What sets it apart?** It brings the "notch" idea to Windows, it runs on your PC with no account, and it's free for non-commercial use.
- **Most impressive claim (verified)?** One hover opens a full widget panel from a pill at the top of the screen, in four looks, at any of three spots along the top edge.
- **Visual hook:** a black pill drops into the top of an empty screen and opens into the real Home panel.
- **Real UI shown:** the real open notch on Home in all four themes, the real music-player control in both states, and the real Appearance page in Settings. All were captured from the 1.1.1 build.
- **Tone:** `app-store` with a polished edge: monochrome, clean feature cards, smooth slides.
- **Share caption:** "Ayn puts a notch at the top of your Windows screen. Hover it for your widgets."

## Scope rules for this video (from the user)
- Show only features that were tested and verified in this release. **No Bangla language support, no voice, no AI chat claims.**
- What is shown, and how it was verified:
  - Open panel on Home: the real capture from the 1.1.1 build (resting-layout-qa promo pass).
  - Four looks (Pure Black, Ember Dark, Vivid, White): theme-qa, theme-contrast-qa, and settings-qa contrast on all four.
  - Position Left / Center / Right: resting-layout-qa, 16 px from the edge, opens on screen.
  - Music player play/pause states: MediaPlayStateTests plus renders.
  - "No account needed" and "free for non-commercial use": the EULA text shown in the app (sections 1.2 and 2.4).
- Privacy: no personal data. The widget shots come from a fresh sandbox profile with media hidden. The player uses the placeholder "Song title / Artist".

## Visual identity (from the app)
- Background #000 to #0E0E10, panel ink #FFFFFF, muted #9A9AA0 (Settings TextSecondary family).
- Font: Geist (SemiBold for display, Regular for body), the app's own files.
- Logo: `ayn-appicon.svg` (a black rounded square with two white bars).
- Motion: notch-like easing, quick in and soft settle. Monochrome throughout; colour comes only from the real Ember and Vivid screenshots.

## Music
- 120 BPM, 1 beat = 0.5 s, 4/4, key A minor (Am, F, C, G). A soft kick, a closed hat on off-beats, a warm sub bass, and a plucked arpeggio over a pad.
- Effects: a soft filtered "whoosh" one beat before each scene cut, and a low "tick" in A on UI moments (play/pause, position changes), mixed under the music.
- Every cut lands on a beat (multiples of 0.5 s). Fade-in over 0.25 s, fade-out over the last 1.5 s.

## Storyboard (21.0 s = 42 beats at 30 fps = 630 frames)

| # | Time | Beats | Scene |
|---|---|---|---|
| 1 | 0.0–2.5 | 5 | **Hook.** A dark screen top edge. A black pill (resting notch, time "9:41") drops in at top centre. Big text fades up below it: "Windows, meet the notch." |
| 2 | 2.5–6.0 | 7 | **Reveal.** The pill grows into the real Home panel (Pure Black capture). Caption: "Hover the top of your screen. Your widgets open." Labels pop in on System, Focus and Notes. |
| 3 | 6.0–10.0 | 8 | **Highlight 1: four looks.** The panel changes on the beat: Pure Black, Ember Dark, Vivid, White, with a name chip for each. Caption: "Four looks. Now with White." |
| 4 | 10.0–13.5 | 7 | **Highlight 2: position.** A wide top-of-screen strip; the pill slides Left, then Center, then Right, with each label lighting up. Caption: "Left, center or right. Your call." |
| 5 | 13.5–16.5 | 6 | **Highlight 3: player.** The real player control: playing (pause bars), a simulated click, then paused (play triangle, "Paused · Artist"). Caption: "Playing or paused, at a glance." |
| 6 | 16.5–21.0 | 9 | **Outro.** Ayn logo, "Ayn", "Free for Windows 10 & 11 · No account needed", "Download: github.com/salahuddinselim/Ayn", and "By Salah Uddin Selim · salah-uddin-selim.vercel.app". Holds to the end. |

Transitions: old content out over 0.2 s, then the new content in, never a muddy crossfade. Scene 3 swaps panels with a short wipe on each beat pair (one look per 2 beats = 1.0 s, readable).

Reading time: each caption has at most 8 words and is fully on screen for at least 2.4 s.
