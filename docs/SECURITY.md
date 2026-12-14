# Security

## Threat model & measures (spec PART 14)

| Requirement | Implementation |
|---|---|
| Node64 read-only only | Connector issues GET requests only (`Node64Transport` has no write path) |
| HTTPS for Core connections | Recommended in deployment; token auth mandatory |
| Certificate validation | Default validation everywhere; self-signed certs supported via SHA-256 fingerprint pinning (`Node64ClientOptions.CertificateFingerprint`); no blanket disable switch exists |
| API keys never logged | Secrets never enter log statements; error messages exclude secrets |
| Secrets encrypted at rest | AES-256-GCM (`AesGcmSecretProtector`), master key outside the DB (env var or Docker secret file); fallback key file is generated with restricted permissions and logged as a warning |
| No secrets in repository | `.gitignore` excludes `data/`, `secrets/`, `*.key`, `access-token.txt` |
| No admin rights (desktop) | Per-user install, HKCU autostart, no elevation |
| No unsafe shell commands | No process spawning anywhere |
| No unauthenticated Core API | All `/api/v1/*` endpoints require Bearer auth except `/health` and `/bootstrap` (which exposes no secrets) |
| Core connections authenticated | `CoreAuthHandler` constant-time token comparison; SignalR enforces `access_token` query param |
| Rate limits respected | 429 + `Retry-After` honored; exponential backoff with jitter and cap; no aggressive retries |
| User configuration validated | Intervals clamped, URL validation, enumeration parsing |
| External API responses untrusted | Tolerant parsing, size-bounded fields, no direct object instantiation from JSON |
| Parameterized DB access | EF Core only; no raw SQL string composition |
| Controlled secret removal on uninstall | Node64 keys live in the Core database, not the client; uninstalling the client never leaves keys behind |
| No unrequested telemetry | None |

## Node64 key handling

- Key entry happens over HTTP(S) directly to Node64/Core only after the user is warned
  about plaintext transmission on HTTP (visible warning in onboarding).
- Keys are sent as `Authorization: Bearer` and stored AES-256-GCM-encrypted in the Core DB.
- Settings UI never displays the key; key replacement is supported.

## Core access token

Generated on first start (crypto-random, 64 hex chars), stored in the data directory
with restricted permissions, or provided via `SELYTRIX_ACCESS_TOKEN`. Distribute it to
clients during onboarding. Rotate by regenerating the file and updating clients.
