# Proposal (not approved, not implemented): connecting the local agent to a Chat tab

Status: **awaiting explicit approval.** Ayn has no Chat screen today.

## Minimum viable Chat
- One new dock tab, "Assistant", with a message list and an input. No history sidebar, no voice.
- Enter sends (Shift+Enter for a newline). The send button is disabled while a reply is running.

## Lifecycle and states
Initializing → Ready → Model loading → Thinking → Executing tool → Waiting for permission → Responding → Ready, plus Failed and Cancelled. The current state is shown in the tab header. Progress is shown only when the agent reports it.

## Streaming and cancellation
- Stream tokens from `OllamaLlm` through the existing `IAynLlm` interface to the UI thread, with a bounded queue so memory cannot grow without limit.
- Cancel stops the request; partial text is kept and marked "cancelled".
- Retry resends the last user message only after a failed attempt.

## Persistence
- Reuse `agent/sessions.db`, which is already created on launch. Store masked content only (existing `SensitiveDataGate`).
- A retention setting and a "Clear conversation" action.

## Local memory integration
- None in the first version. Memory needs its own approval.

## Permissions and security
- Tool calls go through the existing approval gate (`AskSandboxApproval`). Destructive or external actions always prompt, showing the exact command.
- No outbound network except `localhost:11434`. Check Ollama is present before enabling the tab.

## Resource impact (estimate, to be measured)
- Model memory is the dominant cost and depends on the model. Unload the model after an idle timeout (proposed: 5 minutes).
- The Assistant tab must be built lazily, not at startup.
- Measure: idle RAM with the tab closed, RAM during a reply, RAM after unload.

## Testing requirements
- Unit: state transitions, cancellation, retry, duplicate-send suppression, masking before storage.
- Integration: fake `IAynLlm` with normal, slow, and failing streams; restart with an existing session.
- Desktop: first message after cold start, rapid send, cancel mid-stream, Ollama not installed.

## Current startup cost to decide on
- `AynAgentHost.Start()` already runs on every launch. Deciding whether it stays eager (current) or starts on first use (recommended) is part of this approval. Starting on first use saves the SQLite open and the Ollama client on every launch.
