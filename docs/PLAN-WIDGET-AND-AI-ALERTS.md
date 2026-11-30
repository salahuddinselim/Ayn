# Plan: combined widgets and AI agent alerts

Status: plan only. Nothing here is built yet. Everything runs on this PC; no Ayn server.

## 1. One widget with several panels (Clock + Weather + more)

Today Clock and Weather are separate tools. Proposal: a single **Today** widget that holds small
panels the user can add, remove and reorder.

- **Widget host:** one `WidgetHost` in the notch. It renders a list of panel IDs saved in settings.
- **Panel contract:** each panel implements `IWidgetPanel` (`Id`, `Title`, `Build()`, `Refresh()`,
  `PreferredSize`). Clock, Weather, Prayer times, To-Do, Calendar, AI usage and AI alerts are all panels.
- **Default layout:** Clock and Weather side by side, then Prayer and To-Do.
- **Why:** new features become one class plus one registration, and the layout code stays in one place.

## 2. AI agent alerts (permission requests and questions)

Goal: when Claude Code, Codex, OpenCode or another agent needs permission or an answer, the notch
shows it, and the user can approve, deny or answer there.

### How each agent reports to Ayn (all local)
- **Claude Code:** hooks in `~/.claude/settings.json`. The `Notification` hook fires when Claude
  needs permission or input. A `PreToolUse` hook can return `allow` or `deny`. The hook is a small
  command that sends the event to Ayn over a loopback socket (127.0.0.1 only, random port, shared
  secret written to a file readable only by the current user).
- **Codex:** its `notify` setting or session log (`~/.codex/sessions/**/*.jsonl`) is watched for
  approval-request events. Answering from Ayn depends on what Codex exposes; to verify.
- **OpenCode:** local logs under `~/.local/share/opencode`. Interactive answers depend on what
  OpenCode exposes; to verify.
- **Anything else:** a generic local endpoint: `POST http://127.0.0.1:<port>/event` with a JSON body
  (agent, kind, text, options). Any tool that can send an HTTP request can use it.

### Flow
1. Agent asks for permission or a question → hook or log event reaches Ayn.
2. Ayn shows a banner in the notch: agent name, the question, buttons for each option.
3. The user answers in the notch. Ayn returns the decision to the hook (allow or deny), or types the
   answer where the agent supports it. If the user ignores it, the agent keeps its normal prompt.
4. Every alert and answer is logged locally, with a timeout so a stale alert never blocks an agent.

### Safety
- Loopback only, shared secret per session, no outside network access.
- Denial is the default if Ayn is not running (the hook falls back to the agent's normal prompt).
- Nothing about the request leaves the PC.

## 3. Token usage and reset time

- **Claude:** usage is read from the local session logs (`~/.claude/projects/**/*.jsonl`). Claude's
  limits reset on rolling 5-hour windows, so the widget shows tokens used in the current window and
  the time it resets (window start + 5 hours). The exact rule should be checked against current
  Claude docs before release.
- **Codex:** rate-limit information in the session logs, when present. To verify per version.
- **OpenCode and others:** token counts from their logs where available. Shown as "not available"
  otherwise.

## 4. Build order

1. Clock + Weather in one `Today` widget host (no new data sources).
2. Local event endpoint on loopback, with the shared secret (tested with `curl`).
3. Claude Code hooks: Notification and PreToolUse, with approve and deny in the notch.
4. Claude token window and reset time (from local logs).
5. Codex and OpenCode adapters, once their local interfaces are verified.
6. Remaining panels (To-Do, Calendar, Mail) move into the same host.

## Open questions
- Should Ayn ever answer a permission request on the user's behalf, or only show it? (Plan assumes
  the user always makes the choice.)
- Which agents must be supported first?
