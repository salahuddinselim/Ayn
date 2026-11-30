# Ayn — Phase 2 Network and Privacy Audit

Date: 2026-11-29 · Scope: `src/Ayn`, `src/Ayn.Agent`, `src/Ayn.Routine` · Method: static code reading of every outbound call site, its trigger, and its default state.

**Status: audit complete. No code changed.** Removing or gating connectors needs owner approval (master prompt §9.9), so those changes are proposed here, not made. Runtime verification (packet capture of an idle launch) is still pending; see §6.

## 1. Summary

| Severity | Count | Headline |
|---|---|---|
| **High** | 1 | Unlicensed launches send a device fingerprint to a GitHub URL, every start, by code path |
| Medium | 3 | Weather sends location on a 30-min timer by default; license system conflicts with the "no licence purchase" README; analytics and revenue connectors are third-party integrations the prompt did not authorize |
| Low | 3 | Link tiles fetch favicons from each linked site by default; IP and city lookups; currency rate fetch |
| Info | 4 | Trial anchor URL is not a valid API; no TLS certificate bypass found; QA-only proxy; browser-open links are not app traffic |

Nothing sends private content (clipboard, notes, calendar events, files) to a server. The concerns are device identifiers, location, and "which sites you visit" metadata.

## 2. Outbound endpoints (by host)

| Host | Code | Trigger | Default state | Data sent | Verdict |
|---|---|---|---|---|---|
| `github.com/salahuddinselim/Ayn` | `TrialServer.cs` (`AynServer.Url`) | **Every launch while no license is stored** (`LicenseService.EnsureAynAnchor` → `EnsureSyncInBackground`, retried with backoff until answered) | **On** | JSON POST: `device_hash`, hardware factors (`smbios`, `bios`, `board`, `disk`), nonce | **High**, see F1 |
| `live.dodopayments.com` | `LicenseService.cs` (`/licenses/activate`, `/licenses/validate`) | Only when a license key is stored: validation 3 s after start and every 24 h | Off unless licensed | License key, instance id | Medium, see F2 |
| `api.open-meteo.com` | `WeatherService.cs` | Weather refresh every 30 min (`DispatcherTimer`), plus each refresh | **On** (`IsEnabled = true`; `FollowLocation` defaults to true) | Latitude and longitude, 4 decimal places | Medium, see F3 |
| `geocoding-api.open-meteo.com` | `WeatherService.cs`, `AynExtrasService.cs` | User types a city in Settings, or location resolves | On when the user does it | City name | Acceptable, user-initiated |
| `nominatim.openstreetmap.org` | `WeatherService.cs` | Location reverse-lookup | On with location | Coordinates | Acceptable, disclose |
| `api.bigdatacloud.net` | `WeatherService.cs` | Reverse geocoding | On with location | Coordinates | Acceptable, disclose |
| `ipapi.co/json/` | `AynExtrasService.DetectAreaAsync` | User clicks "Detect" in Settings | Off (user action) | **Public IP address** | Low, see F5 |
| `open.er-api.com` | `CurrencyRates.cs` | Unit converter opened or currency used (`EnsureFresh`) | On when converter used | None beyond the request | Low, see F5 |
| Website favicons (`<each link domain>/favicon.ico`, plus HTML) | `WebsiteIcons.cs` via `LinksTool` | **Links tool renders tiles** | **On** (`ShowWebsiteIconsInLinks = true`) | Each link domain is contacted | Low, see F4 |
| `plausible.io`, `datafa.st`, `analyticsdata.googleapis.com`, `analyticsadmin.googleapis.com`, `accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com` | `Tools.Analytics/*` | Only after the user connects an analytics site; polls every 45 s (realtime) and 60 s (data) | Off until connected | Auth tokens, site IDs, queries | Medium, see F6 |
| `api.stripe.com`, `api.gumroad.com` | `Tools.Revenue/*` | Only after the user connects a revenue provider; 60 s timer | Off until connected | API keys (from `SecretStore`), query params | Medium, see F6 |
| Calendar ICS feed URLs (user-supplied) | `CalendarFeeds.cs` | Each subscription, refreshed on `SubscriptionRefresh` and at start when subscriptions exist | Off until the user adds a feed | `If-None-Match` / `If-Modified-Since` only | Acceptable, user-initiated |
| `127.0.0.1` (OAuth loopback) | `GoogleAuth.cs` | Only during analytics Google sign-in | Off | OAuth code | Acceptable |
| `localhost:11434` (Ollama) | `Ayn.Agent/OllamaLlm.cs` | Agent use | Off unless Ollama runs | Prompts (local only) | **Acceptable, local** |
| LAN QR share server | `QrWifiTool.cs` | User opens Wi-Fi share | Off | Serves a file to LAN with one-time token | Acceptable, documented |

Browser-open links (`claude.ai`, search engines, `github.com` About links, EULA links) open the user's browser on a click. They are not app traffic.

