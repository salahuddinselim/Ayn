# Ayn — Product Reality (v2.1.1)

Ayn is a Windows desktop **notch** with tool tabs. It is not a chat application.

## Implemented and used through the UI
- **Notch**: resting pill, expanded capsule, dock with a sliding indicator (white in the dark themes, black in Silver). Themes: Silver, PureBlack, EmberDark, Vivid, Glass.
- **Dock tabs (23):** Home, Settings, Clipboard, Notes, Timers, To-Do List, File Shelf, Ayn Drop, File Converter, Doc Converter, Weather, Clock, Breaks & Meals, Salat Times, Screen Time, QR & Wi-Fi Share, Calendar, Units, Links, Message, AI Coding, Emoji, Notch Contour, System.
- **Settings (12 pages):** General, Notch, Appearance, Modules, Live Activities, Privacy, Breaks & Meals, Salat Times, To-Do List, Wi-Fi QR, Updates, About. Search covers pages and rows.
- **Onboarding:** welcome, legal acceptance (EULA), ready page. No sign-in.
- **Start with Windows:** a Settings toggle, off by default.

## Code only (not driven by any screen)
- **Local AI agent** (`Ayn.Agent`, `Extras/AynAgentHost.cs`): Ollama client on `localhost:11434`, SQLite session store, tool registry, PowerShell sandbox behind an approval prompt. `AynAgentHost.Start()` runs on every launch in the background, so its session file is created even though no UI sends messages.
- **Kokoro TTS / System.Speech**: voice output code exists; no screen triggers it.

## Not implemented
- Chat screen, voice input, speech recognition, Bangla/Banglish handling.
- Tasks screen (only the To-Do List tab), habits, daily planner.
- Model management screen.
- Google Calendar (only local events and read-only `.ics` feeds).
- Analytics and revenue connectors (removed in Sprint 1).

Any of the above needs explicit approval before it is built.
