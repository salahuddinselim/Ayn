# Chat MVP test report (Sprint 4, updated)

**Status: Chat tab built and wired. Real model inference NOT tested** (Ollama and a model are not installed; installing them needs approval). The tab's visual layout was NOT checked by eye in a running window in this session.

## Automated tests (`tests/Ayn.Agent.Tests`, Release): 53 PASS, 0 FAIL
| Suite | Tests | What it proves |
|---|---|---|
| Existing agent tests | 15 | Unchanged behavior |
| `LazyServiceTests` | 8 | One startup for concurrent callers; retry after failure; caller cancel does not cancel startup; shutdown cancels startup and releases once |
| `ChatStoreTests` | 12 | Order, duplicate ids ignored, bounded 300-message window, restart, delete, invalid role rejected, SQL-looking text stored literally |
| `AynAgentStreamingTests` | 5 | Tokens in order; cancel keeps partial as `[interrupted]`; failure keeps partial; retry does not store the user turn twice |
| `ChatControllerTests` | 13 | No agent start on new chat; first message starts agent once and gets a reply; reuse; empty input ignored; duplicate send ignored; first message kept when startup fails; retry without duplication; stop keeps partial as `cancelled`; token events; persistence failure reported; bounded window; switch and delete; shutdown during generation returns promptly |

The fake agent (`FakeChatAgent`) and scripted model (`ScriptedLlm`) are test-only fixtures. They prove the controller's logic, not model quality.

## Defects found by tests and fixed
1. **Silent message loss.** `INSERT OR IGNORE` also dropped rows that violated the role `CHECK`. Duplicates are now checked explicitly; constraint violations throw.
2. **Retry duplicated the user turn.** The controller records whether the agent already entered its run, and retries with `recordUserTurn: false` only in that case.
3. **Stop lost the reply.** Partial text is kept with status `cancelled` (or `failed`).
4. **Test expectation error** (not product): after deleting the open conversation the state is `Empty`, which is the intended behavior. The test was corrected.

## Real-runtime check (no fake): Ollama absent
A probe program used the real `OllamaLlm`, the real `ChatStore` and `AynSessionStore`, and `ChatController`, with no Ollama installed:

| Step | Observed |
|---|---|
| New chat | state `Ready`, agent created: 0 |
| First message | send returned false; state `Failed`; agent state `Ready` (startup succeeded, the model call failed) |
| Error shown | "The local AI runtime (Ollama) is not reachable on localhost:11434. Install and start Ollama, then press Retry." |
| Stored history | the user message is stored with its text; no assistant row (nothing was produced) |
| Second message | send returned false; the agent was reused (created count stays 1); no duplicate of the first message; 2 user messages stored |

This is a genuine failure-path test. It does not show a successful reply.

## Application-level checks (installed build, 2.1.1.0, after reinstall with data backup)
| Check | Result |
|---|---|
| Fresh profile, 40 s after launch: `agent/` folder, `sessions.db`, `chat.db` created | **No, No, No** (lazy start works; the warm-up does not open the chat store) |
| `run-notch-qa` | 14/14 |
| `run-message-qa` | 32/32 |
| `settings-qa` | ALL PASSED |
| `onboarding-qa` | ALL PASSED |
| `defaults-qa`, `theme-qa` | PASSED |

## Not tested
| Item | Reason |
|---|---|
| First message gets a real model reply | No runtime or model installed (needs approval) |
| Retry after the runtime becomes available | Needs the runtime |
| Streaming visible in the Assistant tab | Needs the runtime; UI automation not available |
| Assistant tab layout, light and dark themes, resize | Not opened and inspected in a running window in this session |
| Opening the Assistant tab from the dock or Settings > Modules | Not exercised in a running window (the tab is opt-in, not in the default dock) |
| Restart and reopen a conversation through the UI | Store-level restart passes; UI path not exercised |
| Low-memory (8 GB) behavior and inference memory | Needs inference |
| Offline AI | Needs runtime and model |

## Next steps
1. Approve installing Ollama and a CPU model; then run the first-message journey end to end.
2. Open the Assistant tab in the installed build (enable it in Settings > Modules) and check layout in light and dark themes, then record the result here.