## 3. Findings

### F1 — High: device fingerprint sent to a third party on every launch while unlicensed

- **Where:** `LicenseService.StartAyn` (line ~828) calls `EnsureAynAnchor()`. That calls `AynServer.EnsureSyncInBackground` whenever `!HasStoredKey && AynServer.Enabled`. `Enabled` is true because `PublicKey` is a non-null built-in constant. `SyncOnceAsync` POSTs `device_hash`, hardware `factors`, and a nonce to `AynServer.Url`. The loop stops only after a successful answer.
- **Why it matters:** this is the default state for every free user, so it runs on every launch. It sends device identifiers to a third party without a visible indication. It contradicts README ("no mandatory telemetry") and the master prompt (§2 "No unnecessary background internet requests", §4 "Provide a visible indication").
- **Destination problem:** the endpoint is a GitHub repository page, not an API. A JSON POST to it cannot return a valid anchor. The result is repeated failed requests with backoff. Either the server is missing or the URL is a placeholder.
- **Reproduction (static):** read the call chain above. Runtime check pending (§6).
- **Impact:** device linkage across reinstalls, user-identifying hardware values sent off-device, background traffic with no benefit.
- **Remediation options:**
  1. Remove the trial-anchor network path. The local 3-day clock (`WriteAynData` path, used when `!Enabled`) already exists. Recommended.
  2. Or keep it, but point it at an owned endpoint, hash the factors on-device, disclose it in the EULA and UI, and make it opt-in.
- **Verification test:** with no license stored, start the app for 60 s with the proxy/firewall capture. Expected after fix: zero connections to `github.com` from `Ayn.exe`.

### F2 — Medium: license system and README disagree

- README says "No account, no subscription" and "no licence purchase". The code contains a full license activation and validation flow against Dodo Payments, with a 24 h validation timer and a 3-day trial clock.
- Activation and validation are reasonable when the user enters a key. The mismatch is in what the public docs promise.
- **Remediation:** decide whether the paid-license path ships. If it does, update README and EULA. If it doesn't, remove the activation code path (owner approval needed).

### F3 — Medium: weather sends location every 30 min, on by default

- `WeatherService` defaults `FollowLocation = true`, so it resolves Windows location and then polls `api.open-meteo.com` every 30 minutes with coordinates. `IsEnabled` is true by default.
- **Remediation:** default `FollowLocation` to false and ask for a city, or only poll while the weather card is visible. Reduce coordinate precision to about 1 km (2 decimal places) for the weather request.

### F4 — Low: link tiles contact each linked website by default

- `ShowWebsiteIconsInLinks` defaults to true. Rendering a Links tile requests `favicon.ico` and the page HTML from that site. This reveals the user's link list to those sites and runs on every Links render.
- **Remediation:** default to off, or use a local icon cache built once from user action.

### F5 — Low: IP and city lookups

- `ipapi.co` receives the user's public IP when "Detect" is clicked. This is user-initiated, which is acceptable. The EULA and the settings label should say an external service receives the IP.
- Currency rates are fetched when the converter is opened and not cached on disk beyond the in-memory fetch. Acceptable, but cache for 24 h to cut repeated calls.

### F6 — Medium: third-party analytics and revenue connectors

- Plausible, DataFast, GA4, Stripe, and Gumroad connectors are opt-in, and they only run after the user enters credentials. The code keeps the credentials in `SecretStore`, which is good.
- The master prompt authorizes only Google Calendar as an external integration. These connectors go beyond that scope and send credentials and queries to external services.
- **Remediation options:** remove them (recommended for the local-first product), or keep them behind a separate "Connected services" section with a visible "connected to X" indicator. Owner approval needed.

### F7 — Info: trial URL and `ProxyServer` settings

- `TrialServer.DefaultUrl` and `Url` point to a GitHub repo; see F1.
- `Program.cs:769` sets `WebRequest.DefaultWebProxy` to `10.255.255.1:9` only when `VAYLI_QA_FAULTS` contains `network` in the sandbox. This is a QA black hole for network-failure testing. It is harmless in production, but document it as test-only.

### F8 — Info: TLS and certificates

- `NetworkSecurity.Configure` enforces TLS 1.2 (and 1.3 on Windows 11 build 20348+).
- No `ServerCertificateValidationCallback` override or `ServicePointManager.ServerCertificateValidationCallback = ...` returning true was found. Certificate validation is the default.

### F9 — Info: background timers

Timers that wake the app (all local except where noted):

| Timer | Interval | Network? | Notes |
|---|---|---|---|
| `LicenseService._validationTimer` | 24 h | Only with stored key | Plus startup check 3 s after launch |
| `WeatherService._refreshTimer` | 30 min | **Yes, default on** | F3 |
| `CalendarService._feedTimer` | `SubscriptionRefresh` | Only with feeds | Background priority |
| `AnalyticsTool._realtimeTimer` | 45 s | Only with connected site | F6 |
| `AnalyticsTool._dataTimer`, `RevenueTool._timer` | 60 s | Only when stale and connected | F6 |
| `AynExtrasService._reminderTimer` | 15 s | No | Local reminders |
| `RoutineWatchdogHost` | 5 s | No | Local sampling |
| `CalendarTool._minute`, `LinksTool` expiry | minute / one-shot | No | Local |

