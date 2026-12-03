# Hyperframes Composition Brief: Ayn (العين)

## Objective
Create a short, quiet launch-style brag video for Ayn, a Windows 11 notch utility by SabrWare, to share on the project's GitHub.

## Output
- Composition directory: `composition/`
- Rendered video: `brag.mp4` (one level up from `composition/`)
- Format: landscape — 1920x1080, 30 fps
- Duration: 23 seconds

## Source Material
- Project root: `Ayn/Ayn`
- Primary files read: `README.md` (tagline, features, privacy and licence statements), `LICENSE`, `assets/brand/sabrware-logo.png`, `docs/screenshots/panels/salat_PureBlack.png`, the Ayn mark from `logo/gemini-svg.svg`
- Product name: Ayn (العين)
- Tagline / strongest claim: "A minimalist, local-first Windows 11 notch utility and AI assistant by SabrWare."
- Key UI or visual moment to recreate: the Salat panel screenshot (real app, PureBlack theme), shown as-is
- Copy that must appear verbatim:
  - "A small notch at the top of your screen." (README: "a small notch at the top centre of the Windows screen")
  - "A minimalist, local-first Windows 11 notch utility and AI assistant."
  - "Prayer times, computed on your device."
  - "Local AI chat and voice."
  - "Push-to-talk: Alt + V."
  - "No Ayn server." / "No account." / "No telemetry." (README: "There is no Ayn server, no account, no telemetry")
  - "Ayn is by SabrWare. All rights reserved." / "Non-commercial use only."
- Arabic name: not rendered. The bundled Geist font has no Arabic glyphs, so the Arabic name is left out of the film.

## Creative Direction
- Tone preset: polished
- Creative direction: quiet premium product film; the notch as hero; restraint over noise
- Interpretation: fewer scenes, longer holds, confident eases, no gimmicks
- Angle: a very small thing that does a lot, that keeps everything on the user's machine
- Hook: the notch drops in at top centre (0–0.8s); the sentence settles under it
- Outro / punchline: the SabrWare logo, then the rights line
- Avoid:
  - Generic SaaS language
  - Abstract filler visuals
  - Unrelated visual redesign
  - Any personal data: the Wi-Fi QR and the password-visible settings screenshots are NOT used

## Visual Identity
- Background: #000000
- Text: #F2F2F2
- Accent: #829D94 (sage, from the SabrWare logo)
- Brand dark: #31484E (shapes only)
- Display font: Geist SemiBold (bundled, `assets/fonts/`)
- Body font: Geist Regular (bundled, `assets/fonts/`)
- Visual references from the project: the notch silhouette, the Ayn mark, the Salat panel, the SabrWare logo

## Storyboard
Use the storyboard in `brag-plan.md` as the creative contract.

Scene summary:
1. Hook — 3.0s — "A small notch at the top of your screen."
2. Reveal — 4.0s — Ayn mark, name, tagline
3. Show the thing — 4.5s — Salat panel screenshot and caption
4. Local AI — 3.0s — two lines, sequential
5. Privacy — 3.0s — three words, sequential
6. Outro — 3.5s — SabrWare logo and rights line

## Audio
- Audio role: warm bed, sparse
- Audio arc: music fades in under the hook, stays low under the copy, fades out under the logo
- Music: `assets/music/bed.mp3` (source: `happy-beats-business-moves-vol-1-by-ende-dot-app.mp3`, bundled with `/brag`)
- Music treatment: data-volume 0.35; fade-in 0.5s; fade-out 1.5s ending at 21s
- Music cue guidance: preset read (120.19 BPM; strong cues from 16.02s track time). Not beat-locked: the readable text takes natural timing.
- Audio-reactive treatment: none
- Audio-coupled moments: none
- SFX selection guidance: none (restraint)
- SFX analysis guidance: not applicable
- Exact SFX choice: none
- Audio files: `assets/music/bed.mp3`

## Hyperframes Instructions
Follow the Hyperframes contract: `class="clip"`, `data-start` and `data-duration` on every timed element; `window.__timelines["main"]` registered; no network fetches, no `Date.now()`, no `Math.random()`; local assets only (GSAP is vendored at `assets/vendor/gsap.min.js`, fonts at `assets/fonts/`); run `npx hyperframes check` before render; render to `../brag.mp4`.

Requirements:
- Show at least one real UI element from the source project (the Salat panel).
- Keep all text readable in the final render: at least 0.8s settled for short labels, about 0.3s per word for sentences, and at least 1.2s for the hook sentence.
- Keep the video within 15–25 seconds (23s).
- Music layer present, as planned.
- Run `hyperframes check` before render.

## Grounding of claims
Every line of copy comes from the README, LICENSE or the app's own Settings footer (`© SabrWare. All rights reserved.` and "Non-commercial use only"). No invented claims. The share caption is also a paraphrase of the README tagline and features.
