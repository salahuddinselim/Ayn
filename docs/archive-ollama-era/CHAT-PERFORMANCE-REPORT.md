# Chat performance report (Sprint 4)

Build: source revision on top of `98d0059`, installed as 1.0.9.0. Machine: Windows 11 Pro 10.0.26300 (dev build). Fresh disposable profile per run.

## Measured
| Item | Result | Method |
|---|---|---|
| Storage created on launch (agent folder, `sessions.db`, `chat.db`) | none created | 40 s after launch, fresh profile, installed build |
| Process alive after 40 s | yes | same run |
| Private memory 40 s after launch | 117 MB (source build, earlier run); see caveat | `Get-Process` |
| Cold / warm startup (first notch) | 0.9–1.5 s (earlier measurement, unchanged path for the notch) | engine log boot timeline |

**Caveat on memory.** The earlier steady-state figure (122 MB at 60–120 s) and the 117 MB figure come from different measurement points and runs. The difference is within run-to-run variation. **No memory reduction from lazy start is claimed.** The change removes the agent's SQLite open and Ollama client from startup; the magnitude was not isolated.

## Not measured (and why)
| Item | Reason |
|---|---|
| Memory after opening the Assistant tab | Tab not opened in a running window this session |
| Memory after agent initialization | Startup succeeds without Ollama; the measurement needs the tab |
| Memory and CPU during inference | No runtime or model installed |
| Memory after idle timeout | Not implemented |
| CPU at idle with the Assistant tab open | Not measured |
| Shutdown duration with an active agent | Shutdown with an *in-progress* start was measured only by a unit test (prompt return within 5 s) |
| 8 GB and 16 GB behavior | Needs hardware profiles and inference |

## Design choices that affect cost (not measurements)
- The agent and chat database are created on first send, not when the tab's view is built (the warm-up builds every tab's view at startup).
- The chat tab keeps at most 100 messages in memory and at most 50 conversations in the list.
- Token updates change one text block; the full list is rebuilt only on state changes.

## Next measurements, once a runtime is approved
1. Idle RAM with the Assistant tab closed, then open.
2. RAM after the first reply (model loaded by Ollama, separate process; measure Ayn and `ollama` separately).
3. CPU during one 200-token reply.