### F10 — Info: local-only flows checked

- Agent: Ollama defaults to `localhost:11434`. Prompt content does not leave the machine.
- Clipboard, notes, and calendar events do not appear in any outbound call found.
- The LAN share server binds to a private LAN address with a one-time token (README claim; not re-checked in this audit).

## 4. Proposed Phase 2 implementation (needs approval for items marked *)

1. **Central outbound policy.** Add one `OutboundPolicy` class with an allow-list of host, category, and purpose. Every `HttpWebRequest`, `HttpClient`, and `WebClient` in `src/Ayn` goes through it. Denied calls are logged locally and return a clear error. No new dependency.
2. **Visible indicator.** A small "network" status in Settings → Privacy listing each enabled external service and the last successful call time.
3. *Remove the trial-anchor network path (F1). Recommended.
4. *Weather: default location to off; reduce precision (F3).
5. *Links favicons: default off (F4).
6. *Analytics and revenue connectors: remove, or gate under "Connected services" (F6).
7. *License activation: confirm whether the paid path ships (F2).
8. **Tests.** Unit tests on `OutboundPolicy` (allow, deny, unknown host, empty host, redirect to unlisted host). An integration test that starts the app with a default profile and asserts zero outbound connections at idle once §4.3 is done.

## 5. Changes to the master-prompt guidance

No new guidance was needed. Items 3–7 are removals or default changes that the master prompt requires the owner to approve (§9.9: "Never delete existing functionality without approval").

## 6. Verification still pending

- **Runtime capture.** Launch `Ayn.exe` with a clean profile (`AYN_DATA_DIR` pointed at a throwaway folder, as README describes), stop nothing, and record all remote connections for 5 min at idle, with `Get-NetTCPConnection` polling or a packet capture. This would confirm or refute F1 and F3 as runtime behavior. Not run here, because it needs a live desktop session and the user's go-ahead to launch the app.
- **Log check.** Confirm the `TrialServer` POST body and the hardware factor values by reading the transaction log after one launch. This would confirm exactly what F1 sends.
- **Calendar ICS URLs.** Check whether feed URLs that contain tokens are written to logs.

## 7. Decisions needed

1. Remove the trial-anchor network path (F1), or point it at an owned endpoint?
2. Weather: default location to off (F3)?
3. Links favicons: default off (F4)?
4. Remove the analytics and revenue connectors (F6), or keep them under "Connected services"?
5. Does the paid license path ship (F2)?
6. Approve a runtime capture (§6) on the owner's machine, or run it with the owner present?

## 8. Status update: license, trial, and website removal (applied)

Owner decision: no subscription and no app website. Applied in the working tree (not committed).

| Finding | Status |
|---|---|
| F1 trial-anchor POST to GitHub on every unlicensed launch | **Resolved.** `TrialServer.cs` deleted. No `github.com/salahuddinselim` network call remains in code. |
| F2 license system vs. "no purchase" claim | **Resolved in code.** `LicenseService`, `LicenseStub`, `LicenseKeyInput`, `LicenseState`, `LicenseStatus`, `StoredLicenseRecord`, `PendingSeatRelease(List)`, `TrialConnectWindow` deleted. `deactivate` CLI command removed. `EntitlementGate` kept as generic infrastructure; its license probe is gone, so it always reports entitled. |
| Website links in app | **Resolved.** Help, Feedback, Upgrade, Buy, Privacy, Terms, Refund, Contact, About "Source code"/"Issues" and tray "Ayn" link removed. `AppLinks` constants removed; `AppLinks.Open` kept. |
| Dodo Payments network calls | **Resolved.** Only reachable through deleted code. |

**Still open (not changed, owner decision):**
- **EULA text** (`EulaDocument.cs`) still describes Dodo Payments, a license key, a 3-day trial, a Cloudflare service, and github.com policy pages. Those statements are now false. The text needs a rewrite by the owner or counsel. I did not rewrite legal text.
- Analytics and revenue connectors (plausible.io, datafa.st, Stripe, Gumroad, GA4) — F6, not yet decided.
- Weather default location, link favicons default, Links tool default sites (x.com, reddit, etc.) — F3, F4, not yet decided.
- Microsoft Store update path (`StoreUpdateService`) only runs for packaged builds; kept.

**Verification:** `src/Ayn` builds with 0 errors. `Ayn.Routine.Tests` 9/9 and `Ayn.Agent.Tests` 15/15 pass. The built-in E2E QA verbs (including onboarding and EULA) were not re-run, because they need an interactive desktop.
