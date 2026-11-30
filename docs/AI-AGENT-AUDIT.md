# AI agent audit (Sprint 4, Phase A)

Repository: `C:\Users\User\Desktop\Ayn\Ayn`. Base HEAD `98d0059`. Working tree has uncommitted changes from earlier sprints; none were committed or discarded.

## Components
| Piece | Location | What it does |
|---|---|---|
| `AynAgentHost` | `src/Ayn/Extras/AynAgentHost.cs` | Composition root: owns the agent, tool registry, session store, voice objects. |
| `AynAgentService` | `src/Ayn.Agent/AynAgentService.cs` | Turn loop: builds messages, streams the model, parses tool calls (max 4 rounds), records turns. |
| `OllamaLlm` / `IAynLlm` | `src/Ayn.Agent/OllamaLlm.cs` | HTTP client to `http://localhost:11434` via OllamaSharp; **true token streaming** (`GenerateAsync`, `Stream = true`). |
| `AynSessionStore` | `src/Ayn.Agent/AynSessionStore.cs` | SQLite (`agent/sessions.db`) with FTS5. Holds the agent's context turns, not a full log. |
| `AynToolRegistry` | `src/Ayn.Agent/AynAgentTypes.cs` | Tools (todo, notes, clipboard, routine, system, PowerShell sandbox). |
| `SandboxCommandValidator` | `src/Ayn.Agent/SandboxCommandValidator.cs` | Allow-list for the PowerShell sandbox. |
| `KokoroCpuVoice`, `SystemSpeechVoice` | `AynAgentService.cs`, `AynAgentHost.cs` | TTS, lazily initialized. No UI uses them. |

## Startup flow (before this sprint)
1. `Program.cs` calls `AynAgentHost.Start()` on every launch (line ~500).
2. `Start()` queues `new AynAgentHost` on a thread-pool task.
3. The host constructor creates `agent/`, **opens `sessions.db`**, registers tools, and creates `OllamaLlm` (no connection yet).
4. Nothing in the UI reads the instance. Shutdown calls `Instance?.Dispose()`.

Measured on a fresh profile before the change: `agent/sessions.db` existed after launch. This confirms the agent started on every launch.

## Startup flow (after this sprint)
- The eager `Start()` call is removed.
- `AynAgentHost.GetAsync()` creates the host on first use through `LazyService<T>` (single-flight, retry after failure, cancellable waits, idempotent shutdown).
- Measured: after 40 s on a fresh profile, `agent/` and `sessions.db` do **not** exist.

## Answers to the Phase A questions
1. **How it starts:** previously a background task on every launch; now only when `GetAsync` is called (no caller exists in the UI yet).
2. **Trigger:** the startup code path (now removed).
3. **Process or in-process:** in-process object. Ollama is a separate process the user must run.
4. **Loads a model immediately?** No. The model is loaded by Ollama on the first request, not by Ayn.
5. **Inference backend:** Ollama, configured for CPU (`OLLAMA_NUM_GPU=0` per README). No GPU library in Ayn.
6. **Network:** `localhost` only. No cloud endpoint in code.
7. **Communication:** direct method calls and HTTP to localhost.
8. **Error reporting:** exceptions. `OllamaLlm` does not catch connection errors, so the caller must.
9. **Cancellation:** yes. `CancellationToken` is checked per chunk.
10. **Streaming:** yes at the LLM level; `RunAsync` now exposes it through an `onToken` callback.
11. **Resource release:** `AynAgentHost.Dispose` disposes voice, sessions, and the Ollama client.
12. **Duplicate instances:** previously guarded only by a non-thread-safe `Instance` check. Now guarded by `LazyService`.

## Dependencies that must exist when the host is not running
None. The host is not referenced by any startup path after this change.

## Model and runtime dependencies (not present on this machine)
- **Ollama is not installed.** `%LOCALAPPDATA%\Programs\Ollama` does not exist and nothing listens on port 11434.
- **No model is pulled.** The default model is `qwen3.5:4b`. Pulling it is a multi-gigabyte download and needs explicit approval under the project rules.
- Therefore **no real inference has been run.** Every test in this sprint uses a scripted `IAynLlm`.

## Existing capabilities
- Streaming from Ollama; per-session context of the last 8 turns; compaction after 12 turns; FTS5 search over stored turns; masked clipboard context; tool calls with a 4-round limit; cancellation between chunks.

## Missing capabilities
- No UI for the agent (no Chat tab).
- No persistent full conversation log (the session store compacts).
- No first-run check that Ollama and the model exist; failures surface only as exceptions.
- No retry policy; no model unload.

## Security concerns found
1. **Masking is wholesale.** `SensitiveDataGate` replaces an entire text containing words like "token" or "password". Correct for clipboard context, wrong for chat history. The chat store therefore does not use it.
2. **User turns are stored before the reply.** An interrupted run left a user turn with no reply. Addressed this sprint (partial replies are stored, marked `[interrupted]`).
3. **Sandboxed PowerShell** runs only after an explicit click (`ApprovalGate`). Not changed this sprint.
4. **Logs.** `TransactionLogger` lines reviewed for agent code contain no message content.

## Integration recommendation
Connect a Chat tab to `AynAgentHost.GetAsync()`, use `RunAsync(..., onToken, recordUserTurn)` for streaming and retry, and keep a separate `ChatStore` for display history. Ask for approval before installing Ollama and pulling a model.
