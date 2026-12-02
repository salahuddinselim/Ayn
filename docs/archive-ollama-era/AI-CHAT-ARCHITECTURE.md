# Chat and agent architecture (as built in Sprint 4)

```
Notch dock ──> AssistantTool (WPF, renders state only)
                    │  SendAsync / RetryAsync / StopGeneration / Open / Delete
                    ▼
             ChatController  (Ayn.Agent, no WPF)
              ├── ChatStore ───────────── agent\chat.db        (display history, full)
              └── LazyService<IChatAgent> (created on first send)
                    │
                    ▼
             AssistantChatAdapter ──> AynAgentHost.GetAsync() ──> AynAgentService
                                                                  ├── AynSessionStore  agent\sessions.db (agent context, compacts)
                                                                  ├── AynToolRegistry  (approval-gated sandbox)
                                                                  └── OllamaLlm ──HTTP──> http://localhost:11434 (Ollama, not installed here)
```

## Responsibilities
| Piece | Owns | Does not own |
|---|---|---|
| `AssistantTool` | Layout, bubbles, composer, keyboard (Enter sends, Shift+Enter newline), delete confirmation | Any logic about state or storage |
| `ChatController` | State machine, one turn at a time, stop and retry rules, persistence calls, error text | Rendering, the agent's internals |
| `ChatStore` | Conversations and messages in SQLite, ordering, bounded loads, deletion | What a reply means |
| `AynAgentService` | Prompt assembly, streaming, tool calls, agent context | Display history |
| `LazyService<T>` | Single creation, retry after failure, shutdown | Agent logic |

## Two histories, on purpose
- **Display history** (`chat.db`): every message the user sees, with status (`complete`, `cancelled`, `failed`). Never compacted. Loaded in a bounded window (100 newest).
- **Agent context** (`sessions.db`): what the model is given, last 8 turns, compacted after 12. Not a log.

They share an id (the conversation id), so the agent's context follows the chat it belongs to.

## Turn rules
- One turn at a time. A second send while busy is ignored.
- The user message is written to `chat.db` before the agent starts, so it survives startup failure.
- Startup failure: no assistant row; state `Failed`; retry runs the same message and the agent records its turn once.
- Stop: partial reply saved as `cancelled`; state `Cancelled`; the next send works.
- Mid-reply failure: partial reply saved as `failed`; state `Failed`; retry does not store the user turn again.
- Local write failure: state `PersistenceFailed`; the composer text is not cleared by the tab.

## Context handling
- The agent receives the last 8 turns of its own session plus the new message. Nothing else.
- No clipboard or notes context is sent with chat turns.
- No model-context-length enforcement beyond that 8-turn window. Long single messages are sent as-is.

## Threading
- Chat logic runs on the UI thread only for store writes (SQLite, short). Generation runs on the thread pool.
- Token events are marshalled to the UI with `BeginInvoke`. The tab rebuilds the message list on each state change, so it shows at most 100 messages.

## Not built
- Voice, speech, tasks, model management, cloud providers, accounts, telemetry (all outside approved scope).
- Model unload after idle (proposed in `AI-CHAT-PROPOSAL.md`, not implemented).
