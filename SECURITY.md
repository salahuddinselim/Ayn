# Security & Privacy

## Local-first model

Ayn is designed to run locally on Windows:

- No Ayn server, no account, no telemetry, no cloud AI.
- Local AI chat/voice uses local runtimes/models (model/runtime downloads happen only when user-initiated/consented).
- Optional network features are limited to user-used features (e.g., weather, mail/calendar sync, model downloads, Drop while active).

## Data & secrets

- Credentials/tokens are stored DPAPI-encrypted (`CurrentUser`) in `%LOCALAPPDATA%\Ayn\vault.dat`.
- User memory is stored locally at `%LOCALAPPDATA%\Ayn\memory\user-memory.json` and is saved only when the user explicitly asks/edits it.
- Sensitive data should not be written to logs or plain settings.

## Process safety

- Child processes are started via `AynProcessWrapper` / validated start info.
- Executables must be existing `.exe` files under allowed roots (resolved full path; no symlink/junction escape).
- No shell execution; args passed as separate values (no NUL/line breaks).
- Secret-like environment variables are removed from child environments.
- Output is capped; run-to-completion children are killed with process tree on timeout.
- Local inference (`llama-server.exe`) is bound to `127.0.0.1` on a free port.

## Drop (LAN file transfer)

- Runs only while active (`Ayn.exe --drop-host`).
- Intended for private local networks; uses QR + 4-digit PIN and transfer limits/lockout protections.

## Reporting a vulnerability

Please report security issues responsibly by email:

- **contact@modistudio.online**

Include:
- affected version (e.g., `1.1.1.0`, shown at the bottom of the Settings sidebar)
- impact and threat scenario
- reproduction steps / proof of concept
- any suggested fix

Please do **not** open a public issue for sensitive vulnerability details before a fix is available.
