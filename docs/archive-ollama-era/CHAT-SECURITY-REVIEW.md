# Chat security review (Sprint 4)

**Type: self-review by the implementing engineer.** The brief asks for an independent review by a separate reviewer. That has not happened. Treat these findings as a checklist for that reviewer, not as a sign-off.

## Scope reviewed (from source)
`ChatController.cs`, `ChatStore.cs`, `LazyService.cs`, `AynAgentService.cs` (changed paths), `AssistantTool.cs`, `AssistantChatAdapter.cs`, `AynAgentHost.cs` (lazy accessor).

## Findings
| # | Severity | Finding | Status |
|---|---|---|---|
| 1 | Medium | Chat history is stored **unencrypted** in `%LOCALAPPDATA%\Ayn\agent\chat.db`. Protection is the Windows user profile ACL, the same as notes and clipboard history. | Open. Decision needed: accept, or add DPAPI like the clipboard store. |
| 2 | Medium | The chat reaches the agent's **tool registry**, including the PowerShell sandbox. A reply can ask for a tool call. | Mitigated: the sandbox needs an explicit approval click and a read-only allow-list (existing controls). Not re-audited. |
| 3 | Low | Chat text is sent to a **local** model only (`localhost:11434`). No cloud fallback exists in code. | Verified by code reading. |
| 4 | Low | Error text shown to the user does not include message content. The tab logs only the exception type. | Verified by code reading. |
| 5 | Low | `SensitiveDataGate` is **not** applied to chat display history, so a message containing "password" is stored in full. This is intentional (the user's own text), but it means the history contains whatever was typed. | Documented. |
| 6 | Low | The chat store uses parameterized SQL. A unit test stores SQL-looking text literally. | Verified by test. |
| 7 | Low | `ConnectorKit.OpenUrl` (unrelated, dead code) still runs URLs through the shell. | Not in this sprint's scope; recommend removal. |
| 8 | Info | Prompt injection: a reply can contain instructions. The only action path is the tool registry, so finding 2 is the relevant control. Generated text is shown as plain `TextBlock` text, not markup, so HTML is not interpreted. | Verified by code reading. |
| 9 | Info | The chat database uses WAL journal mode. A crash can leave `-wal` and `-shm` files next to `chat.db`; SQLite recovers them on next open. | Observed in design; not crash-tested. |
| 10 | Info | Deleting a conversation deletes its rows, but SQLite free pages and WAL contents may keep the old text on disk until checkpoint or vacuum. | Open. Recommend `VACUUM` after delete if deletion must be physical. |

## Not reviewed
- Dependency vulnerability scan (no new packages were added in this sprint; OllamaSharp and Microsoft.Data.Sqlite are existing).
- The PowerShell sandbox's allow-list (existing code, not changed).
- Backup and restore of `chat.db` (the existing backup covers `%LOCALAPPDATA%\Ayn`, so the file is included; not tested).
- Local IPC: none added. The app talks to Ollama over HTTP on localhost only.

## Required before release
1. Decide on finding 1 (encryption at rest).
2. Decide on finding 10 (physical deletion).
3. An independent reviewer should re-check findings 2 and 8.
