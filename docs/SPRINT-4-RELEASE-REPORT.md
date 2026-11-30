# Sprint 4 release report (updated)

## Phase status
| Phase | Status |
|---|---|
| 1 Audit | Done → `docs/AI-AGENT-AUDIT.md` |
| 2 Architecture | Done → `docs/AI-AGENT-LIFECYCLE.md`, `docs/AI-CHAT-ARCHITECTURE.md` |
| 3 Lazy initialization | Done. Unit tests pass; fresh-profile check passes. |
| 4 Chat frontend | Built (`src/Ayn/WindowsBuddy.Tools.Assistant/AssistantTool.cs`). Not visually checked in a running window. |
| 5 AI integration | Built. Real-runtime failure path tested; successful reply **not** tested (no runtime). |
| 6 Persistence | Built and tested (`ChatStore`). Restart test at store level. |
| 7 Performance | Startup change measured. No memory reduction claimed. See `docs/CHAT-PERFORMANCE-REPORT.md`. |
| 8 Security | Self-review only, not independent. See `docs/CHAT-SECURITY-REVIEW.md`. |
| 9 Human testing | Partial. Journeys 1 and 4 exercised in part; the rest need a runtime or a UI pass. |
| 10 Release | Installed build 2.1.1.0 matches the tested source; reinstalled with data backup. |

## Files changed in this sprint (source)
- Added (agent library): `src/Ayn.Agent/LazyService.cs`, `src/Ayn.Agent/ChatStore.cs`, `src/Ayn.Agent/ChatController.cs`
- Changed (agent library): `src/Ayn.Agent/AynAgentService.cs` (streaming callback, `recordUserTurn`, interrupted-reply save)
- Added (app): `src/Ayn/WindowsBuddy.Tools.Assistant/AssistantTool.cs`, `AssistantChatAdapter.cs`
- Changed (app): `src/Ayn/Extras/AynAgentHost.cs` (lazy `GetAsync`, `ShutdownAsync`, `Agent` accessor), `src/Ayn/WindowsBuddy/Program.cs` (eager start removed; bounded shutdown wait), `src/Ayn/WindowsBuddy.BuddyCapsule.Core/CapsuleWindow.cs` (tab registered), `src/Ayn/WindowsBuddy.BuddyCapsule.UI/BuddyToolLauncher.cs` (launcher entry)
- Tests added: `tests/Ayn.Agent.Tests/LazyServiceTests.cs`, `ChatStoreTests.cs`, `AynAgentStreamingTests.cs`, `ChatControllerTests.cs`
- Docs: `docs/AI-AGENT-AUDIT.md`, `docs/AI-AGENT-LIFECYCLE.md`, `docs/AI-CHAT-ARCHITECTURE.md`, `docs/CHAT-MVP-TEST-REPORT.md`, `docs/CHAT-PERFORMANCE-REPORT.md`, `docs/CHAT-SECURITY-REVIEW.md`, this file.

The Assistant tab is **opt-in**: it is not in the default dock order. It appears when enabled from Settings > Modules.

Nothing is committed. Uncommitted changes from earlier sprints are still present. Files to review before committing: `AynAgentService.cs` (behavior change for cancellation and failure), `Program.cs` (startup and shutdown), `CapsuleWindow.cs` (one registration line).

## Acceptance criteria (brief section 16)
| # | Criterion | Status |
|---|---|---|
| 1 | Launch does not start the agent | **Met** (fresh profile check) |
| 2 | Existing tool tabs work | **Met** (notch 14/14, settings, onboarding, defaults, theme) |
| 3 | Chat opens correctly | **Not verified** in a running window |
| 4 | First message preserved during initialization | **Met at controller level** (test + failure probe) |
| 5 | Existing agent gives a genuine response | **Not met** (no runtime) |
| 6 | Multiple messages reliable | Met at controller level (fake agent); not with a real model |
| 7 | Cancellation works | Met at controller level; not with a real stream |
| 8 | Failures recoverable | Met at controller level and in the real Ollama-absent probe |
| 9 | History persists locally | Met at store level (restart test) |
| 10 | Reopen after restart | Store-level only; UI path not exercised |
| 11 | Deletion behaves correctly | Met at store and controller level |
| 12 | No duplicate agent instances | Met (`LazyService`, factory counted once in probe) |
| 13 | Shutdown releases resources | Met at controller level (prompt shutdown test); app-level exit not separately measured |
| 14 | Light and dark themes | **Not verified** |
| 15 | Chat remains responsive | **Not verified** (no UI-thread measurement with a stream) |
| 16 | No unnecessary cloud dependency | Met (localhost endpoint only; no cloud code) |
| 17 | No Voice, Tasks, Model Management added | Met |
| 18 | Existing regression tests pass | Met (see above) |
| 19 | Performance measured honestly | Partly (startup and idle); see performance report |
| 20 | Independent security review | **Not met** (self-review only) |
| 21 | Installed build matches tested source | Met (reinstalled after the final product change) |

## Blockers requiring your decision
1. **Local model runtime.** Ollama is not installed. Installing it and pulling a model is a download; approve the runtime and the model (name and size). Default is `qwen3.5:4b`.
2. **Independent security review.** The brief asks for one; I can only self-review here. Decide whether to arrange one.
3. **Tab visibility.** Confirm the Assistant should stay opt-in (Settings > Modules) rather than in the default dock.

## Known limitations
- No real inference has run. All successful-path tests use fake or scripted models.
- The agent's session store compacts after 12 turns; the chat store keeps the full display history.
- Chat history is stored unencrypted in the user's profile, like notes and clipboard history.
- The chat tab's layout has not been inspected in a running window.

## Next steps
1. After approval: install Ollama and the model, then run the first-message journey on the installed build.
2. Open the Assistant tab, check light and dark themes and resize, and record the results.
3. Decide on the independent security review.
