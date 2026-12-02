# AI agent lifecycle (Sprint 4)

Implemented in `src/Ayn.Agent/LazyService.cs` and used by `src/Ayn/Extras/AynAgentHost.cs`.

## States
| State | Meaning |
|---|---|
| `NotInitialized` | Nothing created. Startup stays here. |
| `Initializing` | One creation is running. Other callers wait on the same task. |
| `Ready` | The instance is reused for every later request. |
| `Failed` | Creation threw. The error goes to the callers that were waiting. The next request starts a new attempt. |
| `Stopped` | Shut down. Later requests get `ObjectDisposedException`. |

Transitions:
```
NotInitialized --GetAsync--> Initializing --ok--> Ready
Initializing --throw--> Failed --GetAsync--> Initializing
any --DisposeAsync--> Stopped   (cancels Initializing; releases Ready once)
```

## Rules enforced by tests (`LazyServiceTests`)
- Nothing is created until first requested.
- 20 concurrent requests share one creation.
- A healthy instance is reused.
- A failure is reported and a later request retries.
- A waiter's cancellation cancels only its own wait; the creation continues for others.
- Disposing during creation cancels it, and later requests fail.
- Disposing a ready service releases the instance exactly once; disposing twice is safe; disposing a never-started service is safe.

## Shutdown
`Program.cs` calls `AynAgentHost.ShutdownAsync()` on application exit, waiting at most 3 seconds. A creation in progress is cancelled, so shutdown never waits indefinitely.

## Failure recovery
- The chat layer (not yet built) must show `Failed` as a recoverable error with a Retry action.
- A failed run keeps its partial text in the agent session as `[interrupted]`. A retry re-runs the same message with `recordUserTurn: false`, so the user's message is stored once.

## Not verified
- End-to-end creation of the real host and its SQLite file on the installed build: the file is created only on first use, and first use needs the Chat UI.
- Orphaned Ollama processes: Ayn does not start Ollama, so there is nothing for it to stop.
