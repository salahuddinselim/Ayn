# Brag Plan: Ayn (العين)

## What is this app?
Ayn (العين) is a local-first Windows 10/11 notch utility and AI companion by SabrWare. It sits at the top centre of the screen and gives you quick actions, routines, and a local AI chat/voice assistant that runs on your PC.

## The angle
A crisp, premium launch film for a small Windows notch that does real work locally: fast actions, local AI in English/Bangla/Banglish, and privacy-first architecture. The tone is confident and product-led, not generic SaaS.

## Hook (first 2-3 seconds)
Pure black canvas. A subtle glass rim catches light. The Ayn mark appears at top centre with "Ayn (العين)" and "v1.0.9.0". The first line lands: "Local-first Windows notch utility & AI companion."

## Key moments (the middle)
- Notch dock / quick actions: show the notch as launcher with quick actions (Notes, To‑Do, Breaks, Salat times) and command routing examples like `whatsapp kholo` / safe open-close behavior.
- Local AI + voice + Bangla/Banglish: on-device inference via out-of-process `llama-server.exe` (127.0.0.1), local voice/Bangla TTS (`tiny-swara` + `espeak-ng.exe`), and natural English/Bangla script/Banglish commands (`mone rekho`, `bhul jao`).
- Privacy-first architecture: local storage under `%LOCALAPPDATA%\SabrWare\Ayn\`, DPAPI-protected `vault.dat`, masked secret handling, no Ayn server/no account/no telemetry. Release build verified.
- Builder credits: full credit to Claude and OpenCode for helping with the coding and implementation.

## Outro / punchline
Ayn + SabrWare logos, GitHub and portfolio links, and a concise license footer: Non-Commercial Use Only EULA (v2.1, Clause 6 preserves prior MIT release rights) with third-party notices (llama.cpp MIT, Qwen2.5 / tiny-swara Apache-2.0, espeak-ng GPL-3.0).

## User flow worth showing
Entry (notch at top of screen) → open/command action (quick action / Banglish command) → result (local assistant/routine response). Because Ayn is a native WPF app (no web page), the "show the thing" moment uses a real in-repo product screenshot (Salat panel) plus product-accurate UI mock panels built from actual app copy/features.

## Tone
- Preset: polished
- Creative direction: crisp, high-impact, premium monochrome/glass product launch; confident, local-first, no cloud bloat.
- Interpretation: sharp cuts, clear typography, restrained motion, dark glass surfaces, white text, subtle glow. No gimmicks.

## Format: landscape - 1920x1080
## Duration: 52 seconds (explicit user-requested ~45–60s; scenes sum to 52)

## Visual identity (from the project)
- Background: #000000
- Surface/glass: rgba(255,255,255,0.06) with subtle border rgba(255,255,255,0.14)
- Text: #F5F5F5 / #FFFFFF
- Muted text: #B8B8B8
- Accent: #8FA79E (sage, sampled from SabrWare brand feel; used sparingly)
- Display font: Geist SemiBold (bundled)
- Body font: Geist Regular (bundled)
- Strongest visual elements: notch silhouette, Ayn mark, Salat panel screenshot, command chips, local-AI/privacy cards

## Share copy (final: share-copy.txt)
Ayn (العين) v1.0.9.0 — a local-first Windows notch utility & AI companion by SabrWare. Local AI chat/voice, Bangla/Banglish commands, routines, and privacy-first storage. No Ayn server, no account, no telemetry. https://github.com/salahuddinselim/Ayn

## Audio direction
- Role: modern, confident, understated tech bed
- Music: happy-beats-business-moves-vol-1 (bundled CC BY 4.0 track), low under copy
- Music treatment: fade in 0.5s; volume 0.22; fade out over final 2.0s
- Music cue guidance: preset available; not beat-locked. Readability and pacing take priority.
- Audio-reactive treatment: none (keeps render deterministic/simple)
- SFX posture: none. Clean cuts and motion carry energy.
- Audio-coupled moments: none
- Restraint rule: no SFX over text; no loud peaks during hook or credits

## Storyboard

### Scene 1 - Cold open & identity - 6.0s
Black/glass canvas. Notch silhouette appears at top centre. Ayn mark (`ayn-256.png`) fades in. Text: "Ayn (العين)" and "v1.0.9.0". Then "Local-first Windows notch utility & AI companion." SabrWare emblem appears small as creator mark.
Audio intent: quiet confidence
Transition: soft cut

### Scene 2 - Notch dock & quick actions - 9.0s
Show stylized notch dock with action chips: Notes, To‑Do, Salat times, Breaks. Command line examples animate in: `whatsapp kholo` → open; "close safely (no force-kill)". Emphasize quick keyboard/command routing.
Audio intent: momentum
Transition: clean slide

### Scene 3 - Local AI, voice & Bangla/Banglish - 9.0s
Split/card layout: "On-device inference" with `llama-server.exe` (127.0.0.1, out-of-process). "Offline voice / Bangla TTS" with `tiny-swara` + `espeak-ng.exe`. Command/chat chips: `mone rekho`, `bhul jao`, "English / বাংলা / Banglish". 
Audio intent: capable, modern
Transition: clean cut

### Scene 4 - Privacy-first architecture - 8.0s
Cards: `%LOCALAPPDATA%\SabrWare\Ayn\` local storage, DPAPI `vault.dat`, masked secret handling, local-first memory. Footer: "No Ayn server. No account. No telemetry." "Release build verified."
Audio intent: trust, calm
Transition: soft cut

### Scene 5 - Builder credits - 6.0s
Dedicated credit card: "Built by SabrWare (Salah Uddin Selim)". "Full credit to Claude and OpenCode for helping with the coding and implementation."
Audio intent: proud, warm
Transition: clean cut

### Scene 6 - End card, links & license - 14.0s
Ayn logo + SabrWare logo. Links: github.com/salahuddinselim/Ayn and salah-uddin-selim.vercel.app. License footer: "Non-Commercial Use Only EULA (v2.1). Clause 6 preserves prior MIT release rights." Third-party: "llama.cpp MIT · Qwen2.5 / tiny-swara Apache-2.0 · espeak-ng GPL-3.0". Hold for readability; music fades.
Audio intent: settled close
Transition: fade to black

**Total:** 52.0 seconds
